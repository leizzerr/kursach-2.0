using System;
using System.Collections.Generic;
using EvaVr.Combat;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EvaVr.Player
{
    [DefaultExecutionOrder(260)]
    internal sealed class CockpitStatusBootPreview : MonoBehaviour
    {
        private static readonly string[] Names = { "Из проекторов", "От центра к краям", "Диагностика", "От краёв к центру" };
        private const float Duration = 2.15f;
        private static readonly int Reveal = Shader.PropertyToID("_BootReveal");
        private static readonly int RevealX = Shader.PropertyToID("_BootX");
        private static readonly int RevealY = Shader.PropertyToID("_BootY");

        private sealed class DisplayPart
        {
            public Renderer Renderer;
            public Vector3 CockpitPosition;
            public bool Visible, IsLabel, SupportsReveal;
        }

        private sealed class Display
        {
            public readonly List<DisplayPart> Parts = new List<DisplayPart>();
            public Vector3 Center;
            public Vector2 HalfSize = Vector2.one;
        }

        private MaterialPropertyBlock properties;
        private readonly Display hull = new Display();
        private readonly Display field = new Display();
        private int current = -1;
        private int next;
        private float started;
        private bool scripted;

        private void Awake()
        {
            properties = new MaterialPropertyBlock();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                string name = renderer.name;
                if (name.Contains("Projector") || name.EndsWith("Emitter", StringComparison.Ordinal)) continue;
                Display display;
                if (name.StartsWith("Hull_Holo", StringComparison.Ordinal) || name == "Hull_ScreenGlass" || name == "Hull_ProjectionGuide")
                    display = hull;
                else if (name.StartsWith("AT_Holo", StringComparison.Ordinal) || name == "AT_ScreenGlass" || name == "AT_ProjectionGuide")
                    display = field;
                else continue;
                display.Parts.Add(new DisplayPart
                {
                    Renderer = renderer,
                    IsLabel = renderer.GetComponent<TextMesh>() != null,
                    SupportsReveal = renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty(Reveal)
                });
            }
        }

        private void LateUpdate()
        {
            if (scripted) return;
            if (BattleFlow.DeveloperToolsVisible && BattleFlow.AllowsCombat && PreviewPressed())
            {
                ReplayActivation(next);
                next = (next + 1) % Names.Length;
            }
            if (current < 0) return;
            float age = Time.unscaledTime - started;
            if (age >= Duration || !BattleFlow.AllowsCombat || !BattleFlow.DeveloperToolsVisible) Restore();
            else ApplyActivationFrame(age);
        }

        private static bool PreviewPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F6);
#else
            return false;
