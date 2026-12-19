using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Tutorial dentro de la calibracion: cada postura que se mide sirve para practicar lo que se hara en el juego.
    /// Un pez (o una burbuja, en el modo A) se acerca a la mano (o a la cabeza) mientras el paciente aguanta,
    /// y al terminar la medida se ilumina y suena igual que en las misiones.
    /// No pide llegar mas lejos: va siempre adonde el paciente ha decidido parar.
    /// </summary>
    public class CalibrationGuide : MonoBehaviour
    {
        private enum Lesson { None, HandUp, HandDown, HeadDown }

        [SerializeField] private SessionManager manager;
        [SerializeField] private HandCalibration hands;
        [SerializeField] private CrouchCalibration head;
        [SerializeField] private Transform viewer;

        [Header("Animales")]
        [SerializeField] private TargetObject fishPrefab;
        [SerializeField] private TargetObject bubblePrefab;

        [Header("Donde espera, respecto a la cabeza (m)")]
        [SerializeField, Min(0.3f)] private float waitForward = 1.3f;
        [Tooltip("Hacia el lado de la mano, para no tapar el dibujo.")]
        [SerializeField] private float waitSide = 0.5f;
        [SerializeField] private float waitDownWhenLow = 0.6f;
        [Tooltip("La burbuja espera mas a un lado y mas arriba: asi no pasa por delante del texto.")]
        [SerializeField] private float bubbleWaitSide = 0.75f;
        [SerializeField] private float bubbleWaitDown = 0.3f;

        [Header("Donde para")]
        [Tooltip("Metros entre el centro del pez y la palma.")]
        [SerializeField, Min(0f)] private float palmGap = 0.12f;
        [Tooltip("Metros entre la burbuja y la cabeza: no llega a los ojos.")]
        [SerializeField, Min(0.1f)] private float headGap = 0.45f;
        [Tooltip("Metros por encima de los ojos: se toca con la frente y no tapa el texto.")]
        [SerializeField, Min(0f)] private float headRise = 0.3f;
        [Tooltip("La burbuja es mas pequena que en las misiones: se queda delante de los ojos.")]
        [SerializeField, Range(0.1f, 1f)] private float bubbleSize = 0.18f;
        [SerializeField, Min(0.1f)] private float appearSeconds = 0.5f;

        private Lesson lesson;
        private TargetObject animal;
        private Vector3 home;
        private Vector3 forward;
        private float size;
        private float age;
        private float approach;

        private void OnDisable() => Remove();

        private void Update()
        {
            Lesson current = CurrentLesson();
            if (current != lesson)
            {
                if (Completed(lesson)) Finish();
                else Remove();

                lesson = current;
                if (lesson != Lesson.None) Bring();
            }

            if (animal != null) Move();
        }

        private Lesson CurrentLesson()
        {
            if (manager.State != SessionState.Calibrating) return Lesson.None;

            if (hands.enabled && hands.CurrentStep == HandCalibration.Step.Reach) return Lesson.HandUp;
            if (hands.enabled && hands.CurrentStep == HandCalibration.Step.Crouch) return Lesson.HandDown;
            if (head.enabled && head.CurrentState == CrouchCalibration.State.Crouching && !head.HasLowest)
                return Lesson.HeadDown;
            return Lesson.None;
        }

        /// <summary>La postura se ha medido (si no, es que la sesion se ha terminado antes).</summary>
        private bool Completed(Lesson past)
        {
            if (manager.State != SessionState.Calibrating) return false;

            switch (past)
            {
                case Lesson.HandUp: return hands.CurrentStep == HandCalibration.Step.Crouch;
                case Lesson.HandDown: return hands.CurrentStep == HandCalibration.Step.Rise;
                case Lesson.HeadDown: return head.HasLowest;
                default: return false;
            }
        }

        private void Bring()
        {
            forward = Vector3.Cross(viewer.right, Vector3.up).normalized;
            float down = lesson == Lesson.HandUp ? 0f : lesson == Lesson.HeadDown ? bubbleWaitDown : waitDownWhenLow;
            float side = hands.enabled && hands.hands == HandCalibration.HandChoice.Left ? -waitSide : waitSide;
            if (lesson == Lesson.HeadDown) side = bubbleWaitSide;
            home = viewer.position + forward * waitForward + viewer.right * side + Vector3.down * down;

            animal = Instantiate(lesson == Lesson.HeadDown ? bubblePrefab : fishPrefab, home,
                Quaternion.LookRotation(-forward));
            size = animal.ScaleForBaseScale(manager.Config.difficulty.objectScale);
            if (lesson == Lesson.HeadDown) size *= bubbleSize;
            animal.transform.localScale = Vector3.zero;
            age = 0f;
            approach = 0f;
        }

        private void Move()
        {
            float dt = Time.deltaTime;
            age += dt;
            approach = Mathf.Lerp(approach, Progress(), 1f - Mathf.Exp(-10f * dt));

            Vector3 idle = home + Vector3.up * (Mathf.Sin(age * 2f) * 0.04f);
            Vector3 position = Vector3.Lerp(idle, Goal(), approach);

            Transform body = animal.transform;
            Vector3 heading = Goal() - idle;
            if (dt > 0f && heading.sqrMagnitude > 0.01f)
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(heading), 1f - Mathf.Exp(-4f * dt));
            body.position = position;
            body.localScale = Vector3.one * (size * Mathf.SmoothStep(0f, 1f, age / appearSeconds));
        }

        private float Progress() => lesson == Lesson.HeadDown ? head.Progress : hands.Progress;

        private Vector3 Goal()
        {
            switch (lesson)
            {
                case Lesson.HandUp: return hands.HighestPalm + Vector3.up * palmGap;
                case Lesson.HandDown: return hands.LowestPalm + forward * palmGap;
                default: return viewer.position + forward * headGap + Vector3.up * headRise;
            }
        }

        private void Finish()
        {
            if (animal != null) animal.Touch();
            animal = null;
        }

        private void Remove()
        {
            if (animal != null) Destroy(animal.gameObject);
            animal = null;
        }
    }
}
