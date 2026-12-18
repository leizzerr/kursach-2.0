using System.Collections.Generic;
using UnityEngine;
using EvaVr.Combat;

namespace EvaVr.Player
{
    /// <summary>Interior and live instruments mounted to the mech.</summary>
    public class CockpitInterior : MonoBehaviour
    {
        [Header("Pilot seating")]
        [SerializeField, Range(0.5f, 1.2f)] private float cockpitDepth = 0.70f;
        [SerializeField, Range(0.6f, 1.2f)] private float cockpitWidth = 0.90f;
        [SerializeField, Range(0.6f, 1.2f)] private float cockpitHeight = 0.90f;
        private readonly List<Material> _materials = new List<Material>();
        private Transform _root;
        private MechHealth _health;
        private AngelController _angel;
        private TextMesh _healthText, _fieldText, _targetText;
        private Renderer _fieldLamp;
        private Transform _angelGauge, _angelGaugeFill;
        private TextMesh _angelGaugeText;
        private const float AngelGaugeWidth = .71f;
        private Material _cyan, _amber;
        private float _nextRefresh;
        private bool _holographic;
        private bool _hasOverheadInstruments;
        private Material _hullHolo, _atHolo;
        private TextMesh _healthTitle, _healthSub, _fieldTitle, _fieldSub;
        private readonly List<Renderer> _healthSegments = new List<Renderer>();
        private MaterialPropertyBlock _gaugeProperties;
        private struct LabelFit
        {
            public Vector2 Area;
            public Vector3 RestScale;
        }
        private readonly Dictionary<TextMesh, LabelFit> _labelFits = new Dictionary<TextMesh, LabelFit>();
        private Transform _instrumentOrigin;
        private string _combatMessage = "";
        private float _combatMessageUntil;
        private bool _boardingView;
        private Light _impactReflection;
        private float _reflectionAt, _reflectionStrength;
        public bool IsReady => _healthText != null;

        public void ShowCombatMessage(string message, float duration)
        {
            _combatMessage = message;
            _combatMessageUntil = Time.time + duration;
        }

        private void Start()
        {
            if (_root != null) return;
            var camera = GetComponentInChildren<Camera>();
            _health = GetComponent<MechHealth>();
            _angel = FindFirstObjectByType<AngelController>();
            if (camera == null || _health == null) return;

            camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, 0.03f);
            bool xr = UnityEngine.XR.XRSettings.isDeviceActive;
            if (!xr) camera.fieldOfView = 70f;
            // Build around the seat's neutral pose even if the headset has already moved
            // this camera. The hull and pilot share the same mech, not the tracked head.
            var trackedView = camera.GetComponent<XrSeatedView>();
            Pose seat = trackedView != null
                ? trackedView.GetRestPose()
                : new Pose(camera.transform.position, camera.transform.rotation);
            BuildInterior(camera, transform.InverseTransformPoint(seat.position), false);
            if (xr) _root.rotation = seat.rotation;
        }

        internal Transform BuildBoardingInterior(Camera camera, Vector3 eyePosition, CockpitInterior gameplayCockpit)
        {
            if (gameplayCockpit != null)
            {
                cockpitWidth = gameplayCockpit.cockpitWidth;
                cockpitHeight = gameplayCockpit.cockpitHeight;
                cockpitDepth = gameplayCockpit.cockpitDepth;
                _health = gameplayCockpit._health;
                _angel = gameplayCockpit._angel;
                _instrumentOrigin = gameplayCockpit.transform;
            }
            _boardingView = gameplayCockpit == null;
            BuildInterior(camera, eyePosition, true);
            return _root;
        }

        internal void MountDisplayOnHatch(Renderer display, Transform visor)
        {
            display.transform.SetParent(visor, true);
            if (!display.TryGetComponent(out TextMesh label) || !_labelFits.TryGetValue(label, out var fit))
                return;
            fit.RestScale = label.transform.localScale;
            _labelFits[label] = fit;
        }

