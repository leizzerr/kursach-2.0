using System;
using System.Collections.Generic;
using UnityEngine;

namespace EvaVr.Combat
{
    /// <summary>Short local facade effects driven by a heavy impact or spear discharge.</summary>
    internal sealed class CityImpactReaction : MonoBehaviour
    {
        private const float Range = 42f;
        private const float Duration = 1.15f;
        private const float UltimateDuration = 1.45f;
        private static readonly int CityPulse = Shader.PropertyToID("_IronSeraphCityPulse");
        private readonly List<MeshRenderer> signs = new List<MeshRenderer>();
        private readonly List<MeshRenderer> windows = new List<MeshRenderer>();
        private readonly MeshRenderer[] affectedWindows = new MeshRenderer[9];
        private readonly MaterialPropertyBlock[] savedWindows = new MaterialPropertyBlock[9];
        private MaterialPropertyBlock properties;
        private MechHealth mech;
        private AngelController angel;
        private MeshRenderer sign;
        private MaterialPropertyBlock savedSign;
        private Vector3 impactPoint;
        private ParticleSystem dust;
        private Material dustMaterial;
        private Texture2D dustSprite;
        private float started;
        private bool ultimate;

        internal void Initialize(AngelController source)
        {
            angel = source;
            mech = FindFirstObjectByType<MechHealth>();
            properties = new MaterialPropertyBlock();
            savedSign = new MaterialPropertyBlock();
            for (int i = 0; i < savedWindows.Length; i++) savedWindows[i] = new MaterialPropertyBlock();
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                var material = renderer.sharedMaterial;
                if (material == null) continue;
                if (material.name == "Environment_Sign" && material.HasProperty("_SignShake")) signs.Add(renderer);
                if (renderer.bounds.size.sqrMagnitude > 144f) continue;
                if (material.name.StartsWith("Environment_Window", StringComparison.Ordinal) ||
                    material.name == "Infill glazing") windows.Add(renderer);
            }
            angel.PoleImpact += React;
            enabled = false;
        }

        private static MeshRenderer Closest(List<MeshRenderer> candidates, Vector3 point, MeshRenderer[] skip = null,
            Camera view = null)
        {
            float best = view == null ? Range * Range : 64f * 64f;
            MeshRenderer result = null;
            foreach (var candidate in candidates)
            {
                if (candidate == null || (skip != null && Array.IndexOf(skip, candidate) >= 0)) continue;
                if (view != null)
                {
                    Vector3 screen = view.WorldToViewportPoint(candidate.bounds.center);
                    if (screen.z <= 0f || screen.x < .05f || screen.x > .95f || screen.y < .24f || screen.y > .94f)
                        continue;
                }
                Vector3 offset = candidate.bounds.ClosestPoint(point) - point;
                offset.y *= .65f;
                if (offset.sqrMagnitude >= best) continue;
                best = offset.sqrMagnitude;
                result = candidate;
            }
            return result;
        }

        private void React(Vector3 point) => BeginReaction(point, null, false);

        internal void ReactToUltimate(Vector3 point, Camera view) => BeginReaction(point, view, true);

        private void BeginReaction(Vector3 point, Camera view, bool strong)
        {
            Restore();
            ultimate = strong;
            sign = Closest(signs, point);
            if (sign != null) sign.GetPropertyBlock(savedSign);
            impactPoint = point;
            int count = ultimate ? affectedWindows.Length : 3;
            for (int i = 0; i < count; i++)
            {
                affectedWindows[i] = Closest(windows, point, affectedWindows, view);
                if (affectedWindows[i] != null) affectedWindows[i].GetPropertyBlock(savedWindows[i]);
            }
            if (!ultimate && sign == null && affectedWindows[0] == null) return;
            for (int i = 0; i < (ultimate ? 3 : 1); i++)
            {
                int facadeIndex = ultimate ? i * 3 : 0;
                var facade = affectedWindows[facadeIndex];
                if (facade != null)
                    EmitDust(facade.bounds.ClosestPoint(view != null ? view.transform.position : point), point);
            }
            if (ultimate && affectedWindows[0] == null && view != null)
                EmitCurbDust(view, point);
            started = Time.time;
            enabled = true;
            Update();
        }

