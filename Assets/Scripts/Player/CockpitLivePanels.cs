using System.Collections.Generic;
using UnityEngine;
using EvaVr.Combat;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace EvaVr.Player
{
    /// <summary>One external camera feeds the complete display wall; UVs align across every seam.</summary>
    [DefaultExecutionOrder(250)]
    public sealed class CockpitLivePanels : MonoBehaviour
    {
        private sealed class Panel
        {
            public Transform transform;
            public Mesh mesh;
            public Vector3[] vertices;
            public Vector2[] uv;
            public Renderer renderer;
            public MaterialPropertyBlock properties;
            public Texture currentTexture;
            public Vector2 centre;
            public float powerDelay;
            public Matrix4x4 projection;
        }
        private readonly List<Panel> panels = new List<Panel>();
        private Camera pilot, external;
        private CockpitRenderLayer cockpitLayer;
        private RenderTexture target;
        private Material screenMaterial, centralSeamMaterial;
        [SerializeField, Min(0f)] private float waveDuration = .76f;
        private const float PanelBootDuration = .12f;
        private float waveEnd;
        private Texture2D powerGlow;
        private bool powerStarted;
        private bool studioPlayback;
        private float studioPowerAge;
        private bool directWorldView;
        private bool useScreenProjection;
        private bool powerWaveComplete;
        private float powerStart;
        private bool shutdownComplete;
        private int oldMask;
        private CameraClearFlags oldClear;
        private Color oldBackground;

        public void Initialize(Camera camera, bool studio = false)
        {
            pilot = camera;
            cockpitLayer = GetComponent<CockpitRenderLayer>();
            if (!studio && XRSettings.isDeviceActive && cockpitLayer != null)
            {
                EnableStereoWorld();
                return;
            }
            studioPlayback = studio;
            directWorldView = studio;
            bool builtIn = GraphicsSettings.currentRenderPipeline == null;
            Shader shader = null;
            if (builtIn && !studio && !XRSettings.isDeviceActive && gameObject.scene.name == BattleFlow.VisualArena)
                shader = Resources.Load<Shader>("Shaders/CockpitPanorama");
            useScreenProjection = shader != null && shader.isSupported;
            if (!useScreenProjection)
                shader = Shader.Find(builtIn ? "Unlit/Texture" : "Universal Render Pipeline/Unlit");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogError("Не найден шейдер экранов кабины");
                enabled = false;
                return;
            }
            screenMaterial = new Material(shader) { name = "Cockpit live panorama" };
            if (screenMaterial.HasProperty("_BaseColor")) screenMaterial.SetColor("_BaseColor", Color.white);
            powerGlow = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            { name = "Monitor power-on glow" };
            powerGlow.SetPixel(0, 0, new Color(0.07f, 0.20f, 0.15f));
            powerGlow.Apply();
            foreach (var filter in GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.name.StartsWith("Rounded_") || !filter.name.EndsWith("_Display")) continue;
                var renderer = filter.GetComponent<Renderer>();
                if (renderer == null) continue;
                var panel = new Panel
                {
                    renderer = renderer,
                    properties = new MaterialPropertyBlock(),
                    centre = transform.InverseTransformPoint(renderer.bounds.center)
                };
                if (!useScreenProjection)
                {
                    var mesh = Instantiate(filter.sharedMesh);
                    mesh.name = "LivePanel_" + filter.name;
                    mesh.MarkDynamic();
                    filter.sharedMesh = mesh;
                    panel.transform = filter.transform;
                    panel.mesh = mesh;
                    panel.vertices = mesh.vertices;
                    panel.uv = new Vector2[mesh.vertexCount];
                }
                panels.Add(panel);
                renderer.sharedMaterial = screenMaterial;
            }
            if (panels.Count == 0)
            {
                Debug.LogError("[CockpitPanels] Экранные поверхности Rounded_*_Display не найдены в модели.");
                enabled = false;
                return;
            }
            Debug.Log($"[CockpitPanels] Подключено экранов: {panels.Count}. Включение волной начнётся при старте боя.");
            ThinCentralSeams();
            PreparePowerWave();
            foreach (var panel in panels)
                SetPanelTexture(panel, Texture2D.blackTexture);
            oldMask = pilot.cullingMask;
            oldClear = pilot.clearFlags;
            oldBackground = pilot.backgroundColor;
            var go = new GameObject("Cockpit_ExternalFeed");
            go.transform.SetParent(studio ? transform : pilot.transform, false);
            external = go.AddComponent<Camera>();
            external.CopyFrom(pilot);
            external.cullingMask = oldMask & ~((1 << 30) | (1 << MechExterior.ExteriorLayer));
            external.depth = pilot.depth - 2f;
            external.stereoTargetEye = StereoTargetEyeMask.None;
            if (useScreenProjection) external.allowMSAA = true;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                external.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Base;
            // World is drawn once into the feed; the pilot sees it only on the physical panels.
            external.enabled = !studio;
            if (!studio) SetDirectWorldView(false);
            if (external.enabled)
                ResizeTarget();
        }

        private void EnableStereoWorld()
        {
            if (external != null)
            {
                external.enabled = false;
                external.targetTexture = null;
                Destroy(external.gameObject);
                external = null;
            }
            foreach (var panel in GetComponentsInChildren<MeshRenderer>(true))
                if (panel.name.StartsWith("Rounded_") && panel.name.EndsWith("_Display"))
                    panel.enabled = false;
            cockpitLayer.UseStereoWorld();
            Debug.Log("[Cockpit] Stereo world active. Desktop panorama and overlay disabled.");
            enabled = false;
        }

        private void ThinCentralSeams()
        {
            var shader = Resources.Load<Shader>("Shaders/CockpitHologram");
            if (shader == null || !shader.isSupported) return;

            Vector2 min = panels[0].centre;
            Vector2 max = min;
            var outlines = new Dictionary<string, Renderer>();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                if (renderer.name.StartsWith("Rounded_") && renderer.name.EndsWith("_Seam"))
                    outlines[renderer.name] = renderer;
            foreach (var panel in panels)
            {
                min = Vector2.Min(min, panel.centre);
                max = Vector2.Max(max, panel.centre);
            }
            Vector2 size = max - min;
            if (size.x < .001f || size.y < .001f) return;
            Vector2 center = (min + max) * .5f + Vector2.up * (.10f * size.y);
            foreach (var panel in panels)
            {
                Vector2 offset = panel.centre - center;
                float distance = new Vector2(offset.x / (.33f * size.x), offset.y / (.36f * size.y)).magnitude;
                if (distance >= 1f) continue;
                float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 1f, distance));
                var display = panel.renderer.transform;
                Vector3 oldScale = display.localScale;
                Vector3 nextScale = oldScale * (1f + .0025f * weight);
                // The imported objects share a model-space origin. Widen each display around its own center.
                display.localPosition += display.localRotation *
                    Vector3.Scale(panel.renderer.localBounds.center, oldScale - nextScale);
                display.localScale = nextScale;
                string seamName = display.name.Substring(0, display.name.Length - "_Display".Length) + "_Seam";
                if (weight > .45f && outlines.TryGetValue(seamName, out var seam))
                {
                    if (centralSeamMaterial == null)
                        centralSeamMaterial = new Material(shader)
                        {
                            name = "Тонкие контуры центральных экранов",
                            color = new Color(.033f, .046f, .065f, .76f)
                        };
                    seam.sharedMaterial = centralSeamMaterial;
                }
            }
        }

        private void PreparePowerWave()
        {
            Vector2 min = panels[0].centre;
            Vector2 max = min;
            foreach (var panel in panels)
            {
                min = Vector2.Min(min, panel.centre);
                max = Vector2.Max(max, panel.centre);
            }

            // Use the wall's proportions so the wave reaches the sides and top together.
            Vector2 centre = (min + max) * .5f;
            Vector2 size = max - min;
            var scale = new Vector2(1f / Mathf.Max(.001f, size.x), 1f / Mathf.Max(.001f, size.y));
            float nearest = float.PositiveInfinity;
            float farthest = 0f;
            foreach (var panel in panels)
            {
                float distance = Vector2.Scale(panel.centre - centre, scale).magnitude;
                panel.powerDelay = distance;
                nearest = Mathf.Min(nearest, distance);
                farthest = Mathf.Max(farthest, distance);
            }

            waveEnd = PanelBootDuration;
            foreach (var panel in panels)
            {
                panel.powerDelay = Mathf.InverseLerp(nearest, farthest, panel.powerDelay) * waveDuration;
                waveEnd = Mathf.Max(waveEnd, panel.powerDelay + PanelBootDuration);
            }
        }

        public bool SetDirectWorldView(bool active)
        {
            if (pilot == null || external == null) return false;
            directWorldView = active;
            // Projected panels already contain the world. The pilot camera can draw the
            // cabin directly, with no second camera or depth clear for the interior.
            bool drawCabinOnPilot = !active && useScreenProjection && cockpitLayer != null;
            cockpitLayer?.SetProjectedView(drawCabinOnPilot);
            int interiorMask = drawCabinOnPilot ? 1 << CockpitRenderLayer.InteriorLayer : 0;
            pilot.cullingMask = active ? oldMask : interiorMask;
            pilot.clearFlags = active ? oldClear : CameraClearFlags.SolidColor;
            pilot.backgroundColor = active ? oldBackground : new Color(.006f, .009f, .008f);
            external.enabled = !active && pilot.enabled;
            return true;
        }

        public void PowerOn()
        {
            if (powerStarted) return;
            powerStarted = true;
            powerStart = Time.unscaledTime;
        }

        public void ShowSeatedView()
        {
            if (pilot == null || external == null) return;
            if (useScreenProjection)
                SetDirectWorldView(false);
            else
            {
                directWorldView = false;
                pilot.cullingMask = oldMask;
                pilot.clearFlags = oldClear;
                pilot.backgroundColor = oldBackground;
                external.enabled = pilot.enabled;
            }
            powerStarted = true;
            powerStart = Time.unscaledTime - waveEnd;
            ResizeTarget();
            foreach (var panel in panels)
                SetPanelTexture(panel, target);
            powerWaveComplete = useScreenProjection;
        }

        internal void SetStudioFrame(bool visible, float powerAge)
        {
            if (!visible && !directWorldView)
                foreach (var panel in panels)
                    SetPanelTexture(panel, Texture2D.blackTexture);
            directWorldView = !visible;
            studioPowerAge = powerAge;
            if (external != null) external.enabled = visible && pilot.enabled;
        }

        private void ResizeTarget()
        {
            float aspect = Mathf.Max(.1f, pilot.aspect);
            int maxEdge = useScreenProjection ? 1728 : 1280;
            maxEdge = Mathf.Min(maxEdge, SystemInfo.maxTextureSize);
            float renderScale = useScreenProjection ? 1f : .8f;
            float widthLimit = maxEdge * Mathf.Min(1f, aspect);
            int width = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(
                Mathf.Max(512f, pilot.pixelWidth * renderScale), widthLimit)));
            int height = Mathf.Clamp(Mathf.RoundToInt(width / aspect), 1, maxEdge);
            if (target != null && target.width == width && target.height == height) return;

            // Keep four samples through 720p. Larger feeds use two to bound bandwidth.
            int samples = useScreenProjection && (long)width * height <= 921_600 ? 4 : 2;
            var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = samples
            };
            descriptor.msaaSamples = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor));
            if (target != null)
            {
                external.targetTexture = null;
                target.Release();
                Destroy(target);
            }
            powerWaveComplete = false;
            target = new RenderTexture(descriptor)
            {
                name = "Cockpit external panorama",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            target.Create();
            external.targetTexture = target;
            screenMaterial.mainTexture = target;
            if (screenMaterial.HasProperty("_BaseMap")) screenMaterial.SetTexture("_BaseMap", target);
        }

        private void UpdatePanelUVs()
        {
            Matrix4x4 viewProjection = pilot.projectionMatrix * pilot.worldToCameraMatrix;
            foreach (var panel in panels)
            {
                Matrix4x4 projection = viewProjection * panel.transform.localToWorldMatrix;
                if (panel.projection == projection) continue;
                panel.projection = projection;
                for (int i = 0; i < panel.vertices.Length; i++)
                {
                    Vector3 v = panel.vertices[i];
                    Vector4 clip = projection * new Vector4(v.x, v.y, v.z, 1f);
                    float scale = Mathf.Abs(clip.w) > .00001f ? .5f / clip.w : 0f;
                    panel.uv[i] = new Vector2(clip.x * scale + .5f, clip.y * scale + .5f);
                }
                panel.mesh.uv = panel.uv;
            }
        }

        private static void SetPanelTexture(Panel panel, Texture texture)
        {
            if (panel.currentTexture == texture) return;
            panel.currentTexture = texture;
            panel.properties.SetTexture("_MainTex", texture);
            panel.properties.SetTexture("_BaseMap", texture);
            panel.renderer.SetPropertyBlock(panel.properties);
        }

        private void UpdatePowerWave()
        {
            if (!studioPlayback && !powerStarted && (BattleFlow.AllowsCombat || BattleFlow.Instance?.CurrentPhase == BattleFlow.Phase.Intro))
                PowerOn();
            if (powerWaveComplete) return;
            float powerAge = studioPlayback ? studioPowerAge : powerStarted ? Time.unscaledTime - powerStart : -1f;
            foreach (var panel in panels)
            {
                float age = powerAge - panel.powerDelay;
                Texture texture = age < 0f ? Texture2D.blackTexture
                    : age < 0.08f ? powerGlow
                    : age < PanelBootDuration ? Texture2D.blackTexture : (Texture)target;
                SetPanelTexture(panel, texture);
            }
            powerWaveComplete = !studioPlayback && useScreenProjection && powerAge >= waveEnd;
        }

        private void LateUpdate()
        {
            if (!studioPlayback && cockpitLayer != null && XRSettings.isDeviceActive)
            {
                EnableStereoWorld();
                return;
            }
            if (pilot == null || external == null || directWorldView || shutdownComplete) return;
            float defeatAge = BattleFlow.Instance?.DefeatAge ?? float.NegativeInfinity;
            bool shuttingDown = !studioPlayback && defeatAge >= .57f;
            if (shuttingDown && defeatAge >= .57f + waveDuration * .68f)
            {
                foreach (var panel in panels)
                    SetPanelTexture(panel, Texture2D.blackTexture);
                external.enabled = false;
                shutdownComplete = true;
                return;
            }
            if (studioPlayback)
                external.transform.SetPositionAndRotation(pilot.transform.position, pilot.transform.rotation);
            external.fieldOfView = pilot.fieldOfView;
            external.nearClipPlane = pilot.nearClipPlane;
            external.farClipPlane = pilot.farClipPlane;
            external.aspect = pilot.aspect;
            external.enabled = pilot.enabled;
            ResizeTarget();
            if (!useScreenProjection) UpdatePanelUVs();
            if (shuttingDown)
            {
                foreach (var panel in panels)
                    SetPanelTexture(panel, defeatAge >= .57f + (waveDuration - panel.powerDelay) * .68f
                        ? Texture2D.blackTexture : (Texture)target);
            }
            else UpdatePowerWave();
        }

        private void OnDestroy()
        {
            if (external != null)
            {
                external.targetTexture = null;
                Destroy(external.gameObject);
                if (pilot != null && !studioPlayback)
                {
                    if (cockpitLayer != null) cockpitLayer.SetProjectedView(false);
                    // Preserve the cockpit layer bit if its owner has already restored it.
                    pilot.cullingMask = oldMask | pilot.cullingMask;
                    pilot.clearFlags = oldClear;
                    pilot.backgroundColor = oldBackground;
                }
            }
            if (target != null) { target.Release(); Destroy(target); }
            if (screenMaterial != null) Destroy(screenMaterial);
            if (centralSeamMaterial != null) Destroy(centralSeamMaterial);
            if (powerGlow != null) Destroy(powerGlow);
            foreach (var panel in panels) if (panel.mesh != null) Destroy(panel.mesh);
        }
    }
}
