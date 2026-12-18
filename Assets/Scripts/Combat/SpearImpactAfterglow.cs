using EvaVr.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace EvaVr.Combat
{
    internal sealed class SpearImpactAfterglow : MonoBehaviour
    {
        private const float Duration = 1.02f;
        private const float SecondSnowWave = .19f;
        private static readonly int Tint = Shader.PropertyToID("_Color");

        private readonly LineRenderer[] _arcs = new LineRenderer[3];
        private Material _material;
        private MaterialPropertyBlock _properties;
        private SnowStrikeBurst _snow;
        private Vector3 _impactPoint;
        private Quaternion _orientation;
        private float _age;
        private bool _canLiftSnow;
        private bool _secondWaveSent;

        internal void Begin(Vector3 point, Vector3 incoming)
        {
            if (_material == null && !Install()) return;
            _impactPoint = point;
            _orientation = Quaternion.LookRotation(incoming);
            _age = 0f;
            _secondWaveSent = false;
            _canLiftSnow = Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.z)) < ArenaMovementBounds.PlazaLimit;
            enabled = true;
            if (_canLiftSnow)
                _snow.EmitShockRing(GroundPoint, .38f, 20, 7.6f);
            Draw();
        }

        private Vector3 GroundPoint => new Vector3(_impactPoint.x, .14f, _impactPoint.z);

        private bool Install()
        {
            var shader = Resources.Load<Shader>("Shaders/CockpitHologram");
            if (shader == null || !shader.isSupported) return false;
            _material = new Material(shader) { name = "Последний свет прорыва АТ-поля" };
            _properties = new MaterialPropertyBlock();
            _snow = gameObject.AddComponent<SnowStrikeBurst>();
            for (int i = 0; i < _arcs.Length; i++)
            {
                var node = new GameObject("Дуга послесвечения ульты") { layer = 2 };
                node.transform.SetParent(transform, false);
                var arc = node.AddComponent<LineRenderer>();
                arc.useWorldSpace = true;
                arc.sharedMaterial = _material;
                arc.positionCount = 15;
                arc.shadowCastingMode = ShadowCastingMode.Off;
                arc.receiveShadows = false;
                _arcs[i] = arc;
            }
            return true;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_canLiftSnow && !_secondWaveSent && _age >= SecondSnowWave)
            {
                _secondWaveSent = true;
                _snow.EmitShockRing(GroundPoint, 2.45f, 24, 5.2f);
            }
            Draw();
            if (_age >= Duration) enabled = false;
        }

        private void Draw()
        {
            for (int i = 0; i < _arcs.Length; i++)
            {
                var arc = _arcs[i];
                float life = (_age - i * .038f) / (Duration - i * .12f);
                arc.enabled = life >= 0f && life < 1f;
                if (!arc.enabled) continue;

                float expansion = 1f - (1f - life) * (1f - life);
                float radius = Mathf.Lerp(.25f + i * .11f, 1.94f + i * .34f, expansion);
                float span = Mathf.Lerp(1.48f, .52f, life);
                float angle = i * 2f * Mathf.PI / _arcs.Length + life * (.35f + .18f * i);
                for (int sample = 0; sample < arc.positionCount; sample++)
                {
                    float t = sample / (arc.positionCount - 1f);
                    float a = angle + (t - .5f) * span;
                    float facet = sample % 4 == 2 ? .93f : 1f;
                    Vector3 local = new Vector3(Mathf.Cos(a) * radius * facet,
                        Mathf.Sin(a) * radius * facet, .12f * i - .26f * life);
                    arc.SetPosition(sample, _impactPoint + _orientation * local);
                }
                var color = Color.Lerp(new Color(1f, .87f, .54f), new Color(1f, .32f, .12f), life);
                color.a = (1f - life) * (1f - life) * Mathf.Lerp(.88f, .66f, i / 2f);
                arc.widthMultiplier = Mathf.Lerp(.095f, .019f, life);
                _properties.SetColor(Tint, color);
                arc.SetPropertyBlock(_properties);
            }
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
