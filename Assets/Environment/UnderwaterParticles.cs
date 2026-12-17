using UnityEngine;
using UnityEngine.Rendering;

namespace IntoTheBlue
{
    /// <summary>
    /// Particulas en suspension alrededor del paciente. Crea y configura su propio ParticleSystem.
    /// Colocar en un objeto en (0,0,0) y asignar un material de particulas transparente.
    /// </summary>
    public class UnderwaterParticles : MonoBehaviour
    {
        [SerializeField] private Material particleMaterial;
        [SerializeField, Range(50, 1000)] private int count = 300;
        [SerializeField] private Vector3 volume = new Vector3(10f, 3f, 10f);
        [SerializeField] private Vector2 sizeRange = new Vector2(0.008f, 0.025f);
        [SerializeField] private Color color = new Color(0.8f, 0.95f, 1f, 0.45f);
        [SerializeField, Min(1f)] private float lifetime = 12f;

        private void Start()
        {
            if (particleMaterial == null)
            {
                UnityEngine.Debug.LogError("[UnderwaterParticles] Falta asignar 'particleMaterial'.");
                return;
            }

            var holder = new GameObject("Particles");
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = new Vector3(0f, volume.y * 0.5f, 0f);

            var system = holder.AddComponent<ParticleSystem>();
            // Arranca solo al crearse: hay que pararlo para poder configurar 'prewarm'.
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = lifetime;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeRange.x, sizeRange.y);
            main.startColor = color;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = system.emission;
            emission.rateOverTime = count / lifetime;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = volume;

            // Deriva lenta. Los tres ejes deben usar el mismo modo de curva.
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0.04f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.03f;
            noise.frequency = 0.3f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            // Aparecen y desaparecen suavemente.
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f),
                    new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f)
                });

            var colorOverLifetime = system.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = fade;

            var particleRenderer = holder.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = particleMaterial;
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;

            system.Play();
        }
    }
}
