using UnityEngine;

namespace EvaVr.Fx
{
    /// <summary>Attached to a spawned hit-spark primitive: grows it and fades it out, then self-destructs.</summary>
    public class HitFlash : MonoBehaviour
    {
        [SerializeField] private float lifetime = 0.25f;
        [SerializeField] private float growTo = 0.3f;

        private float _age;
        private Vector3 _startScale;
        private Renderer _renderer;
        private Color _baseColor;

        private void Awake()
        {
            _startScale = transform.localScale;
            _renderer = GetComponent<Renderer>();
            _baseColor = _renderer.material.color;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / lifetime);

            transform.localScale = Vector3.Lerp(_startScale, Vector3.one * growTo, t);
            Color c = _baseColor;
            c.a = 1f - t;
            _renderer.material.color = c;

            if (_age >= lifetime)
                Destroy(gameObject);
        }
    }
}
