using UnityEngine;
using UnityEngine.Rendering;

namespace EvaVr.Combat
{
    internal sealed class SnowStrikeBurst : MonoBehaviour
    {
        private ParticleSystem _particles;
        private Material _material;
        private System.Random _random = new System.Random(1471);

        internal void Emit(Vector3 point, Vector3 incoming, bool heavy)
        {
            if (_particles == null && !Install()) return;
            Vector3 direction = Vector3.ProjectOnPlane(incoming, Vector3.up).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
            Vector3 sideways = Vector3.Cross(Vector3.up, direction);
            int count = heavy ? 38 : 26;
            _particles.Play();
            for (int i = 0; i < count; i++)
            {
                bool powder = i % 4 == 0;
                float lateral = Between(-1f, 1f);
                float forwardSpeed = Between(4.0f, 8.1f) * (heavy ? 1.18f : 1f);
                float upSpeed = Between(1.40f, 3.10f) * (powder ? .74f : 1f);
                Vector3 origin = point + sideways * lateral * .19f;
                Vector3 velocity = direction * forwardSpeed + sideways * lateral * 5.2f;
                EmitParticle(origin, velocity, upSpeed, powder);
            }
        }

        internal void EmitShockRing(Vector3 point, float radius, int count, float speed)
        {
            if (_particles == null && !Install()) return;
            _particles.Play();
            float phase = Between(0f, Mathf.PI * 2f);
            for (int i = 0; i < count; i++)
            {
                float angle = phase + 2f * Mathf.PI * i / count + Between(-.09f, .09f);
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float distance = radius * Between(.86f, 1.16f);
                bool powder = i % 3 == 0;
                EmitParticle(point + outward * distance, outward * speed * Between(.70f, 1.22f),
                    Between(1.2f, powder ? 2.0f : 2.75f), powder);
            }
        }

        private void EmitParticle(Vector3 point, Vector3 velocity, float upSpeed, bool powder)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = point + Vector3.up * .085f,
                velocity = velocity + Vector3.up * upSpeed,
                startLifetime = Between(.76f, .97f) * (2f * upSpeed / (9.81f * .85f)),
                startSize = powder ? Between(.30f, .47f) : Between(.10f, .23f),
                startColor = powder ? new Color(.69f, .77f, .92f, .62f) : new Color(.84f, .91f, 1f, .91f)
            };
            _particles.Emit(particle, 1);
        }

        private float Between(float low, float high) => Mathf.Lerp(low, high, (float)_random.NextDouble());

        private bool Install()
        {
            var shader = Resources.Load<Shader>("Shaders/ArenaSnowflake");
            if (shader == null || !shader.isSupported) return false;
            _material = new Material(shader) { name = "Snow kicked up by Angel strikes" };
            _material.SetFloat("_GroundBurst", 1f);
            var emitter = new GameObject("Веер снега от удара") { layer = 2 };
            emitter.transform.SetParent(transform, false);
            _particles = emitter.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = 48;
            main.gravityModifier = .85f;
            var emission = _particles.emission;
            emission.enabled = false;
            var shape = _particles.shape;
            shape.enabled = false;
            var colors = _particles.colorOverLifetime;
            colors.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.82f, .42f), new GradientAlphaKey(0f, 1f) });
            colors.color = fade;
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return true;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
