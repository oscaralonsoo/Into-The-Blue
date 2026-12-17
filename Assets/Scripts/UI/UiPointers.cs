using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using XRController = UnityEngine.InputSystem.XR.XRController;

namespace IntoTheBlue
{
    /// <summary>
    /// Dibuja el rayo con el que se apunta a los paneles, con mandos o con manos.
    /// El clic lo gestiona InputSystemUIInputModule: gatillo del mando o pinza con los dedos
    /// (acciones en Assets/Input/MenuUI.inputactions).
    /// </summary>
    public class UiPointers : MonoBehaviour
    {
        [SerializeField] private InputSystemUIInputModule inputModule;
        [Tooltip("Uno por mano.")]
        [SerializeField] private LineRenderer[] lines;
        [SerializeField, Min(0.1f)] private float freeLength = 1.5f;

        private void Update()
        {
            Transform space = inputModule.xrTrackingOrigin;
            int used = 0;

            foreach (InputDevice device in InputSystem.devices)
            {
                if (used == lines.Length) break;
                if (!(device is XRController controller) || !controller.isTracked.isPressed) continue;

                var position = controller.TryGetChildControl<Vector3Control>("pointerPosition");
                var rotation = controller.TryGetChildControl<QuaternionControl>("pointerRotation");
                if (position == null || rotation == null) continue;

                Vector3 start = space.TransformPoint(position.ReadValue());
                Vector3 direction = space.rotation * rotation.ReadValue() * Vector3.forward;
                RaycastResult hit = inputModule.GetLastRaycastResult(controller.deviceId);

                LineRenderer line = lines[used++];
                line.enabled = true;
                line.SetPosition(0, start);
                line.SetPosition(1, hit.isValid ? hit.worldPosition : start + direction * freeLength);
            }

            for (int i = used; i < lines.Length; i++) lines[i].enabled = false;
        }

        private void OnDisable()
        {
            foreach (LineRenderer line in lines)
            {
                if (line != null) line.enabled = false;
            }
        }
    }
}