        private void EmitCurbDust(Camera view, Vector3 point)
        {
            const float curb = 30.5f;
            Vector3 eye = view.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .001f) return;
            // Find the near side of the curb even where the street windows are part of a merged mesh.
            float x = Mathf.Abs(forward.x) > .001f ? (curb * Mathf.Sign(forward.x) - eye.x) / forward.x : float.PositiveInfinity;
            float z = Mathf.Abs(forward.z) > .001f ? (curb * Mathf.Sign(forward.z) - eye.z) / forward.z : float.PositiveInfinity;
            float distance = Mathf.Min(x, z);
            if (distance < 1f) return;
            Vector3 centre = eye + forward * (distance - 1f);
            centre.y = 1.8f;
            Vector3 across = Vector3.Cross(Vector3.up, forward);
            for (int i = -1; i <= 1; i++)
                EmitDust(centre + across * (i * 3.1f), point);
        }

        internal void EmitUltimateGroundDust(Vector3 launch)
        {
            Vector3 ground = new Vector3(launch.x, .14f, launch.z);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * .25f;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                EmitDust(ground + outward * 1.55f, ground + outward * 3f, true);
            }
        }

        private void Update()
        {
            float age = Time.time - started;
            if (age >= (ultimate ? UltimateDuration : Duration))
            {
                Restore();
                enabled = false;
                return;
            }
            if (ultimate)
                Shader.SetGlobalVector(CityPulse, new Vector4(impactPoint.x, impactPoint.y, impactPoint.z, 6f + age * 83f));
            if (sign != null)
            {
                sign.GetPropertyBlock(properties);
                float bounce = (ultimate ? .46f : .21f) * Mathf.Sin(age * 42f) * Mathf.Exp(-age * 6f);
                properties.SetVector("_SignShake", new Vector4(impactPoint.x, impactPoint.y, impactPoint.z, bounce));
                sign.SetPropertyBlock(properties);
            }
            for (int i = 0; i < affectedWindows.Length; i++)
            {
                var window = affectedWindows[i];
                if (window == null) continue;
                float delay = ultimate ? Vector3.Distance(window.bounds.center, impactPoint) / 100f : .07f * i;
                float f = age - delay;
                bool flash = ultimate && f >= 0f && f < .20f;
                bool dark = ultimate ? f >= .20f && f < .59f
                    : f >= 0f && (f < .09f || (f > .14f && f < .34f + i * .035f));
                if (!dark && !flash)
                {
                    window.SetPropertyBlock(savedWindows[i]);
                    continue;
                }
                window.GetPropertyBlock(properties);
                Color baseColor = flash ? new Color(.92f, .45f, .13f) : window.sharedMaterial.color * (ultimate ? .10f : .31f);
                baseColor.a = 1f;
                properties.SetColor("_Color", baseColor);
                properties.SetColor("_BaseColor", baseColor);
                properties.SetColor("_EmissionColor", flash ? new Color(1.4f, .55f, .14f) : Color.black);
                window.SetPropertyBlock(properties);
            }
        }

        private void EmitDust(Vector3 at, Vector3 impact, bool ground = false)
        {
            if (dust == null) BuildDust();
            if (dust == null) return;
            if (dust.isStopped) dust.Play();
            Vector3 towardStreet = Vector3.ProjectOnPlane(impact - at, Vector3.up).normalized;
            if (mech != null && towardStreet == Vector3.zero)
                towardStreet = (mech.transform.position - at).normalized;
            int count = ground ? 3 : ultimate ? 17 : 13;
            float scale = ground ? 1.55f : ultimate ? 2.8f : 1f;
            for (int i = 0; i < count; i++)
            {
                var particle = new ParticleSystem.EmitParams
                {
                    position = at + towardStreet * (.24f * scale) + UnityEngine.Random.insideUnitSphere * (.42f * scale),
                    velocity = towardStreet * (UnityEngine.Random.Range(.35f, 1.3f) * scale) + Vector3.up * (ground ? .85f : -.32f),
                    startSize = UnityEngine.Random.Range(.27f, .67f) * scale
                };
                dust.Emit(particle, 1);
            }
        }

        private void BuildDust()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            dustSprite = new Texture2D(24, 24, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                {
                    float radial = Mathf.Clamp01(1f - new Vector2((x - 11.5f) / 11f, (y - 11.5f) / 11f).magnitude);
                    dustSprite.SetPixel(x, y, new Color(1f, 1f, 1f, radial * radial));
                }
            dustSprite.Apply(false, true);
            dustMaterial = new Material(shader) { mainTexture = dustSprite };
            var go = new GameObject("Пыль с фасада");
            go.transform.SetParent(transform, false);
            dust = go.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.15f);
            main.startColor = new Color(.64f, .58f, .50f, .62f);
            main.maxParticles = 80;
            main.gravityModifier = .14f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = dust.emission;
            emission.enabled = false;
            var fade = dust.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.9f, .16f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dustMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Restore()
        {
            if (ultimate) Shader.SetGlobalVector(CityPulse, Vector4.zero);
            ultimate = false;
            if (sign != null) sign.SetPropertyBlock(savedSign);
            sign = null;
            for (int i = 0; i < affectedWindows.Length; i++)
            {
                if (affectedWindows[i] != null) affectedWindows[i].SetPropertyBlock(savedWindows[i]);
                affectedWindows[i] = null;
            }
        }

        private void OnDestroy()
        {
            if (angel != null) angel.PoleImpact -= React;
            Restore();
            if (dustMaterial != null) Destroy(dustMaterial);
            if (dustSprite != null) Destroy(dustSprite);
        }
    }
}
