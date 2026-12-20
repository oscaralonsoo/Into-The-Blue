using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Vida del fondo mientras no hay sesion: peces que dan vueltas con calma alrededor de quien lleva el visor,
    /// por detras de los paneles, y burbujas que suben. Al empezar la sesion se van, para que solo quede lo que hay que tocar.
    /// </summary>
    public class MenuSea : MonoBehaviour
    {
        [SerializeField] private GameFlow flow;
        [SerializeField] private Transform head;
        [SerializeField] private FishCatalog catalog;
        [SerializeField] private ParticleSystem bubbles;

        [Header("Peces")]
        [SerializeField, Min(1)] private int fishPerSpecies = 2;
        [Tooltip("Metros hasta los peces. Los paneles estan a 2 m: mas lejos, para que no los tapen.")]
        [SerializeField] private Vector2 distance = new Vector2(3f, 5f);
        [SerializeField] private Vector2 height = new Vector2(0.7f, 2.7f);
        [SerializeField] private Vector2 speed = new Vector2(0.25f, 0.45f);
        [SerializeField] private Vector2 size = new Vector2(1.2f, 1.9f);

        [Header("Banco")]
        [SerializeField, Min(0)] private int schoolSize = 7;
        [SerializeField, Min(0.1f)] private float schoolScale = 0.8f;

        [SerializeField, Min(0.1f)] private float fadeSeconds = 1.5f;

        private class Swimmer
        {
            public Transform body;
            public float angle;
            public float radius;
            public float height;
            /// <summary>Negativa = en el otro sentido.</summary>
            public float speed;
            public float scale;
            public float phase;
        }

        private readonly List<Swimmer> swimmers = new List<Swimmer>();
        private float amount;
        private bool present;

        private void Start()
        {
            int total = catalog.Prefabs.Count * fishPerSpecies;
            for (int i = 0; i < total; i++)
            {
                // Repartidos alrededor, la mitad hacia cada lado.
                float direction = i % 2 == 0 ? 1f : -1f;
                Add(catalog.Prefabs[i % catalog.Prefabs.Count], (i + Random.value * 0.5f) / total * 2f * Mathf.PI,
                    Pick(distance), Pick(height), Pick(speed) * direction, Pick(size));
            }

            Fish sardine = catalog.Get("sardine");
            float radius = Mathf.Lerp(distance.x, distance.y, 0.6f);
            float middle = Mathf.Lerp(height.x, height.y, 0.7f);
            for (int i = 0; i < schoolSize; i++)
            {
                Vector3 offset = Random.insideUnitSphere * 0.45f;
                Add(sardine, 0.5f + i * 0.07f, radius + offset.x, middle + offset.y, 0.4f, schoolScale);
            }
        }

        private void Add(Fish prefab, float angle, float radius, float height, float speed, float scale)
        {
            // Sin Initialize no avanza solo ni se puede tocar.
            Transform body = Instantiate(prefab, transform).transform;
            body.gameObject.SetActive(false);
            swimmers.Add(new Swimmer
            {
                body = body, angle = angle, radius = radius, height = height, speed = speed, scale = scale,
                phase = Random.value
            });
        }

        private void Update()
        {
            bool wanted = !flow.IsInSession;
            if (wanted && !present)
            {
                transform.position = new Vector3(head.position.x, 0f, head.position.z);
                if (amount <= 0f) foreach (Swimmer swimmer in swimmers) swimmer.body.gameObject.SetActive(true);
                bubbles.Play();
            }
            else if (!wanted && present) bubbles.Stop();
            present = wanted;

            if (!wanted && amount <= 0f) return;
            amount = Mathf.MoveTowards(amount, wanted ? 1f : 0f, Time.deltaTime / fadeSeconds);

            foreach (Swimmer swimmer in swimmers) Move(swimmer);
        }

        private void Move(Swimmer swimmer)
        {
            swimmer.angle += swimmer.speed / swimmer.radius * Time.deltaTime;
            float wave = (Time.time * 0.12f + swimmer.phase) * 2f * Mathf.PI;

            var around = new Vector3(Mathf.Sin(swimmer.angle), 0f, Mathf.Cos(swimmer.angle));
            Vector3 ahead = new Vector3(around.z, 0f, -around.x) * Mathf.Sign(swimmer.speed);
            ahead.y = Mathf.Cos(wave) * 0.2f;

            swimmer.body.localPosition = around * swimmer.radius + Vector3.up * (swimmer.height + Mathf.Sin(wave) * 0.12f);
            swimmer.body.localRotation = Quaternion.LookRotation(ahead);
            swimmer.body.localScale = Vector3.one * (swimmer.scale * Mathf.SmoothStep(0f, 1f, amount));
            if (amount <= 0f) swimmer.body.gameObject.SetActive(false);
        }

        private static float Pick(Vector2 range) => Random.Range(range.x, range.y);
    }
}
