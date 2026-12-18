using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EvaVr.Combat
{
    internal sealed class AtContactFacets : MonoBehaviour
    {
        private Mesh _mesh;
        private Material _faces;
        private Material _rims;
        private MeshRenderer _renderer;

        internal bool Initialize()
        {
            var shader = Resources.Load<Shader>("Shaders/CockpitHologram");
            if (shader == null || !shader.isSupported) return false;
            _faces = new Material(shader) { name = "AT amber contact facets" };
            _rims = new Material(shader) { name = "AT gold contact edges" };
            _mesh = BuildMesh();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterials = new[] { _faces, _rims };
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
            return true;
        }

        internal void Draw(Vector3 point, Vector3 normal, float age, bool heavy, bool parry)
        {
            if (_renderer == null) return;
            _renderer.enabled = age >= 0f && age < .32f;
            if (!_renderer.enabled) return;
            float p = age / .32f;
            float intensity = (1f - Mathf.SmoothStep(0f, 1f, p)) * (heavy ? 1f : .85f);
            transform.SetPositionAndRotation(point - normal * .045f, Quaternion.LookRotation(normal));
            transform.localScale = Vector3.one * Mathf.Lerp(.76f, 1.18f, p) * (heavy ? 1.18f : 1f);
            _faces.color = new Color(1f, parry ? .70f : .39f, .075f, intensity * .31f);
            _rims.color = new Color(1f, parry ? .91f : .68f, .23f, intensity * .87f);
        }

        private static Mesh BuildMesh()
        {
            const float size = .40f;
            var vertices = new List<Vector3>(91);
            var faces = new List<int>(126);
            var rims = new List<int>(252);
            for (int cell = 0; cell < 7; cell++)
            {
                float direction = Mathf.PI * cell / 3f;
                Vector3 center = cell == 0 ? Vector3.zero : new Vector3(Mathf.Cos(direction), Mathf.Sin(direction), 0f)
                    * (.734f + .035f * (cell % 2));
                center.z = cell == 0 ? 0f : -.035f - .024f * (cell % 3);
                float radius = cell == 0 ? size : size * (.67f + .08f * (cell % 3));
                int pivot = vertices.Count;
                vertices.Add(center);
                for (int side = 0; side < 6; side++)
                {
                    float angle = Mathf.PI / 6f + side * Mathf.PI / 3f;
                    Vector3 rim = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                    rim.z = cell == 0 ? -.023f : -.05f * Mathf.Cos(angle - direction);
                    vertices.Add(center + rim);
                    vertices.Add(center + rim * .86f);
                }
                for (int side = 0; side < 6; side++)
                {
                    int outer = pivot + 1 + side * 2;
                    int next = pivot + 1 + ((side + 1) % 6) * 2;
                    faces.Add(pivot); faces.Add(outer + 1); faces.Add(next + 1);
                    rims.Add(outer); rims.Add(next); rims.Add(outer + 1);
                    rims.Add(outer + 1); rims.Add(next); rims.Add(next + 1);
                }
            }

            var mesh = new Mesh { name = "AT contact hex facets", subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(faces, 0);
            mesh.SetTriangles(rims, 1);
            return mesh;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_faces != null) Destroy(_faces);
            if (_rims != null) Destroy(_rims);
        }
    }
}
