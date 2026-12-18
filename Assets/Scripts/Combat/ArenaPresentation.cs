using System.Collections.Generic;
using UnityEngine;

namespace EvaVr.Combat
{
    /// <summary>Imported city and Angel presentation for the demonstration arena.</summary>
    public partial class ArenaPresentation : MonoBehaviour
    {
        private readonly List<Material> _materials = new List<Material>();
        private readonly List<Mesh> _cityMeshes = new List<Mesh>();
        private Transform _city, _angelVisual;
        private AngelController _angel;
        private Transform _leftArm, _rightArm;
        private AngelRig _leftRig, _rightRig;
        private Transform _leftElbow, _rightElbow;
        private Vector3 _rightForearm;
        private Renderer _coreRenderer;
        private Renderer[] _armorRenderers;
        private LineRenderer _halo;
        private MaterialPropertyBlock _properties;
        private AngelController.State _lastState;
        private bool _hasState;
        private bool _impactWasVisible;
        private bool _cinematic;
        private bool _visualArena;
        private Shader _cityHazeShader;
        private const int CityVisualLayer = 2;
        private const int AngelVisualLayer = 27;
        private static readonly Vector3 BlueHourLightDirection = new Vector3(.83f, .22f, .46f).normalized;
        private static readonly Vector3 AngelFillDirection = new Vector3(-.42f, .23f, -.88f).normalized;

        internal Transform AngelVisual => _angelVisual;
        internal bool FeedingCutawayActive { get; set; }

        internal void ConfigureCinematic(AngelController angel)
        {
            _angel = angel;
            _cinematic = true;
        }

        private void Start()
        {
            if (_angel == null) _angel = FindFirstObjectByType<AngelController>();
            if (_angel == null) return;
            _visualArena = gameObject.scene.name == BattleFlow.VisualArena;
            _properties = new MaterialPropertyBlock();
            BuildCity();
            BuildAngel();
            if (!_cinematic)
            {
                BuildStreetPoles();
                if (_city != null) _city.gameObject.AddComponent<CityImpactReaction>().Initialize(_angel);
            }
        }