#endif
        }

        internal void PrepareHatchActivation()
        {
            scripted = true;
            ReplayActivation(3);
        }

        internal void SetHatchActivationTime(float elapsed)
        {
            ApplyActivationFrame(elapsed);
        }

        private void ReplayActivation(int variant)
        {
            Restore();
            CacheDisplay(hull);
            CacheDisplay(field);
            started = Time.unscaledTime;
            current = variant;
            ApplyActivationFrame(0f);
        }

        private void CacheDisplay(Display display)
        {
            foreach (var part in display.Parts)
            {
                var renderer = part.Renderer;
                part.CockpitPosition = transform.InverseTransformPoint(renderer.bounds.center);
                part.Visible = renderer.enabled;
                if (!renderer.name.EndsWith("_ScreenGlass", StringComparison.Ordinal) ||
                    !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;

                Bounds local = filter.sharedMesh.bounds;
                Matrix4x4 toCockpit = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Vector3 x = toCockpit.MultiplyVector(Vector3.right * local.extents.x);
                Vector3 y = toCockpit.MultiplyVector(Vector3.up * local.extents.y);
                Vector3 z = toCockpit.MultiplyVector(Vector3.forward * local.extents.z);
                display.Center = toCockpit.MultiplyPoint3x4(local.center);
                display.HalfSize = new Vector2(
                    Mathf.Max(.001f, Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x)),
                    Mathf.Max(.001f, Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y)));
            }
        }

        private void ApplyActivationFrame(float time)
        {
            switch (current)
            {
                case 0:
                    Project(hull, time - .10f, false);
                    Project(field, time - .43f, false);
                    break;
                case 1:
                    Project(hull, time - .19f, true);
                    Project(field, time - .19f, true);
                    break;
                case 2:
                    Diagnose(hull, time - .09f);
                    Diagnose(field, time - .28f);
                    break;
                case 3:
                    Project(hull, time - .10f, true, inward: true);
                    Project(field, time - .10f, true, inward: true);
                    break;
            }
        }

        private void Project(Display display, float age, bool fromCenter, bool inward = false)
        {
            float progress = Ease(age, .03f, fromCenter ? .73f : .55f);
            Matrix4x4 toCockpit = transform.worldToLocalMatrix;
            Vector4 horizontal = toCockpit.GetRow(0);
            Vector4 vertical = toCockpit.GetRow(1);
            horizontal.w -= display.Center.x;
            vertical.w -= display.Center.y;
            horizontal /= display.HalfSize.x;
            vertical /= display.HalfSize.y;
            Vector4 reveal = new Vector4(inward ? 3f : fromCenter ? 2f : 1f, progress, 0f, 0f);

            foreach (var part in display.Parts)
            {
                if (part.IsLabel)
                {
                    float delay = fromCenter ? .57f : .40f;
                    if (part.Renderer.name.EndsWith("_Sub", StringComparison.Ordinal)) delay += .18f;
                    part.Renderer.enabled = part.Visible && age >= delay;
                }
                else if (part.SupportsReveal)
                {
                    part.Renderer.enabled = part.Visible && progress > 0f;
                    if (part.Renderer.enabled) SetReveal(part, reveal, horizontal, vertical);
                }
                else
                {
                    part.Renderer.enabled = part.Visible && progress >= .75f;
                }
            }
        }

        private void SetReveal(DisplayPart part, Vector4 reveal, Vector4 horizontal, Vector4 vertical)
        {
            part.Renderer.GetPropertyBlock(properties);
            properties.SetVector(Reveal, reveal);
            properties.SetVector(RevealX, horizontal);
            properties.SetVector(RevealY, vertical);
            part.Renderer.SetPropertyBlock(properties);
        }

        private static void Diagnose(Display display, float age)
        {
            foreach (var part in display.Parts)
            {
                string name = part.Renderer.name;
                float delay = .24f;
                if (name.Contains("ScreenGlass") || name.Contains("Corner")) delay = .05f;
                else if (name.Contains("Gauge")) delay = .50f + .18f * Mathf.Clamp01((part.CockpitPosition.x - display.Center.x) + .5f);
                else if (name.EndsWith("_Title", StringComparison.Ordinal)) delay = .34f;
                else if (name.EndsWith("_Value", StringComparison.Ordinal)) delay = .77f;
                else if (name.EndsWith("_Sub", StringComparison.Ordinal)) delay = .96f;
                part.Renderer.enabled = part.Visible && age >= delay;
            }
        }

        private void Restore()
        {
            if (current < 0) return;
            Restore(hull);
            Restore(field);
            current = -1;
        }

        private void Restore(Display display)
        {
            foreach (var part in display.Parts)
            {
                if (part.Renderer == null) continue;
                part.Renderer.enabled = part.Visible;
                if (part.SupportsReveal) SetReveal(part, Vector4.zero, Vector4.zero, Vector4.zero);
            }
        }

        private static float Ease(float age, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, age));

        private void OnGUI()
        {
            if (current >= 0 && BattleFlow.DeveloperToolsVisible && BattleFlow.AllowsCombat)
                GUI.Box(new Rect(12f, 47f, 250f, 26f), "F6 · " + Names[current]);
        }

        private void OnDisable() => Restore();
    }
}
