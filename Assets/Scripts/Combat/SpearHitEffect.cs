using UnityEngine;
using EvaVr.Visuals;

namespace EvaVr.Combat
{
    /// <summary>Short mesh flash and directional spark streaks. No collision or damage logic.</summary>
    public sealed class SpearHitEffect : MonoBehaviour
    {
        private static int nextSparkSeed = 197;
        private Material material;
        private LineRenderer[] sparks;
        private Vector3[] velocities;
        private Transform flash;
        private float age;
        private bool core;
        private float hullScale;
        private float flashSize;

        public static void Spawn(Vector3 point, Vector3 incomingDirection, bool coreHit)
        {
            var go = new GameObject(coreHit ? "Core_SpearImpact" : "Body_SpearImpact");
            go.transform.position = point - incomingDirection.normalized * 0.05f;
            go.AddComponent<SpearHitEffect>().Initialize(incomingDirection, coreHit);
        }

        internal static void SpawnHullHit(Vector3 point, Vector3 incomingDirection, bool heavy)
        {
            var go = new GameObject("Mech_HullImpact");
            go.transform.position = point - incomingDirection.normalized * .07f;
            go.AddComponent<SpearHitEffect>().Initialize(incomingDirection, false, heavy ? 1.5f : 1f);
        }

        private void Initialize(Vector3 direction, bool coreHit, float hull = 0f)
        {
            core = coreHit;
            hullScale = hull;
            flashSize = hull > 0f ? .62f * hull : core ? .38f : .18f;
            material = new Material(RuntimeShader.SelectLit()) { name = "Spear impact glow" };
            material.EnableKeyword("_EMISSION");
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "ContactFlash";
            sphere.layer = 2;
            sphere.transform.SetParent(transform, false);
            var collider = sphere.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            sphere.GetComponent<Renderer>().sharedMaterial = material;
            sphere.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flash = sphere.transform;
            flash.localScale = Vector3.one * flashSize;
            int count = hullScale > 0f ? Mathf.RoundToInt(15f * hullScale) : core ? 12 : 8;
            sparks = new LineRenderer[count];
            velocities = new Vector3[count];
            Vector3 outward = direction.sqrMagnitude > 0.001f ? -direction.normalized : Vector3.back;
            var random = new System.Random(unchecked(++nextSparkSeed));
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("ImpactSpark");
                go.layer = 2;
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = 2;
                line.sharedMaterial = material;
                line.startWidth = hullScale > 0f ? .024f * hullScale : core ? .018f : .012f;
                line.endWidth = 0.002f;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                Vector3 scatter = new Vector3((float)random.NextDouble() * 2f - 1f,
                    (float)random.NextDouble() * 2f - 0.5f, (float)random.NextDouble() * 2f - 1f);
                if (hullScale > 0f)
                {
                    Vector3 skid = Vector3.ProjectOnPlane(scatter, outward);
                    velocities[i] = (outward * .42f + skid * 1.7f + Vector3.up * .32f).normalized
                        * (3.8f + (float)random.NextDouble() * 2.4f) * hullScale;
                }
                else velocities[i] = (outward + scatter * 1.3f).normalized * (core ? 2.8f : 2f);
                sparks[i] = line;
            }
            ApplyColor(1f);
        }

        private void ApplyColor(float brightness)
        {
            Color color = core ? new Color(1f, 0.23f, 0.04f) : new Color(1f, 0.72f, 0.25f);
            if (hullScale > 0f) color = Color.Lerp(new Color(1f, .57f, .16f), new Color(1f, .97f, .89f), brightness);
            color *= brightness;
            color.a = 1f;
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * 3f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float lifetime = hullScale > 0f ? .49f : .38f;
            float life = Mathf.Clamp01(age / lifetime);
            if (flash != null)
            {
                float scale = flashSize * Mathf.Max(0f, 1f - age / 0.10f);
                flash.localScale = Vector3.one * scale;
            }
            for (int i = 0; i < sparks.Length; i++)
            {
                Vector3 p = velocities[i] * age + Vector3.down * age * age * 1.5f;
                sparks[i].SetPosition(0, p);
                sparks[i].SetPosition(1, p - velocities[i].normalized * (1f - life) * (hullScale > 0f ? .38f : .16f));
            }
            ApplyColor((1f - life) * (1f - life));
            if (age >= lifetime) Destroy(gameObject);
        }

        private void OnDestroy() { if (material != null) Destroy(material); }
    }
}