        private void BuildInterior(Camera camera, Vector3 eyePosition, bool studio)
        {
            _gaugeProperties = new MaterialPropertyBlock();
            _root = new GameObject("Cockpit_Interior").transform;
            _root.SetParent(transform, false);
            _root.localPosition = eyePosition;
            // Bring surfaces toward the pilot more than we shrink their width/height.
            // Uniform scaling about the eye would leave their apparent screen size unchanged.
            var scale = new Vector3(cockpitWidth, cockpitHeight, cockpitDepth);
            Vector3 hatchFit = CockpitLining.BoardingScale;
            hatchFit = new Vector3(hatchFit.x / .9f, hatchFit.y / .9f, hatchFit.z / .7f);
            if (studio)
                scale = Vector3.Scale(scale, hatchFit);
            else if (BattleFlow.UsesArenaIntro(gameObject.scene) && !UnityEngine.XR.XRSettings.isDeviceActive)
                // The desktop intro switches from the physical hatch to the cockpit overlay.
                // Keep the seated proportions at the overlay's existing depth.
                scale = Vector3.Scale(scale, hatchFit / hatchFit.z);
            _root.localScale = scale;

            var hull = MakeMaterial("Cockpit graphite", new Color(0.055f, 0.065f, 0.085f), false);
            var trim = MakeMaterial("Cockpit steel", new Color(0.16f, 0.19f, 0.23f), false);
            var screen = MakeMaterial("Instrument screen", new Color(0.008f, 0.025f, 0.04f), true);
            _cyan = MakeMaterial("Cyan indicator", new Color(0.22f, 0.48f, 0.43f), true);
            _amber = MakeMaterial("Amber indicator", new Color(0.8f, 0.35f, 0.08f), true);

            if (!InstallModeledCockpit(studio))
            {
            // Open forward viewport: no glass surface or colliders obscure the Angel.
            Box("Window_Left", new Vector3(-0.97f, 0.02f, 1.15f), new Vector3(0.12f, 1.65f, 0.14f), hull);
            Box("Window_Right", new Vector3(0.97f, 0.02f, 1.15f), new Vector3(0.12f, 1.65f, 0.14f), hull);
            Box("Window_Top", new Vector3(0f, 0.83f, 1.15f), new Vector3(2.06f, 0.12f, 0.14f), hull);
            Box("Window_Sill", new Vector3(0f, -0.70f, 1.15f), new Vector3(2.06f, 0.14f, 0.22f), hull);
            Box("Roof", new Vector3(0f, 0.92f, 0.1f), new Vector3(2.12f, 0.12f, 2.3f), hull);
            Box("Floor", new Vector3(0f, -1.12f, 0f), new Vector3(2.12f, 0.12f, 2.4f), hull);
            Box("Rear_Bulkhead", new Vector3(0f, -0.05f, -1.05f), new Vector3(2.12f, 2f, 0.12f), hull);
            Box("Seat_Back", new Vector3(0f, -0.28f, -0.55f), new Vector3(0.65f, 0.95f, 0.15f), trim);
            Box("Seat_Base", new Vector3(0f, -0.85f, -0.25f), new Vector3(0.65f, 0.14f, 0.7f), trim);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Side_Console", new Vector3(side * 0.88f, -0.67f, 0.05f), new Vector3(0.30f, 0.5f, 1.7f), hull);
                Box("Arm_Rest", new Vector3(side * 0.70f, -0.46f, -0.15f), new Vector3(0.15f, 0.08f, 0.65f), trim);
                Box("Control_Stick", new Vector3(side * 0.69f, -0.34f, 0.3f), new Vector3(0.055f, 0.25f, 0.055f), trim);
                Box("Window_Light", new Vector3(side * 0.88f, 0f, 1.06f), new Vector3(0.018f, 1.25f, 0.02f), _cyan);
                for (int i = 0; i < 4; i++)
                    Box("Console_Button", new Vector3(side * 0.86f, -0.405f, 0.1f + i * 0.12f),
                        new Vector3(0.07f, 0.018f, 0.055f), i == 0 ? _amber : _cyan);
            }
            Box("Dashboard", new Vector3(0f, -0.57f, 0.91f), new Vector3(1.65f, 0.22f, 0.43f), hull);
            _healthText = Instrument("Hull_Status", new Vector3(-0.40f, -0.38f, 0.79f), screen, trim);
            _fieldText = Instrument("AT_Status", new Vector3(0.40f, -0.38f, 0.79f), screen, trim);
            _targetText = Label("Target_Status", new Vector3(0f, 0.67f, 1.05f), 0.024f, Color.cyan, 1.55f, 0.085f);
            _fieldLamp = Box("AT_Lamp", new Vector3(0f, -0.48f, 0.67f), new Vector3(0.1f, 0.035f, 0.035f), _amber);
            Label("Hull_ID", new Vector3(0f, -0.63f, 0.67f), 0.026f, new Color(0.6f, 0.7f, 0.75f), 0.60f, 0.04f).text = "IRON SERAPH / 01";
            }
            else
            {
                if (_holographic)
                {
                    _healthTitle = Label("Hull_Holo_Title", new Vector3(-.40f, -.294f, .772f), .018f, Color.cyan, .50f, .025f);
                    _healthTitle.text = "ЦЕЛОСТНОСТЬ МЕХА";
                    _fieldTitle = Label("AT_Holo_Title", new Vector3(.40f, -.294f, .772f), .018f, Color.cyan, .50f, .025f);
                    _fieldTitle.text = "AT-ПОЛЕ";
                    _healthText = Label("Hull_Holo_Value", new Vector3(-.46f, -.385f, .770f), .045f, Color.cyan, .35f, .065f);
                    _fieldText = Label("AT_Holo_Value", new Vector3(.34f, -.385f, .770f), .030f, Color.cyan, .35f, .065f);
                    _healthSub = Label("Hull_Holo_Sub", new Vector3(-.40f, -.472f, .770f), .014f, Color.cyan, .48f, .02f);
                    _fieldSub = Label("AT_Holo_Sub", new Vector3(.40f, -.472f, .770f), .014f, Color.cyan, .48f, .02f);
                }
                else
                {
                _healthText = Label("Hull_Status_Text", new Vector3(-0.40f, -0.38f, 0.778f), 0.028f, Color.cyan, 0.54f, 0.15f);
                _fieldText = Label("AT_Status_Text", new Vector3(0.40f, -0.38f, 0.778f), 0.028f, Color.cyan, 0.54f, 0.15f);
                }
                _targetText = Label("Target_Status_Text", _hasOverheadInstruments ? new Vector3(0f, 0.56f, 0.84f) : new Vector3(0f, 0.67f, 1.035f),
                    0.024f, Color.cyan, 1.45f, 0.075f);
            }
            if (!studio && _angel != null) BuildAngelGauge();
            if (studio)
            {
                // The studio uses the same geometry and instrument code, in the main camera's depth buffer.
                foreach (var child in _root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = 30;
            }
            else
            {
                CockpitLining.InstallInGameplay(_root);
                _root.gameObject.AddComponent<CockpitRenderLayer>().Initialize(camera, UnityEngine.XR.XRSettings.isDeviceActive);
            }
            InstallSoftLighting();
            _root.gameObject.AddComponent<CockpitLivePanels>().Initialize(camera, studio);
            RefreshInstruments();
            if (!studio && _holographic && gameObject.scene.name == BattleFlow.VisualArena &&
                !UnityEngine.XR.XRSettings.isDeviceActive)
                _root.gameObject.AddComponent<CockpitStatusBootPreview>();
        }

