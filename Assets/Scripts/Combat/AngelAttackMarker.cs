using UnityEngine;
using EvaVr.Visuals;

namespace EvaVr.Combat
{
    /// <summary>Shows the locked attack footprint and countdown; never applies damage.</summary>
    public sealed class AngelAttackMarker : MonoBehaviour
    {
        private AngelController angel;
        private GameObject marker;
        private LineRenderer outer, countdown;
        private Material material;
        private bool blueHour;
        private const int Segments = 64;

        internal static Color WarningHue(bool pole) =>
            pole ? new Color(.84f, .49f, 1f) : new Color(.63f, .82f, 1f);

        private void Awake()
        {
            angel = GetComponent<AngelController>();
            blueHour = gameObject.scene.name == BattleFlow.VisualArena;
            marker = new GameObject("Angel_LockedAttackMarker");
            material = new Material(RuntimeShader.SelectLit()) { name = "Angel attack warning" };
            material.EnableKeyword("_EMISSION");
            outer = Ring("Attack radius", blueHour ? .095f : .045f);
            countdown = Ring("Attack countdown", blueHour ? .049f : .025f);
            marker.SetActive(false);
        }
        private LineRenderer Ring(string name, float width)
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(marker.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = Segments;
            line.widthMultiplier = width;
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }
        private static void SetRadius(LineRenderer line, float radius)
        {
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
        }
        private void LateUpdate()
        {
            bool winding = angel.CurrentState == AngelController.State.Telegraph;
            bool swinging = angel.CurrentState == AngelController.State.Attack;
            bool warning = winding || (swinging && !angel.ContactResolved);
            bool impact = swinging && angel.ContactResolved && !blueHour;
            bool visible = BattleFlow.AllowsCombat && !angel.DebugStopped && (warning || impact);
            marker.SetActive(visible);
            if (!visible) return;
            Vector3 point = angel.AttackAimPoint;
            point.y = 0.05f;
            marker.transform.position = point;
            float p = winding ? .84f * angel.TelegraphProgress : warning
                ? Mathf.Lerp(.84f, 1f, angel.AttackProgress / angel.ContactProgress)
                : Mathf.InverseLerp(angel.ContactProgress, 1f, angel.AttackProgress);
            float pulse = Mathf.Sin(p * Mathf.PI * 8f);
            float brightness = warning ? (blueHour ? .82f + .18f * pulse : .65f + .35f * pulse) : 1f - p;
            Color warningColor = blueHour ? WarningHue(angel.HasPole)
                : angel.HasPole ? new Color(1f, .24f, .06f) : new Color(1f, .48f, .035f);
            Color color = (warning ? warningColor : new Color(1f, .08f, .02f)) * brightness;
            color.a = 1f;
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * 2f);
            SetRadius(outer, angel.AttackRadius * (impact ? 1f + p * 0.35f : 1f));
            countdown.enabled = warning;
            if (warning) SetRadius(countdown, angel.AttackRadius * Mathf.Lerp(0.95f, 0.05f, p));
        }
        private void OnDestroy()
        {
            if (marker != null) Destroy(marker);
            if (material != null) Destroy(material);
        }
    }
}