        private Material Material(string name, Color color, bool glow = false, float metal = 0f,
            bool city = false, float roofSnow = 0f, float groundSnow = 0f)
        {
            var shader = city && _cityHazeShader != null ? _cityHazeShader : EvaVr.Visuals.RuntimeShader.SelectLit();
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metal);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.25f);
            if (roofSnow > 0f && material.HasProperty("_WinterRoofSurface"))
                material.SetFloat("_WinterRoofSurface", roofSnow);
            if (groundSnow > 0f && material.HasProperty("_WinterRoadSurface"))
                material.SetFloat("_WinterRoadSurface", groundSnow);
            if (glow && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
            }
            _materials.Add(material);
            return material;
        }

        private Renderer Part(Transform parent, string name, PrimitiveType type, Vector3 position,
            Vector3 scale, Material material, float roll = 0f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = CityVisualLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        [System.Serializable]
        private class EnvironmentPalette { public EnvironmentColor[] materials; }
        [System.Serializable]
        private class EnvironmentColor
        {
            public string name;
            public float r, g, b, metallic, roughness;
            public float emissionR, emissionG, emissionB;
        }

        private Material _previousSkybox;
        private Material _arenaSkybox;

        private void InstallArenaSky()
        {
            var shader = Resources.Load<Shader>("Shaders/ArenaSunset");
            if (shader == null || !shader.isSupported) return;
            _previousSkybox = RenderSettings.skybox;
            _arenaSkybox = new Material(shader)
            {
                name = _visualArena ? "Iron Seraph blue hour" : "Iron Seraph sunset"
            };
            if (_visualArena)
            {
                _arenaSkybox.EnableKeyword("_BLUE_HOUR");
                _arenaSkybox.SetVector("_SunDirection", BlueHourLightDirection);
            }
            _materials.Add(_arenaSkybox);
            RenderSettings.skybox = _arenaSkybox;
        }

        private void BuildCity()
        {
            var prefab = Resources.Load<GameObject>("Models/Environment/IronSeraphEnvironment");
            if (prefab == null) { Debug.LogError("Не найдена модель новой арены"); return; }
            _city = Instantiate(prefab).transform;
            _city.name = "IronSeraph_Environment";
            _city.position = Vector3.zero;
            _city.rotation = Quaternion.identity;
            _city.localScale = Vector3.one;
            var palette = new Dictionary<string, Material>();
            var shadowlessMaterials = new HashSet<Material>();
            var landscapeShader = Resources.Load<Shader>("Shaders/DistantLandscape");
            if (_visualArena && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null)
                _cityHazeShader = Resources.Load<Shader>("Shaders/ArenaCityHaze");
            if (_visualArena)
                _winterRoofCap = Material("Свежий снег на кромках крыш", new Color(.78f, .84f, .91f), city: true);
            var asphalt = _visualArena ? BuildTexturedAsphalt() : null;
            var data = Resources.Load<TextAsset>("Models/Environment/EnvironmentPalette");
            if (data != null)
            {
                var colors = JsonUtility.FromJson<EnvironmentPalette>(data.text);
                foreach (var entry in colors.materials)
                {
                    if (landscapeShader != null && landscapeShader.isSupported &&
                        TryGetLandscapeColor(entry.name, out Color landscapeColor))
                    {
                        var landscape = new Material(landscapeShader) { name = "Environment_" + entry.name };
                        landscape.color = landscapeColor;
                        if (_visualArena)
                        {
                            landscape.SetFloat("_ArenaHaze", 1f);
                            landscape.SetFloat("_WinterTerrain", WinterTerrainSnow(entry.name));
                        }
                        _materials.Add(landscape);
                        palette.Add(entry.name, landscape);
                        shadowlessMaterials.Add(landscape);
                        continue;
                    }
                    if (asphalt != null && entry.name == "Asphalt")
                    {
                        palette.Add(entry.name, asphalt);
                        continue;
                    }
                    var material = Material("Environment_" + entry.name,
                        new Color(entry.r, entry.g, entry.b), false, entry.metallic, city: true,
                        roofSnow: _visualArena ? ImportedRoofSnow(entry.name) : 0f,
                        groundSnow: _visualArena ? ImportedGroundSnow(entry.name) : 0f);
                    float smoothness = 1f - entry.roughness;
                    if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
                    if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
                    var emission = new Color(entry.emissionR, entry.emissionG, entry.emissionB);
                    if (entry.name == "Backdrop_GlassWarm")
                        emission += new Color(.10f, .047f, .013f);
                    if (entry.name == "Backdrop_TowerBeacon")
                        emission += new Color(.23f, .024f, .012f);
                    if (_visualArena && entry.name == "Window_Variant_2")
                        emission += new Color(.14f, .075f, .026f);
                    if (_visualArena && entry.name == "Backdrop_TowerWarm")
                        emission += new Color(.12f, .068f, .024f);
                    if (emission.r + emission.g + emission.b > 0f && material.HasProperty("_EmissionColor"))
                    {
                        material.EnableKeyword("_EMISSION");
                        material.SetColor("_EmissionColor", emission);
                    }
                    palette[entry.name] = material;
                    // Windows, painted markings and distant scenery don't need individual shadow passes.
                    if (entry.name.StartsWith("Backdrop_", System.StringComparison.Ordinal) ||
                        entry.name.StartsWith("Window", System.StringComparison.Ordinal) ||
                        entry.name.StartsWith("Marking", System.StringComparison.Ordinal) ||
                        entry.name == "TactileYellow" || entry.name == "Closed_Blinds")
                        shadowlessMaterials.Add(material);
                }
            }
            var fallback = Material("Environment fallback", new Color(0.35f, 0.4f, 0.35f), city: true);
            foreach (var renderer in _city.GetComponentsInChildren<Renderer>())
            {
                renderer.gameObject.layer = CityVisualLayer;
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i] != null ? slots[i].name.Replace(" (Instance)", "") : "";
                    slots[i] = palette.TryGetValue(key, out var material) ? material : fallback;
                }
                renderer.sharedMaterials = slots;
                if (System.Array.TrueForAll(slots, shadowlessMaterials.Contains))
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            BuildForegroundInfill();
            palette.TryGetValue("Asphalt", out var streetAsphalt);
            BuildCityBackdrop(streetAsphalt ?? fallback);
            if (_visualArena)
            {
                BuildAlleyStorefronts();
                BuildArenaLandmarks();
                BuildMarketJunction();
                BuildArenaPerimeter();
                BuildAlleyEnd();
                BuildTokyoWinter();
            }
            // Original ground retains its physics surface but cannot cover the imported asphalt.
            var ground = GameObject.Find("Ground");
            if (ground != null && ground.TryGetComponent<Renderer>(out var oldGround)) oldGround.enabled = false;
            var player = FindFirstObjectByType<MechHealth>();
            if (player != null && player.GetComponent<EvaVr.Player.ArenaMovementBounds>() == null)
                player.gameObject.AddComponent<EvaVr.Player.ArenaMovementBounds>();
            InstallArenaSky();
            var light = GameObject.Find("Directional Light")?.GetComponent<Light>();
            if (light != null)
            {
                light.color = _visualArena ? new Color(.62f, .74f, 1f) : new Color(1f, .75f, .51f);
                light.intensity = _visualArena ? .74f : .98f;
                light.shadowStrength = _visualArena ? .64f : .84f;
                light.shadows = LightShadows.Soft;
                if (_visualArena)
                {
                    // Preserve the nearby contact shadows and the Angel's full shadow range.
                    float[] distances = light.layerShadowCullDistances;
                    distances[CityVisualLayer] = 30f;
                    light.layerShadowCullDistances = distances;
                }
                light.transform.rotation = Quaternion.LookRotation(_visualArena
                    ? -BlueHourLightDirection : new Vector3(.23f, -.38f, -1f));
            }
        }

        private Material BuildTexturedAsphalt()
        {
            // The arena currently uses Built-in. World UVs keep the grain at the same
            // scale across the plaza and the adjoining FBX road pieces.
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) return null;
            var shader = Resources.Load<Shader>("Shaders/ArenaAsphalt");
            const string maps = "Models/Environment/ArenaLook/";
            var color = Resources.Load<Texture2D>(maps + "Asphalt02Color");
            if (shader == null || !shader.isSupported || color == null) return null;
            var material = new Material(shader) { name = "Environment_Asphalt_Textured" };
            material.SetTexture("_AsphaltColor", color);
            _materials.Add(material);
            return material;
        }

        private static bool TryGetLandscapeColor(string name, out Color color)
        {
            switch (name)
            {
                case "Backdrop_Fir": color = new Color(.13f, .19f, .23f); return true;
                case "Backdrop_Pine": color = new Color(.15f, .22f, .25f); return true;
                case "Backdrop_Fern":
                case "Backdrop_Grass": color = new Color(.19f, .24f, .25f); return true;
                case "Backdrop_Trunk": color = new Color(.18f, .18f, .21f); return true;
                case "Backdrop_SlopeShade": color = new Color(.16f, .20f, .25f); return true;
                case "Backdrop_SlopeLight": color = new Color(.22f, .28f, .31f); return true;
                case "Backdrop_RidgeRock": color = new Color(.30f, .31f, .34f); return true;
                case "Backdrop_DistantSlope": color = new Color(.28f, .31f, .40f); return true;
                case "Backdrop_DistantRidge": color = new Color(.33f, .35f, .43f); return true;
                case "Backdrop_HorizonSlope": color = new Color(.40f, .38f, .46f); return true;
                case "Backdrop_HorizonRidge": color = new Color(.46f, .42f, .49f); return true;
                default: color = default; return false;
            }
        }

        private void BuildCityBackdrop(Material asphalt)
        {
            var ring = new GameObject("Continuous city backdrop").transform;
            ring.SetParent(_city, false);
            var facades = new[]
            {
                Material("Backdrop warm concrete", new Color(.39f, .38f, .34f), city: true, roofSnow: .82f),
                Material("Backdrop cool concrete", new Color(.30f, .35f, .36f), city: true, roofSnow: .82f),
                Material("Backdrop pale concrete", new Color(.46f, .47f, .42f), city: true, roofSnow: .82f, groundSnow: .58f)
            };
            var windows = Material("Backdrop windows", new Color(.075f, .13f, .15f), city: true);
            var roof = Material("Backdrop roof", new Color(.15f, .18f, .17f), city: true, roofSnow: .91f);

            const float perimeter = 65f;
            const int sections = 16;
            const float width = 2f * perimeter / sections;
            for (int side = 0; side < 4; side++)
            {
                var row = new GameObject("Backdrop row").transform;
                row.SetParent(ring, false);
                row.localRotation = Quaternion.Euler(0f, side * 90f, 0f);
                for (int i = 0; i < sections; i++)
                {
                    float x = -perimeter + (i + .5f) * width;
                    if (_visualArena && ((side == 1 && i == 9) || (side == 3 && i == 6)))
                        continue; // Aligned with the two side streets at world Z = -10.
                    float buildingWidth = width;
                    float height = 7.5f + ((i * 7 + side * 3) % 6) * .77f;
                    if (_visualArena && side == 0)
                    {
                        // Lower the middle block so the ridge reads between the two tower groups.
                        float skylineHeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 24f, Mathf.Abs(x)));
                        height = Mathf.Lerp(4f + (i % 3) * .70f, height, skylineHeight);
                        buildingWidth -= .5f;
                    }
                    const float depth = 4f;
                    float z = perimeter + depth * .5f;
                    Material facade = facades[(i + side) % facades.Length];
                    Part(row, "Building mass", PrimitiveType.Cube,
                        new Vector3(x, height * .5f - .22f, z),
                        new Vector3(buildingWidth, height, depth), facade);
                    var roofEdge = Part(row, "Roof edge", PrimitiveType.Cube,
                        new Vector3(x, height - .22f, z),
                        new Vector3(buildingWidth, .16f, depth), roof);
                    if (_visualArena) CapWithSnow(roofEdge, .21f + .045f * (i % 3));
                    for (int band = 0; band < 3; band++)
                    {
                        float y = height * (.34f + band * .21f);
                        Part(row, "Window ribbon", PrimitiveType.Cube,
                            new Vector3(x, y, perimeter - .025f),
                            new Vector3(buildingWidth * .77f, .64f, .06f), windows);
                    }
                }
                CombineCityParts(row, false);
            }
            if (_visualArena)
                BuildSkyline(ring, asphalt, facades, roof, windows);
        }

        private void BuildAlleyStorefronts()
        {
            var street = new GameObject("Торговый проезд — витрины").transform;
            street.SetParent(_city, false);
            var trim = Material("Тёмная окантовка витрин", new Color(.047f, .056f, .090f), city: true);
            var red = Material("Красная ткань навеса", new Color(.67f, .11f, .087f), city: true, roofSnow: .73f);
            var cream = Material("Светлая ткань навеса", new Color(.82f, .66f, .43f), city: true, roofSnow: .73f);
            var wood = Material("Дерево раменной", new Color(.32f, .17f, .11f), city: true);
            var amber = Material("Свет внутри раменной", new Color(.72f, .39f, .16f), glow: true, city: true);

            var ramen = new GameObject("Раменная «Юнаги»").transform;
            ramen.SetParent(street, false);
            Part(ramen, "Проём витрины", PrimitiveType.Cube, new Vector3(-2.92f, 2.85f, -34.42f),
                new Vector3(.20f, .78f, 1.80f), wood);
            Part(ramen, "Тёплое окно", PrimitiveType.Cube, new Vector3(-2.811f, 2.89f, -34.42f),
                new Vector3(.035f, .53f, 1.56f), amber);
            for (int i = 0; i < 4; i++)
                Part(ramen, "Деревянный импост", PrimitiveType.Cube, new Vector3(-2.787f, 2.90f, -35.17f + i * .50f),
                    new Vector3(.046f, .56f, .052f), wood);
            // The canopy slopes toward the street and the sign sits closer to the exit, clear of the hand plant.
            for (int stripe = 0; stripe < 7; stripe++)
            {
                float z = -35.27f + stripe * .28f;
                Material canvas = stripe == 1 || stripe == 5 ? cream : red;
                Part(ramen, "Полоса тканевого навеса", PrimitiveType.Cube, new Vector3(-2.74f, 3.35f, z),
                    new Vector3(.50f, .055f, .28f), canvas, -13f);
                Part(ramen, "Ламбрекен навеса", PrimitiveType.Cube, new Vector3(-2.492f, 3.24f, z),
                    new Vector3(.043f, .12f, .28f), canvas);
            }
            Quaternion canopyPitch = Quaternion.Euler(0f, 0f, -13f);
            AddRoofSnow(ramen, new Vector3(-2.74f, 3.35f, -34.43f) + canopyPitch * Vector3.up * .0275f,
                .46f, 1.89f, .13f, canopyPitch);
            Part(ramen, "Корпус вертикальной вывески", PrimitiveType.Cube, new Vector3(-2.80f, 4.12f, -32.20f),
                new Vector3(.15f, 1.59f, .62f), trim);
            AddAlleyPrint(ramen, "夕凪・ラーメン", "YunagiSign", new Vector3(-2.723f, 4.12f, -32.20f),
                Vector3.right, new Vector2(.58f, 1.55f), new Color(.66f, .43f, .24f));

            var spill = new GameObject("Тёплый свет раменной");
            spill.transform.SetParent(ramen, false);
            spill.transform.localPosition = new Vector3(-2.39f, 2.85f, -34.42f);
            var storefrontLight = spill.AddComponent<Light>();
            storefrontLight.type = LightType.Point;
            storefrontLight.color = new Color(1f, .69f, .39f);
            storefrontLight.intensity = 1.3f;
            storefrontLight.range = 5f;
            storefrontLight.shadows = LightShadows.None;
            storefrontLight.cullingMask = 1 << CityVisualLayer;

            var shop = new GameObject("Закрытая витрина с граффити").transform;
            shop.SetParent(street, false);
            const float shutterZ = -31.92f;
            Part(shop, "Кассета рольставни", PrimitiveType.Cube, new Vector3(2.94f, 4.09f, shutterZ),
                new Vector3(.24f, 1.72f, 2.12f), trim);
            AddAlleyPrint(shop, "Рольставня — «Опять он»", "AngelShutter",
                new Vector3(2.817f, 4.09f, shutterZ), Vector3.left, new Vector2(2.07f, 1.68f),
                new Color(.17f, .22f, .35f));
            Part(shop, "Верхняя крышка рольставни", PrimitiveType.Cube, new Vector3(2.83f, 4.96f, shutterZ),
                new Vector3(.18f, .16f, 2.20f), trim);
            Part(shop, "Нижняя планка рольставни", PrimitiveType.Cube, new Vector3(2.83f, 3.23f, shutterZ),
                new Vector3(.13f, .08f, 2.14f), trim);
        }

        private void AddAlleyPrint(Transform parent, string name, string resource, Vector3 position,
            Vector3 outward, Vector2 size, Color textureGlow)
        {
            var texture = Resources.Load<Texture2D>("Textures/Alley/" + resource);
            if (texture == null) return;
            var ink = Material(name, Color.white);
            ink.mainTexture = texture;
            if (ink.HasProperty("_Smoothness")) ink.SetFloat("_Smoothness", 0f);
            if (ink.HasProperty("_Glossiness")) ink.SetFloat("_Glossiness", 0f);
            if (ink.HasProperty("_EmissionMap") && ink.HasProperty("_EmissionColor"))
            {
                ink.EnableKeyword("_EMISSION");
                ink.SetTexture("_EmissionMap", texture);
                ink.SetColor("_EmissionColor", textureGlow);
            }
            var panel = Part(parent, name, PrimitiveType.Quad, position, new Vector3(size.x, size.y, 1f), ink);
            panel.transform.localRotation = Quaternion.LookRotation(-outward);
            panel.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildForegroundInfill()
        {
            var concrete = Material("Infill concrete", new Color(.37f, .41f, .39f), city: true, roofSnow: .74f);
            var glass = Material("Infill glazing", new Color(.055f, .13f, .16f), false, .25f, city: true);
            var metal = Material("Infill trim", new Color(.14f, .19f, .18f), city: true, roofSnow: .82f);
            AddForegroundBuilding(-17.6f, 34.4f, 4, concrete, glass, metal);
            AddForegroundBuilding(17.6f, 34.8f, 5, concrete, glass, metal);
            AddForegroundBuilding(-8.1f, 33.4f, 5, concrete, glass, metal, .66f);
            AddForegroundBuilding(8.1f, 33.7f, 4, concrete, glass, metal, .66f);

            // Stagger the second row so its facades show through the gaps in the first.
            AddForegroundBuilding(-2.5f, 39.4f, 6, concrete, glass, metal, 1.18f);
            AddForegroundBuilding(3.1f, 40.1f, 7, concrete, glass, metal, 1.18f);
            for (int side = -1; side <= 1; side += 2)
            {
                float yaw = side * 90f;
                AddForegroundBuilding(side * 37.2f, -5.7f, 6, concrete, glass, metal, 1.12f, yaw);
                AddForegroundBuilding(side * 37.5f, 5.1f, 7, concrete, glass, metal, 1.24f, yaw);
                AddForegroundBuilding(side * 37.4f, 16.3f, 5, concrete, glass, metal, 1.12f, yaw);
            }
        }

        private void AddForegroundBuilding(float x, float z, int floors,
            Material concrete, Material glass, Material metal, float widthScale = 1f, float yaw = 0f)
        {
            var building = new GameObject("Foreground infill").transform;
            building.SetParent(_city, false);
            building.localPosition = new Vector3(x, 0f, z);
            building.localScale = new Vector3(widthScale, 1f, 1f);
            building.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float height = floors * .92f + .26f;
            Part(building, "Concrete shell", PrimitiveType.Cube,
                new Vector3(0f, height / 2f, 0f), new Vector3(3.25f, height, 3.05f), concrete);
            var roofCap = Part(building, "Roof cap", PrimitiveType.Cube,
                new Vector3(0f, height, 0f), new Vector3(3.42f, .12f, 3.22f), metal);
            CapWithSnow(roofCap, .24f);
            Part(building, "Roof ventilation", PrimitiveType.Cube,
                new Vector3(.58f, height + .26f, .5f), new Vector3(.86f, .43f, .68f), metal);
            Part(building, "Recessed entrance", PrimitiveType.Cube,
                new Vector3(0f, .53f, -1.54f), new Vector3(.75f, 1.02f, .05f), glass);
            var canopy = Part(building, "Entry canopy", PrimitiveType.Cube,
                new Vector3(0f, 1.13f, -1.69f), new Vector3(1.34f, .09f, .39f), metal);
            CapWithSnow(canopy, .12f);
            for (int floor = 1; floor < floors; floor++)
            {
                float y = floor * .92f + .52f;
                for (int bay = -1; bay <= 1; bay++)
                    Part(building, "Facade window", PrimitiveType.Cube,
                        new Vector3(bay * .97f, y, -1.53f), new Vector3(.72f, .46f, .045f), glass);
                for (int side = -1; side <= 1; side += 2)
                    Part(building, "Side window band", PrimitiveType.Cube,
                        new Vector3(side * 1.63f, y, .05f), new Vector3(.045f, .42f, 2.24f), glass);
            }
            CombineCityParts(building, true);
        }

        private void CombineCityParts(Transform group, bool shadows)
        {
            var batches = new Dictionary<Material, List<CombineInstance>>();
            Matrix4x4 toGroup = group.worldToLocalMatrix;
            foreach (var filter in group.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                Material material = renderer.sharedMaterial;
                if (!batches.TryGetValue(material, out var batch))
                    batches.Add(material, batch = new List<CombineInstance>());
                batch.Add(new CombineInstance
                {
                    mesh = filter.sharedMesh,
                    transform = toGroup * filter.transform.localToWorldMatrix
                });
                filter.gameObject.SetActive(false);
                Destroy(filter.gameObject);
            }
            foreach (var batch in batches)
            {
                var mesh = new Mesh { name = batch.Key.name };
                mesh.CombineMeshes(batch.Value.ToArray());
                mesh.UploadMeshData(true);
                _cityMeshes.Add(mesh);
                var part = new GameObject(batch.Key.name) { layer = CityVisualLayer };
                part.transform.SetParent(group, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = batch.Key;
                if (!shadows)
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildStreetPoles()
        {
            var street = new GameObject("Фонари арены").transform;
            street.SetParent(transform, true);
            // Leave a clear driving lane along the grey curb and keep both rows out of the plaza center.
            Vector3[] sites =
            {
                new Vector3(-29.25f, .025f, -12f), new Vector3(29.25f, .025f, -12f),
                new Vector3(-29.25f, .025f, 12f), new Vector3(29.25f, .025f, 12f)
            };
            var steel = Material("Окрашенная сталь фонаря", new Color(.19f, .24f, .25f), false, .45f);
            var fittings = Material("Оцинкованный крепёж фонаря", new Color(.36f, .39f, .39f), false, .68f);
            var housing = Material("Литой корпус светильника", new Color(.088f, .11f, .115f), false, .24f);
            var concrete = Material("Основание фонаря", new Color(.35f, .365f, .34f));
            var lens = Material("Рассеиватель фонаря", _visualArena
                ? new Color(.86f, .59f, .30f)
                : new Color(.61f, .52f, .37f), true);
            var poles = new Transform[sites.Length];
            float length = AngelController.PoleGripHeight + AngelController.PoleReach;
            for (int i = 0; i < sites.Length; i++)
            {
                Vector3 position = sites[i];
                Quaternion direction = Quaternion.LookRotation(Vector3.left * Mathf.Sign(position.x));
                var foundation = new GameObject("Анкер фонаря").transform;
                foundation.SetParent(street, false);
                foundation.SetPositionAndRotation(position, direction);
                Part(foundation, "Бетонный фундамент", PrimitiveType.Cube, new Vector3(0f, .03f, 0f),
                    new Vector3(.68f, .06f, .68f), concrete);
                Part(foundation, "Монтажный фланец", PrimitiveType.Cube, new Vector3(0f, .082f, 0f),
                    new Vector3(.49f, .044f, .49f), fittings);
                for (int bolt = 0; bolt < 4; bolt++)
                {
                    float x = (bolt & 1) == 0 ? -.18f : .18f;
                    float z = (bolt & 2) == 0 ? -.18f : .18f;
                    Part(foundation, "Анкерная гайка", PrimitiveType.Cylinder, new Vector3(x, .124f, z),
                        new Vector3(.073f, .035f, .073f), fittings);
                }
                Part(foundation, "Анкерная муфта", PrimitiveType.Cylinder, new Vector3(0f, .155f, 0f),
                    new Vector3(.26f, .073f, .26f), housing);

                var pole = new GameObject("Фонарный столб").transform;
                pole.SetParent(street, false);
                pole.SetPositionAndRotation(position, direction);
                var collision = pole.gameObject.AddComponent<CapsuleCollider>();
                collision.center = Vector3.up * (length * .5f);
                collision.height = length - .18f;
                collision.radius = .17f;
                Part(pole, "Стальная стойка", PrimitiveType.Cylinder, Vector3.up * (length * .5f - .15f),
                    new Vector3(.245f, length * .5f - .27f, .245f), steel);
                Part(pole, "Усиление у основания", PrimitiveType.Cylinder, Vector3.up * .58f,
                    new Vector3(.34f, .45f, .34f), steel);
                Part(pole, "Фиксатор силовой втулки", PrimitiveType.Cylinder, Vector3.up * 1.0f,
                    new Vector3(.361f, .038f, .361f), fittings);
                Part(pole, "Лючок электрики", PrimitiveType.Cube, new Vector3(0f, .64f, .164f),
                    new Vector3(.16f, .31f, .032f), housing);
                Part(pole, "Замок лючка", PrimitiveType.Cube, new Vector3(0f, .71f, .184f),
                    new Vector3(.042f, .042f, .013f), fittings);
                Part(pole, "Кольцо секции", PrimitiveType.Cylinder, Vector3.up * (length - .63f),
                    new Vector3(.27f, .035f, .27f), fittings);
                Part(pole, "Кронштейн", PrimitiveType.Cube, new Vector3(0f, length - .26f, .19f),
                    new Vector3(.18f, .16f, .60f), steel);
                var brace = Part(pole, "Косынка кронштейна", PrimitiveType.Cube, new Vector3(0f, length - .42f, .17f),
                    new Vector3(.115f, .105f, .45f), steel);
                brace.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
                Part(pole, "Корпус светильника", PrimitiveType.Cube, new Vector3(0f, length - .11f, .27f),
                    new Vector3(.40f, .22f, .62f), housing);
                Part(pole, "Верхняя крышка светильника", PrimitiveType.Cube, new Vector3(0f, length - .03f, .24f),
                    new Vector3(.34f, .06f, .58f), steel);
                Part(pole, "Утопленный рассеиватель", PrimitiveType.Cube, new Vector3(0f, length - .224f, .31f),
                    new Vector3(.285f, .015f, .47f), lens);
                poles[i] = pole;
            }
            _angel.RegisterPoles(poles);
        }

        private void BuildAngel()
        {
            var prefab = Resources.Load<GameObject>("Models/Angel/IronSeraphAngel");
            if (prefab == null) { Debug.LogError("Не найдена модель Ангела"); return; }
            var oldBody = _angel.transform.Find("Body");
            if (oldBody != null)
            {
                var oldRenderer = oldBody.GetComponent<Renderer>();
                if (oldRenderer != null) oldRenderer.enabled = false;
                oldBody.localPosition = new Vector3(0f, -0.15f, 0f);
                oldBody.localScale = new Vector3(1.15f, 2.6f, 0.6f);
            }
            _angelVisual = Instantiate(prefab, _angel.transform, false).transform;
            _angelVisual.name = "Angel_ImportedVisual";
            // Scene root is scaled by three; authored model is eight metres tall, feet at zero.
            _angelVisual.localPosition = new Vector3(0f, -1.5f, 0f);
            _angelVisual.localRotation = Quaternion.identity;
            _angelVisual.localScale = Vector3.one / 3f;
            var skin = Material("Angel Skin", _visualArena
                ? new Color(.092f, .129f, .157f) : new Color(.014f, .035f, .030f));
            var muscle = Material("Angel Muscle", _visualArena
                ? new Color(.112f, .152f, .172f) : new Color(.022f, .048f, .036f));
            var tendon = Material("Angel Tendon", _visualArena
                ? new Color(.16f, .21f, .25f) : new Color(.035f, .065f, .048f));
            var deepSkin = Material("Angel DeepSkin", _visualArena
                ? new Color(.039f, .065f, .091f) : new Color(.009f, .021f, .016f));
            var boneEdge = Material("Angel BoneEdge", new Color(0.48f, 0.47f, 0.35f));
            var boneShadow = Material("Angel BoneShadow", new Color(0.36f, 0.37f, 0.28f));
            var bone = Material("Angel Bone", new Color(0.68f, 0.64f, 0.48f));
            var socket = Material("Angel Socket", new Color(0.009f, 0.006f, 0.006f));
            var red = Material("Angel Core", new Color(0.36f, 0.003f, 0.009f), true, 0.35f);
            var angelPalette = new Dictionary<string, Material>
            {
                { "Skin", skin }, { "Muscle", muscle }, { "Tendon", tendon },
                { "DeepSkin", deepSkin }, { "Bone", bone }, { "BoneEdge", boneEdge },
                { "BoneShadow", boneShadow }, { "Socket", socket }, { "Core", red }
            };
            foreach (var entry in angelPalette)
            {
                if (entry.Key == "Core") continue;
                if (_visualArena && entry.Value.HasProperty("_EmissionColor"))
                    entry.Value.EnableKeyword("_EMISSION");
                if (entry.Value.HasProperty("_Smoothness")) entry.Value.SetFloat("_Smoothness", 0.3f);
                if (entry.Value.HasProperty("_Glossiness")) entry.Value.SetFloat("_Glossiness", 0.3f);
            }
            var renderers = _angelVisual.GetComponentsInChildren<Renderer>();
            var armor = new List<Renderer>();
            foreach (var renderer in renderers)
            {
                renderer.gameObject.layer = _visualArena ? AngelVisualLayer : 2;
                string key = renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "Skin";
                key = key.Replace(" (Instance)", "");
                int suffix = key.LastIndexOf('.');
                if (suffix >= 0 && int.TryParse(key.Substring(suffix + 1), out _)) key = key.Substring(0, suffix);
                renderer.sharedMaterial = angelPalette.TryGetValue(key, out var mapped) ? mapped : skin;
                if (renderer.name.StartsWith("Exposed_Core")) _coreRenderer = renderer;
                else armor.Add(renderer);
            }
            _armorRenderers = armor.ToArray();
            if (_visualArena) InstallAngelFill();
            var core = _angel.GetComponentInChildren<AngelCore>();
            if (core != null)
            {
                var oldRenderer = core.GetComponent<Renderer>();
                if (oldRenderer != null) oldRenderer.enabled = false;
                core.transform.localPosition = new Vector3(0f, 0.5f, -0.62f / 3f);
                core.transform.localScale = new Vector3(1.1f, 1.1f, 0.65f) / 3f;
            }
            _leftRig = new AngelRig(_angelVisual, renderers, -1);
            _rightRig = new AngelRig(_angelVisual, renderers, 1);
            _leftArm = _leftRig.Arm;
            _rightArm = _rightRig.Arm;
            _leftElbow = _leftRig.Elbow;
            _rightElbow = _rightRig.Elbow;
            Vector3 palm = _angelVisual.TransformPoint(AngelRig.Palm(1));
            foreach (var renderer in _rightElbow.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.name != "Hand" && renderer.name != "Hand.001") continue;
                palm = renderer.bounds.center;
                break;
            }
            _rightForearm = _rightElbow.InverseTransformPoint(palm);
        }

        private void InstallAngelFill()
        {
            var source = new GameObject("Ангел — прохладный заполняющий свет");
            source.transform.SetParent(transform, false);
            source.transform.rotation = Quaternion.LookRotation(-AngelFillDirection);
            var fill = source.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(.75f, .84f, 1f);
            fill.intensity = .69f;
            fill.shadows = LightShadows.None;
            fill.cullingMask = 1 << AngelVisualLayer;
        }

        private void AimRightPalm(Vector3 point, float weight)
        {
            Vector3 upper = _rightElbow.localPosition;
            Vector3 goal = _angelVisual.InverseTransformPoint(point) - _rightArm.localPosition;
            float a = upper.magnitude;
            float b = _rightForearm.magnitude;
            float length = Mathf.Clamp(goal.magnitude, Mathf.Abs(a - b) + .02f, a + b - .015f);
            Vector3 direction = goal.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(new Vector3(1f, .10f, .18f), direction).normalized;
            float along = (a * a - b * b + length * length) / (2f * length);
            Vector3 elbow = direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Quaternion shoulder = Quaternion.FromToRotation(upper, elbow);
            Vector3 forearm = Quaternion.Inverse(shoulder) * (direction * length - elbow);
            Quaternion wrist = Quaternion.FromToRotation(_rightForearm, forearm);
            _rightArm.localRotation = Quaternion.Slerp(_rightArm.localRotation, shoulder, weight);
            _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, wrist, weight);
        }

        private static float Ease(float value, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        private void LateUpdate()
        {
            FollowSnow();
            if (_angel == null || _angelVisual == null) return;
            if (_cinematic || FeedingCutawayActive)
            {
                _leftRig.SyncCovers();
                _rightRig.SyncCovers();
                return;
            }
            var state = _angel.CurrentState;
            bool walking = BattleFlow.AllowsCombat && _angel.IsWalking;
            float phase = _angel.WalkDistance / 1.8f * Mathf.PI * 2f;
            float stride = walking ? Mathf.Sin(phase) : 0f;
            float bodyPitch = 0f, bodyShift = 0f, groundCrouch = 0f;
            Vector3 leftPose = new Vector3(-stride * 7f, 0f, 0f);
            Vector3 rightPose = new Vector3(stride * 7f, 0f, 0f);
            float leftBend = 0f, rightBend = 0f;
            float palmReach = 0f;
            float armWind = 0f;
            bool armed = _angel.HasPole;
            float pull = state == AngelController.State.Arming ? _angel.ArmingProgress : 0f;
            if (armed)
            {
                rightPose = new Vector3(-35f, -19f, 18f);
                rightBend = 37f;
            }
            if (pull > 0f)
            {
                float brace = Ease(pull, .02f, .28f) * (1f - Ease(pull, .63f, 1f));
                bodyPitch = -9f * brace;
                bodyShift = -.1f * brace;
                leftPose = new Vector3(-18f, 5f, -35f) * brace;
                rightPose = new Vector3(-35f, -19f, 18f) * Ease(pull, .58f, 1f);
                rightBend = 37f * Ease(pull, .58f, 1f);
            }
            if (state == AngelController.State.Telegraph || state == AngelController.State.Attack)
            {
                bool winding = state == AngelController.State.Telegraph;
                float wind = winding ? Ease(_angel.TelegraphProgress, .02f, .87f) : 1f;
                float p = _angel.AttackProgress;
                float extend = winding ? 0f : Ease(p, 0f, _angel.ContactProgress);
                float pullBack = winding ? 0f : Ease(p, .58f, 1f);
                palmReach = extend * (1f - pullBack);
                armWind = wind * (1f - pullBack);
                float guard = armWind;
                rightPose = armed
                    ? Vector3.Lerp(rightPose, new Vector3(-150f, -16f, 25f), guard)
                    : new Vector3(-98f, -25f, 24f) * guard;
                rightBend = armed ? Mathf.Lerp(37f, 70f, guard) : 69f * guard;
                leftPose = Vector3.Lerp(new Vector3(33f, 9f, -22f) * guard, new Vector3(-17f, -15f, -10f), palmReach);
                leftBend = Mathf.Lerp(29f * guard, 12f, palmReach);
                bodyPitch = Mathf.Lerp(6f * guard, -12f, palmReach);
                bodyShift = Mathf.Lerp(.038f * guard, -.20f, palmReach);
                if (!winding && _visualArena && _angel.AttackContactPoint.y < .25f)
                {
                    groundCrouch = palmReach;
                    bodyPitch = Mathf.Lerp(bodyPitch, -61f, groundCrouch);
                }
            }
            float clashAge = _angel.ClashAge;
            float recoil = Ease(clashAge, .17f, .38f) * (1f - Ease(clashAge, .39f, .88f));
            if (_angel.Parried)
            {
                bodyPitch += 27f * recoil;
                bodyShift += .32f * recoil;
                palmReach *= 1f - .55f * recoil;
                leftPose.x += 39f * recoil;
            }
            float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
            // Telegraph poses follow the damage clock directly so contact aligns with the hit frame.
            bool timedAttack = state == AngelController.State.Telegraph || state == AngelController.State.Attack || pull > 0f;
            float poseBlend = timedAttack ? 1f : blend;
            _leftArm.localRotation = Quaternion.Slerp(_leftArm.localRotation, Quaternion.Euler(leftPose), poseBlend);
            _rightArm.localRotation = Quaternion.Slerp(_rightArm.localRotation, Quaternion.Euler(rightPose), poseBlend);
            _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(leftBend, 0f, 0f), poseBlend);
            _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(rightBend, 0f, 0f), poseBlend);
            _leftRig.SetWalk(stride, blend);
            _rightRig.SetWalk(-stride, blend);
            float impactAge = Time.time - _angel.LastImpactTime;
            bool impactVisible = impactAge >= 0f && impactAge < 0.3f;
            float reaction = impactVisible ? Mathf.Sin(impactAge / 0.3f * Mathf.PI) * Mathf.Exp(-impactAge * 6f) : 0f;
            Vector3 localHit = _angel.transform.InverseTransformDirection(_angel.LastImpactDirection);
            _angelVisual.localPosition = new Vector3(0f, -1.5f, bodyShift)
                + localHit * reaction * (_angel.LastImpactWasCore ? 0.12f : 0.075f);
            _angelVisual.localRotation = Quaternion.Euler(bodyPitch + localHit.z * reaction * 2f, 0f, -localHit.x * reaction * 2f);
            if (groundCrouch > 0f)
            {
                _leftRig.PlantForGroundStrike(groundCrouch, bodyPitch);
                _rightRig.PlantForGroundStrike(groundCrouch, bodyPitch);
                // Lean around the hips and keep both feet on the pavement through the downstroke.
                Vector3 hipOffset = _angelVisual.TransformVector(Vector3.up * AngelRig.HipHeight);
                float sole = Mathf.Min(_leftRig.LowestSole, _rightRig.LowestSole);
                float ground = _angel.transform.TransformPoint(0f, -1.5f, 0f).y;
                _angelVisual.position -= Vector3.ProjectOnPlane(hipOffset, Vector3.up) * groundCrouch;
                _angelVisual.position += Vector3.up * (ground + .035f - sole) * groundCrouch;
            }
            else if (walking)
            {
                float ground = _angel.transform.TransformPoint(0f, -1.5f, 0f).y;
                float sole = Mathf.Min(_leftRig.LowestSole, _rightRig.LowestSole);
                _angelVisual.position += Vector3.up * Mathf.Clamp(ground + .05f - sole, 0f, .22f);
            }
            if (armed || pull > 0f) PosePole(armed, pull, palmReach, armWind);
            else if (palmReach > 0f) AimRightPalm(_angel.AttackContactPoint, palmReach);
            _leftRig.SyncCovers();
            _rightRig.SyncCovers();
            if (_hasState && state == _lastState && !impactVisible && !_impactWasVisible) return;
            _impactWasVisible = impactVisible;
            _hasState = true;
            _lastState = state;
            Color tint = state == AngelController.State.Telegraph ? new Color(1f, 0.5f, 0.08f)
                : state == AngelController.State.Attack ? new Color(1f, 0.15f, 0.08f)
                : state == AngelController.State.Dead ? new Color(0.13f, 0.14f, 0.16f) : Color.white;
            foreach (var renderer in _armorRenderers)
            {
                // Multiply the material's original color rather than turning dark armor white.
                var material = renderer.sharedMaterial;
                Color original = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                bool warnedArm = _visualArena && state == AngelController.State.Telegraph &&
                    renderer.transform.IsChildOf(_rightArm);
                Color warning = warnedArm ? AngelAttackMarker.WarningHue(_angel.HasPole) : Color.black;
                Color bodyColor = _visualArena && state != AngelController.State.Dead
                    ? Color.Lerp(original, warning, warnedArm ? .29f : 0f)
                    : original * tint;
                if (impactVisible && impactAge < 0.09f)
                    bodyColor = Color.Lerp(bodyColor, new Color(0.75f, 0.55f, 0.3f), (1f - impactAge / 0.09f) * 0.5f);
                Tint(renderer, bodyColor, warning * .24f);
            }
            if (_coreRenderer != null)
            {
                bool dead = state == AngelController.State.Dead;
                Color coreLight = _visualArena ? new Color(1.48f, .07f, .12f) : new Color(2f, .05f, .03f);
                float impactBoost = _visualArena ? 1.15f : 2f;
                Tint(_coreRenderer, dead ? new Color(0.15f, 0.02f, 0.02f) : new Color(1f, 0.025f, 0.015f),
                    dead ? Color.black : coreLight
                        * (_angel.LastImpactWasCore && impactVisible ? 1f + reaction * impactBoost : 1f));
            }
            if (_halo != null) _halo.enabled = state != AngelController.State.Dead;
        }

        private void PosePole(bool armed, float pull, float reach, float wind)
        {
            var pole = _angel.SelectedPole;
            if (pole == null) return;
            Vector3 groundGrip = _angel.PoleOrigin + Vector3.up * AngelController.PoleGripHeight;
            Vector3 axis = _angel.transform.TransformDirection(new Vector3(.21f, .94f, .25f)).normalized;
            if (!armed)
            {
                float lift = Ease(pull, AngelController.PullRelease, 1f);
                float take = Ease(pull, .03f, .27f) * (1f - lift);
                Vector3 liftedGrip = groundGrip + Vector3.up * (.85f * lift);
                AimRightPalm(liftedGrip, take);
                if (pull < AngelController.PullRelease) return;
                axis = Vector3.Slerp(Vector3.up, axis, lift);
            }
            else if (wind > 0f || reach > 0f)
            {
                Vector3 windAxis = _angel.transform.TransformDirection(new Vector3(.23f, .80f, .56f)).normalized;
                axis = Vector3.Slerp(axis, windAxis, wind);
                if (reach > 0f)
                {
                    Vector3 target = _angel.AttackContactPoint;
                    Vector3 strikeAxis = PoleStrikeAxis(target);
                    AimRightPalm(target - strikeAxis * AngelController.PoleReach, reach);
                    axis = Vector3.Slerp(axis, strikeAxis, reach);
                }
            }
            Vector3 palm = _rightElbow.TransformPoint(_rightForearm);
            pole.SetPositionAndRotation(palm - axis * AngelController.PoleGripHeight,
                Quaternion.FromToRotation(Vector3.up, axis) * _angel.PoleRestRotation);
        }

        private Vector3 PoleStrikeAxis(Vector3 target)
        {
            Vector3 line = target - _rightArm.position;
            float distance = line.magnitude;
            Vector3 axis = distance > .001f ? line / distance : -_angel.transform.forward;
            float poleLength = AngelController.PoleReach;
            float minArmLength = Mathf.Abs(_rightElbow.localPosition.magnitude - _rightForearm.magnitude)
                * _angelVisual.lossyScale.x + .05f;
            if (Mathf.Abs(distance - poleLength) >= minArmLength) return axis;
            // At this range a straight strike would require the hand to pass inside its own shoulder.
            float cosine = (distance * distance + poleLength * poleLength - minArmLength * minArmLength)
                / (2f * distance * poleLength);
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, axis).normalized;
            if (down.sqrMagnitude < .001f) down = _angel.transform.right;
            return (axis * Mathf.Clamp(cosine, -1f, 1f) + down * Mathf.Sqrt(Mathf.Max(0f, 1f - cosine * cosine))).normalized;
        }

        private void Tint(Renderer renderer, Color color, Color emission)
        {
            renderer.GetPropertyBlock(_properties);
            _properties.SetColor("_BaseColor", color);
            _properties.SetColor("_Color", color);
            _properties.SetColor("_EmissionColor", emission);
            renderer.SetPropertyBlock(_properties);
        }

        private void OnDestroy()
        {
            if (_arenaSkybox != null && RenderSettings.skybox == _arenaSkybox)
                RenderSettings.skybox = _previousSkybox;
            if (_city != null) Destroy(_city.gameObject);
            if (_angelVisual != null) Destroy(_angelVisual.gameObject);
            foreach (var mesh in _cityMeshes) Destroy(mesh);
            foreach (var material in _materials) if (material != null) Destroy(material);
        }
    }
}
