using UnityEngine;
using UnityEngine.Rendering;
using EvaVr.Visuals;

namespace EvaVr.Combat
{
    /// <summary>External shield geometry, visible through the cockpit's live camera.</summary>
    [DefaultExecutionOrder(180)]
    public sealed class AtFieldVisual : MonoBehaviour
    {
        internal const float StandOff = 3.2f;
        private MechHealth health;
        private AtContactFacets contactFacets;
        private AngelController angel;
        private Transform eye, field;
        private LineRenderer[] layers, pulses;
        private Material[] materials;
        private float visibility, guardAlignment;
        private bool blueHour;
        private Vector3 guardPoint;
        private void Start()
        {
            health = GetComponent<MechHealth>();
            blueHour = gameObject.scene.name == BattleFlow.VisualArena;
            angel = FindFirstObjectByType<AngelController>();
            var camera = GetComponentInChildren<Camera>();
            eye = camera != null ? camera.transform : transform;
            field = new GameObject("Mech_ATField").transform;
            field.SetParent(transform, false);
            layers = new LineRenderer[7];
            pulses = new LineRenderer[3];
            materials = new Material[10];
            for (int i = 0; i < 10; i++)
            {
                var material = new Material(RuntimeShader.SelectLit()) { name = "AT field energy " + i };
                bool builtIn = GraphicsSettings.currentRenderPipeline == null;
                if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 2f);
                if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
                if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
                if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.One);
                material.SetOverrideTag("RenderType", "Transparent");
                material.DisableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.EnableKeyword(builtIn ? "_ALPHABLEND_ON" : "_SURFACE_TYPE_TRANSPARENT");
                material.EnableKeyword("_EMISSION");
                material.renderQueue = (int)RenderQueue.Transparent;
                materials[i] = material;
                var go = new GameObject(i < 7 ? "AT concentric hexagon" : "AT impact wave");
                go.layer = 2;
                go.transform.SetParent(field, false);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.loop = true;
                line.positionCount = 6;
                line.numCornerVertices = 2;
                line.widthMultiplier = i < 7 ? 0.025f + i * 0.0025f : 0.045f;
                line.sharedMaterial = material;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                if (i < 7) layers[i] = line; else pulses[i - 7] = line;
            }
            field.gameObject.SetActive(false);
            if (blueHour)
            {
                var contact = new GameObject("Янтарные грани контакта АТ-поля") { layer = 2 };
                contact.transform.SetParent(transform, false);
                contactFacets = contact.AddComponent<AtContactFacets>();
                if (!contactFacets.Initialize()) Destroy(contact);
            }
        }
        private static void Hexagon(LineRenderer line, float radius, Vector3 centre)
        {
            for (int j = 0; j < 6; j++)
            {
                float a = Mathf.PI / 6f + j * Mathf.PI / 3f;
                line.SetPosition(j, centre + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
        }
        private static void Colorize(Material material, Color color, float intensity)
        {
            color.a = Mathf.Clamp01(intensity);
            Color baseColor = color;
            baseColor.r *= intensity; baseColor.g *= intensity; baseColor.b *= intensity;
            material.color = baseColor;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", baseColor);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * intensity * 2f);
        }
        private void LateUpdate()
        {
            if (field == null || health == null) return;
            bool active = BattleFlow.AllowsCombat && health.AtFieldActive && !health.IsDead;
            float age = Time.time - health.LastBlockTime;
            Vector3 impactNormal = health.LastBlockDirection.sqrMagnitude > .001f ? -health.LastBlockDirection : transform.forward;
            if (contactFacets != null)
                contactFacets.Draw(health.LastBlockPoint, impactNormal, BattleFlow.AllowsCombat ? age : -1f,
                    health.LastBlockWasHeavy, health.LastBlockWasParry);
            bool heavyFlash = BattleFlow.AllowsCombat && health.LastBlockWasHeavy && age < .18f;
            visibility = Mathf.MoveTowards(visibility, active || heavyFlash ? 1f : 0f, Time.deltaTime * (heavyFlash ? 14f : 5f));
            field.gameObject.SetActive(visibility > 0.001f);
            if (visibility <= 0.001f)
            {
                guardAlignment = 0f;
                return;
            }
            bool impactVisible = age >= 0f && age < .52f;
            Vector3 center = eye.position + transform.forward * StandOff;
            Vector3 guardPointThisFrame = default;
            bool guarding = active && angel != null && angel.TryGetPendingBlockPoint(out guardPointThisFrame);
            if (guarding) guardPoint = guardPointThisFrame;
            guardAlignment = Mathf.MoveTowards(guardAlignment, guarding ? 1f : 0f, Time.deltaTime * 6f);
            Vector3 trackedCenter = new Vector3(guardPoint.x, eye.position.y, guardPoint.z);
            Vector3 forward = transform.forward;
            if (guardAlignment > 0f && angel != null)
            {
                Vector3 towardAngel = Vector3.ProjectOnPlane(angel.transform.position - transform.position, Vector3.up);
                if (towardAngel.sqrMagnitude > .001f)
                    forward = Vector3.Slerp(forward, towardAngel.normalized, guardAlignment);
                center = Vector3.Lerp(center, trackedCenter, guardAlignment);
            }
            float impactWeight = impactVisible ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.14f, .52f, age)) : 0f;
            Vector3 blockCenter = health.LastBlockPoint;
            blockCenter.y = eye.position.y;
            field.SetPositionAndRotation(Vector3.Lerp(center, blockCenter, impactWeight),
                Quaternion.Slerp(Quaternion.LookRotation(forward, Vector3.up), Quaternion.LookRotation(impactNormal, Vector3.up), impactWeight));
            field.localScale = Vector3.one * Mathf.Lerp(.85f, 1f, visibility);
            float energy = health.LastBlockWasHeavy ? 1.45f : 1f;
            Color waveColor = health.LastBlockWasParry ? new Color(.94f, 1f, 1f) : new Color(1f, .8f, .35f);
            float hitFlash = impactVisible ? Mathf.Exp(-age * 10f) : 0f;
            float idleGlow = blueHour ? .19f : .28f;
            for (int i = 0; i < layers.Length; i++)
            {
                float radius = 0.55f + i * 0.34f;
                Hexagon(layers[i], radius, Vector3.zero);
                float shimmer = 0.9f + 0.1f * Mathf.Sin(Time.time * 3f - i * 0.7f);
                Color color = Color.Lerp(new Color(1f, 0.48f, 0.07f), waveColor, hitFlash);
                Colorize(materials[i], color, visibility * (idleGlow * shimmer + hitFlash * 0.7f));
                layers[i].widthMultiplier = 0.025f + i * 0.0025f + hitFlash * .04f * energy;
            }
            Vector3 impactCentre = field.InverseTransformPoint(health.LastBlockPoint);
            impactCentre.z = -.025f;
            for (int i = 0; i < pulses.Length; i++)
            {
                float p = (age - i * 0.065f) / 0.4f;
                bool visible = p >= 0f && p <= 1f;
                pulses[i].enabled = visible;
                if (!visible) continue;
                Hexagon(pulses[i], Mathf.Lerp(.08f, 2.5f * energy, p), impactCentre);
                Colorize(materials[7 + i], waveColor, visibility * (1f - p) * .8f * energy);
            }
        }
        private void OnDestroy()
        {
            if (field != null) Destroy(field.gameObject);
            if (contactFacets != null) Destroy(contactFacets.gameObject);
            if (materials != null) foreach (var material in materials) if (material != null) Destroy(material);
        }
    }
}