        private bool InstallModeledCockpit(bool studio)
        {
            var model = Resources.Load<GameObject>("Models/Cockpit/IronSeraphCockpit");
            if (model == null) return false;
            var instance = Instantiate(model, _root, false);
            instance.name = "Cockpit_ImportedModel";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            // The source FBX's mesh vertices are stored in centimeters.
            instance.transform.localScale = Vector3.one * (studio ? CockpitLining.AssetToBoardingScale : 1f);
            // Rebuild materials for the active Unity renderer rather than relying on FBX shader conversion.
            var palette = new Dictionary<string, Material>
            {
                { "ArmorViolet", MakeFinish("Violet painted alloy", new Color(.247f, .202f, .342f), "Enamel", 1.5f, .03f, .54f) },
                { "Graphite", MakeFinish("Graphite shell", new Color(.103f, .115f, .124f), "Rubber", 1.35f, .02f, .43f) },
                { "Steel", MakeFinish("Steel fittings", new Color(.52f, .535f, .54f), "BrushedAlloy", 1.8f, .8f, .59f) },
                { "SeatIvory", MakeFinish("Seat shell", new Color(.53f, .555f, .548f), "Enamel", 1.2f, .03f, .47f) },
                { "Cushion", MakeFinish("Seat padding", new Color(.146f, .171f, .177f), "SeatWeave", 2f, 0f, .32f) },
                { "Cyan", _cyan }, { "Amber", _amber },
                { "Module_Graphite", MakeMaterial("Panel backing", new Color(0.022f, 0.035f, 0.033f), false) },
                { "Module_ThinFrame", MakeMaterial("Panel thin seams", new Color(0.035f, 0.052f, 0.048f), false) },
                { "Module_Indicator", MakeMaterial("Panel status lights", new Color(0.2f, 0.49f, 0.37f), true) },
                { "Panel", MakeFinish("Interior panels", new Color(.22f, .251f, .235f), "Enamel", 1.35f, .03f, .46f) },
                { "Diffuser", MakeMaterial("Soft lamp diffuser", new Color(0.58f, 0.72f, 0.59f), true) },
                { "Screen", MakeMaterial("Display glass", new Color(0.005f, 0.025f, 0.032f), true) },
                { "TF_Olive", MakeFinish("Olive armor", new Color(.172f, .206f, .186f), "Enamel", 1.4f, .03f, .43f) },
                { "TF_Dark", MakeFinish("Dark fittings", new Color(.093f, .107f, .113f), "Rubber", 1.55f, .02f, .42f) },
                { "TF_Edge", MakeFinish("Machined edges", new Color(.40f, .434f, .433f), "BrushedAlloy", 1.6f, .8f, .52f) },
                { "TF_Copper", MakeFinish("Copper harness", new Color(.36f, .209f, .153f), "Rubber", 1.6f, .02f, .45f) },
                { "TF_Orange", MakeFinish("Warning paint", new Color(.55f, .332f, .146f), "Enamel", 1.5f, .03f, .45f) },
                { "TF_Display", MakeMaterial("Overhead screens", new Color(.015f, .044f, .049f), true) },
                { "TF_Cyan", MakeMaterial("Overhead indicators", new Color(.08f, .48f, .53f), true) },
                { "Red", MakeFinish("Red controls", new Color(.47f, .126f, .116f), "Enamel", 1.5f, .03f, .52f) },
                { "Cabin_Grip", MakeFinish("Embossed grip", new Color(.139f, .154f, .158f), "HandGrip", 1f, .01f, .53f) },
                { "Cabin_Webbing", MakeFinish("Harness webbing", new Color(.31f, .276f, .222f), "SeatWeave", 2.4f, 0f, .31f) },
                { "Footwell", MakeFinish("Worn footwell rubber", new Color(.154f, .165f, .163f), "BootTread", 1f, .01f, .53f) },
                { "Console_TopDeck", MakeFinish("Worn console coating", new Color(.121f, .137f, .143f), "ConsoleCoating", 1f, .02f, .57f) },
                { "Cabin_ServicePlate", CockpitFinish.ApplyPlacard(MakeMaterial("Cockpit service plate", Color.white, false)) }
            };
            _hullHolo = MakeHologramMaterial("Hull glow", new Color(.10f, .83f, .72f));
            _atHolo = MakeHologramMaterial("AT glow", new Color(1f, .47f, .10f));
            palette["Hull_HologramGlow"] = _hullHolo;
            palette["AT_HologramGlow"] = _atHolo;
            palette["Hull_HologramDim"] = MakeHologramMaterial("Hull fine lines", new Color(.10f, .83f, .72f, .28f));
            palette["AT_HologramDim"] = MakeHologramMaterial("AT fine lines", new Color(1f, .47f, .10f, .28f));
            palette["Hull_HologramFilm"] = MakeHologramMaterial("Hull transparent film", new Color(.10f, .83f, .72f, .065f));
            palette["AT_HologramFilm"] = MakeHologramMaterial("AT transparent film", new Color(1f, .47f, .10f, .065f));
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                renderer.gameObject.layer = 2;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var slots = renderer.sharedMaterials;
                string contactFinish = renderer.name.StartsWith("Footwell", System.StringComparison.Ordinal) ? "Footwell"
                    : renderer.name.StartsWith("Console_TopDeck", System.StringComparison.Ordinal) ? "Console_TopDeck" : null;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i] != null ? slots[i].name.Replace(" (Instance)", "") : "Graphite";
                    int suffix = key.LastIndexOf('.');
                    if (suffix >= 0 && int.TryParse(key.Substring(suffix + 1), out _)) key = key.Substring(0, suffix);
                    slots[i] = palette.TryGetValue(contactFinish ?? key, out var material) ? material : palette["Graphite"];
                }
                renderer.sharedMaterials = slots;
                if (renderer.name.StartsWith("Hull_HoloProjector")) _holographic = true;
                if (renderer.name.StartsWith("Hull_HoloGauge")) _healthSegments.Add(renderer);
                if (renderer.name == "TF_HeaderSpine") _hasOverheadInstruments = true;
                if (renderer.name == "AT_Lamp") _fieldLamp = renderer;
            }
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (_fieldLamp == null)
                _fieldLamp = Box("AT_Lamp", new Vector3(0f, -0.48f, 0.67f), new Vector3(0.1f, 0.035f, 0.035f), _amber);
            return true;
        }

        private Material MakeHologramMaterial(string name, Color color)
        {
            var shader = Resources.Load<Shader>("Shaders/CockpitHologram");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = name };
            material.SetColor("_Color", color);
            _materials.Add(material);
            return material;
        }

        internal void FlashHullImpact(Vector3 incoming, bool heavy)
        {
            if (_root == null) return;
            if (_impactReflection == null)
            {
                var node = new GameObject("Отблеск удара внутри кабины") { layer = 30 };
                node.transform.SetParent(_root, false);
                _impactReflection = node.AddComponent<Light>();
                _impactReflection.type = LightType.Directional;
                _impactReflection.shadows = LightShadows.None;
                _impactReflection.renderMode = LightRenderMode.ForcePixel;
                _impactReflection.cullingMask = 1 << 30;
                _impactReflection.color = new Color(1f, .84f, .65f);
            }

            Vector3 direction = incoming.sqrMagnitude > .001f ? incoming.normalized : -transform.forward;
            _impactReflection.transform.rotation = Quaternion.LookRotation(direction + Vector3.down * .36f);
            _reflectionAt = Time.unscaledTime;
            _reflectionStrength = heavy ? 1.65f : 1.16f;
            _impactReflection.intensity = _reflectionStrength;
            _impactReflection.enabled = true;
        }

        private void InstallSoftLighting()
        {
            AddCabinLight("Left screen fill", new Vector3(-0.72f, 0.25f, 0.1f),
                new Color(0.71f, 0.86f, 0.77f), 0.72f, 2.1f);
            AddCabinLight("Right screen fill", new Vector3(0.72f, 0.25f, 0.1f),
                new Color(0.71f, 0.86f, 0.77f), 0.72f, 2.1f);
            AddCabinLight("Ceiling soft fill", new Vector3(0f, 0.65f, -0.15f),
                new Color(0.81f, 0.85f, 0.76f), 0.53f, 2.4f);
        }

        private void AddCabinLight(string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.layer = 30;
            go.transform.SetParent(_root, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.cullingMask = 1 << 30;
        }

        private Material MakeFinish(string name, Color color, string finish, float repeats,
            float metallic, float smoothness) =>
            CockpitFinish.Apply(MakeMaterial(name, color, false), finish, repeats, metallic, smoothness);

        private Material MakeMaterial(string name, Color color, bool emissive)
        {
            Shader shader = EvaVr.Visuals.RuntimeShader.SelectLit();
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", emissive ? 0f : 0.2f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.35f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * (emissive ? 0.65f : 0.08f));
            }
            _materials.Add(material);
            return material;
        }

        private Renderer Box(string name, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.layer = 2; // Ignore Raycast; cockpit dressing must not intercept weapon queries.
            part.transform.SetParent(_root, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private TextMesh Instrument(string name, Vector3 position, Material screen, Material trim)
        {
            Box(name + "_Frame", position + new Vector3(0f, 0f, 0.035f), new Vector3(0.66f, 0.26f, 0.07f), trim);
            Box(name + "_Screen", position, new Vector3(0.61f, 0.21f, 0.015f), screen);
            return Label(name + "_Text", position - new Vector3(0f, 0f, 0.012f), 0.028f, Color.cyan, 0.54f, 0.15f);
        }

        private TextMesh Label(string name, Vector3 position, float size, Color color, float maxWidth, float maxHeight)
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(_root, false);
            go.transform.localPosition = position;
            var label = go.AddComponent<TextMesh>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.fontSize = 64;
            label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
            label.lineSpacing = 1.25f;
            _labelFits.Add(label, new LabelFit { Area = new Vector2(maxWidth, maxHeight), RestScale = Vector3.one });
            return label;
        }

        private void Update()
        {
            if (_root == null || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.1f;
            RefreshInstruments();
        }

        private void LateUpdate()
        {
            if (_impactReflection != null && _impactReflection.enabled)
            {
                float life = (Time.unscaledTime - _reflectionAt) / .23f;
                _impactReflection.enabled = life < 1f;
                _impactReflection.intensity = _reflectionStrength * Mathf.Pow(1f - Mathf.Clamp01(life), 2f);
            }
            // Fit the generated text mesh to its physical panel, including Cyrillic glyphs.
            foreach (var entry in _labelFits)
            {
                if (entry.Key == null) continue;
                Vector3 size = entry.Key.GetComponent<Renderer>().localBounds.size;
                if (size.x <= 0f || size.y <= 0f) continue;
                float scale = Mathf.Min(1f, entry.Value.Area.x / size.x, entry.Value.Area.y / size.y);
                entry.Key.transform.localScale = entry.Value.RestScale * scale;
            }
        }

        private void BuildAngelGauge()
        {
            _angelGauge = new GameObject("ANGEL — шкала здоровья").transform;
            _angelGauge.SetParent(_root, false);
            var backing = MakeHologramMaterial("Angel gauge backing", new Color(.02f, .035f, .04f, .82f));
            var filling = MakeHologramMaterial("Angel gauge fill", new Color(1f, .29f, .18f));
            Box("Angel_GaugeTrack", new Vector3(0f, .345f, .82f),
                new Vector3(AngelGaugeWidth + .018f, .033f, .008f), backing).transform.SetParent(_angelGauge, false);
            _angelGaugeFill = Box("Angel_GaugeFill", new Vector3(0f, .345f, .813f),
                new Vector3(AngelGaugeWidth, .017f, .004f), filling).transform;
            _angelGaugeFill.SetParent(_angelGauge, false);
            _angelGaugeText = Label("Angel_GaugeText", new Vector3(0f, .385f, .807f), .021f,
                new Color(1f, .76f, .56f), .83f, .052f);
            _angelGaugeText.transform.SetParent(_angelGauge, false);
        }

        private void RefreshAngelGauge()
        {
            if (_angelGauge == null || _angel == null) return;
            var flow = BattleFlow.Instance;
            bool visible = flow != null && (flow.CurrentPhase == BattleFlow.Phase.Fighting ||
                flow.CurrentPhase == BattleFlow.Phase.Won || flow.CurrentPhase == BattleFlow.Phase.Lost);
            _angelGauge.gameObject.SetActive(visible);
            if (!visible) return;
            float ratio = Mathf.Clamp01(_angel.CurrentHealth / Mathf.Max(1f, _angel.MaxHealth));
            _angelGaugeFill.gameObject.SetActive(ratio > 0f);
            _angelGaugeFill.localScale = new Vector3(AngelGaugeWidth * ratio, .017f, .004f);
            _angelGaugeFill.localPosition = new Vector3(AngelGaugeWidth * (ratio - 1f) * .5f, .345f, .813f);
            string stage = _angel.CurrentState == AngelController.State.Arming ? " · ВЫРЫВАЕТ СТОЛБ"
                : _angel.HasPole ? " · ВООРУЖЁН" : "";
            _angelGaugeText.text = $"АНГЕЛ · {Mathf.CeilToInt(_angel.CurrentHealth)} / {_angel.MaxHealth:0}{stage}";
        }

        private void RefreshInstruments()
        {
            if (_healthText == null) return;
            RefreshAngelGauge();
            bool active = _health != null && _health.AtFieldActive;
            bool dead = _health != null && _health.IsDead;
            float maxHealth = _health != null ? _health.MaxHealth : 300f;
            float currentHealth = _health != null ? _health.CurrentHealth : maxHealth;
            Color hullColor = currentHealth <= 80f ? new Color(1f, .25f, .1f) : new Color(.1f, .83f, .72f);
            Color fieldColor = active ? new Color(.20f, 1f, .85f) : new Color(1f, .47f, .10f);
            _healthText.color = hullColor;
            _fieldText.color = fieldColor;
            if (_holographic)
            {
                _healthText.text = $"{currentHealth:0}";
                _healthSub.text = $"{currentHealth:0} / {maxHealth:0}";
                _fieldText.text = dead ? "ОТКЛЮЧЕНО" : active ? "БЛОК" : "ГОТОВО";
                _fieldSub.text = dead ? "МЕХ УНИЧТОЖЕН" : active ? "ЗАЩИТА АКТИВНА" : _boardingView ? "СИСТЕМА ГОТОВА" : "УДЕРЖИВАЙ ПКМ";
                _healthTitle.color = _healthSub.color = hullColor;
                _fieldTitle.color = _fieldSub.color = fieldColor;
                _hullHolo.SetColor("_Color", hullColor);
                _atHolo.SetColor("_Color", fieldColor);
                int filled = Mathf.CeilToInt(Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth)) * _healthSegments.Count);
                _healthSegments.Sort((a, b) => a.transform.localPosition.x.CompareTo(b.transform.localPosition.x));
                for (int i = 0; i < _healthSegments.Count; i++)
                {
                    Color color = hullColor;
                    color.a = i < filled ? 1f : .12f;
                    _gaugeProperties.SetColor("_Color", color);
                    _healthSegments[i].SetPropertyBlock(_gaugeProperties);
                }
            }
            else
            {
                _healthText.text = $"ЗДОРОВЬЕ\n{currentHealth:0.0}";
                _fieldText.text = active ? "AT-ПОЛЕ\nБЛОК АКТИВЕН" : "AT-ПОЛЕ\nГОТОВО · ПКМ";
            }
            _fieldLamp.sharedMaterial = active ? _cyan : _amber;
            if (_health == null) _targetText.text = "IRON SERAPH · ПИЛОТ ПОДКЛЮЧЁН";
            else if (_angel == null) _targetText.text = "ЦЕЛЬ НЕ ОБНАРУЖЕНА";
            else if (_angel.CurrentState == AngelController.State.Dead) _targetText.text = "ЦЕЛЬ УНИЧТОЖЕНА";
            else
            {
                bool warning = _angel.CurrentState == AngelController.State.Telegraph;
                _targetText.color = warning ? new Color(1f, 0.45f, 0.1f) : Color.cyan;
                Vector3 origin = _instrumentOrigin != null ? _instrumentOrigin.position : transform.position;
                _targetText.text = warning ? $"{(_angel.HasPole ? "УДАР СТОЛБОМ" : "АТАКА")} ЧЕРЕЗ {_angel.TimeUntilAttack:0.0} с · БЛОК ИЛИ УКЛОНЕНИЕ"
                    : Time.time < _combatMessageUntil ? _combatMessage
                    : _angel.CurrentState == AngelController.State.Cooldown ? "КОНТРАТАКУЙ · ЛКМ"
                    : $"ANGEL / 01 · {Vector3.Distance(origin, _angel.transform.position):0.0} м";
            }
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
            foreach (var material in _materials)
                if (material != null) Destroy(material);
        }
    }
}
