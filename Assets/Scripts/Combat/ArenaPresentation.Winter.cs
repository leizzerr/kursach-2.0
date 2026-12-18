using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EvaVr.Combat
{
    public partial class ArenaPresentation
    {
        private ParticleSystem _arenaSnow;
        private Transform _snowAnchor;

        private Material _winterRoofCap;
        private Mesh _winterRoofProfile;

        [System.Serializable]
        private class RoofSnowFootprints
        {
            public RoofSnowPatch[] patches;
        }

        [System.Serializable]
        private struct RoofSnowPatch
        {
            public float x, y, z, width, depth, thickness;
        }

        private static float ImportedGroundSnow(string name) => name switch
        {
            "Asphalt" or "Concrete.002" or "AsphaltPatch" or "Repair" or "Backdrop_Street" or "Grime" => .54f,
            "Paving" or "Backdrop_Sidewalk" or "PlazaConcrete" or "SlabAlternate" or "Grout" or "Joint" => .82f,
            "DistrictConcrete" or "DistrictConcrete.001" or "ParkingConcrete" or "StationConcrete.001" => .66f,
            _ => 0f
        };

        private static float ImportedRoofSnow(string name) => name switch
        {
            "Concrete" or "Concrete.001" or "Concrete.002" or "ConcreteDark" or "ConnectorConcrete" or
            "Facade" or "DistrictConcrete" or "DistrictConcrete.001" or "DistrictIvory" or "DistrictSteel" or
            "MallCream" or "MallGray" or "MallDark" or "MallIvory" or "MallRed" or "MallTeal" or
            "ParkingConcrete" or "ParkingSteel" or "ParkingTeal" or "StationConcrete.001" or
            "StationSteel" or "StationSteel.001" or "StationTeal" or "StationTeal.001" or
            "Backdrop_Brick" or "Backdrop_GrayConcrete" or "Backdrop_PaleConcrete" or
            "Backdrop_MintConcrete" or "Backdrop_WarmConcrete" or "Backdrop_Slate" or "Backdrop_Steel" or
            "Backdrop_TowerGray" or "Backdrop_TowerSilver" or "MilitaryGray" or "Structural" or
            "Metal" or "Metal.001" or "Steel.001" or "Frame" or "Joint" or "TechnicalDark" => .87f,
            "StationGlass" or "StationGlass.001" => .45f,
            _ => 0f
        };

        private static float WinterTerrainSnow(string name) => name switch
        {
            "Backdrop_SlopeShade" or "Backdrop_SlopeLight" or "Backdrop_RidgeRock" or
            "Backdrop_DistantSlope" or "Backdrop_DistantRidge" or
            "Backdrop_HorizonSlope" or "Backdrop_HorizonRidge" => .82f,
            "Backdrop_Pine" or "Backdrop_Fir" => .37f,
            _ => 0f
        };

        private void CapWithSnow(Renderer surface, float thickness)
        {
            Transform top = surface.transform;
            Vector3 size = top.localScale;
            Vector3 center = top.localPosition + top.localRotation * new Vector3(0f, size.y * .5f, 0f);
            AddRoofSnow(top.parent, center, size.x * .96f, size.z * .96f, thickness, top.localRotation);
        }

        private void AddRoofSnow(Transform parent, Vector3 surface, float width, float depth, float thickness,
            Quaternion rotation)
        {
            if (_winterRoofCap == null) return;
            if (_winterRoofProfile == null) _winterRoofProfile = BuildRoofSnowProfile();
            Vector3 basePosition = surface - rotation * Vector3.up * .008f;
            AddWinterMesh(parent, "Объёмный снег на крыше или навесе", _winterRoofProfile, basePosition,
                new Vector3(width, thickness, depth), _winterRoofCap).localRotation = rotation;
        }

        private void BuildImportedRoofSnow(Transform winter)
        {
            // Footprints are measured on the imported roofs. Group them into city blocks for culling.
            var asset = Resources.Load<TextAsset>("Models/Environment/WinterRoofFootprints");
            if (asset == null) return;
            var patches = JsonUtility.FromJson<RoofSnowFootprints>(asset.text).patches;
            var roofs = new GameObject("Снежные шапки городских крыш").transform;
            roofs.SetParent(winter, false);
            var blocks = new Dictionary<Vector2Int, Transform>();
            foreach (var patch in patches)
            {
                var cell = new Vector2Int(Mathf.FloorToInt((patch.x + 23f) / 46f),
                    Mathf.FloorToInt((patch.z + 23f) / 46f));
                if (!blocks.TryGetValue(cell, out var block))
                {
                    block = new GameObject("Снег на крышах квартала").transform;
                    block.SetParent(roofs, false);
                    blocks.Add(cell, block);
                }
                var rotation = Quaternion.Euler(0f, patch.x + patch.z > 0f ? 180f : 0f, 0f);
                AddRoofSnow(block, new Vector3(patch.x, patch.y, patch.z), patch.width, patch.depth,
                    patch.thickness, rotation);
            }
            foreach (var block in blocks.Values)
                CombineCityParts(block, false);
        }

        private Mesh BuildRoofSnowProfile()
        {
            // Rounded lips and an uneven crown give a visible silhouette above the roof line.
            const int segments = 16;
            float[] radii = { .48f, .456f, .37f, .20f };
            float[] heights = { -.055f, .24f, .61f, .83f };
            int rings = radii.Length;
            var vertices = new Vector3[segments * rings + 1];
            var triangles = new int[segments * ((rings - 1) * 6 + 3)];
            int triangle = 0;
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                float x = Mathf.Cos(angle);
                float z = Mathf.Sin(angle);
                var direction = new Vector3(Mathf.Sign(x) * Mathf.Sqrt(Mathf.Abs(x)), 0f,
                    Mathf.Sign(z) * Mathf.Sqrt(Mathf.Abs(z)));
                float ripple = .65f * Mathf.Sin(angle * 3f + .7f) + .35f * Mathf.Cos(angle * 5f);
                int next = (i + 1) % segments;
                for (int ring = 0; ring < rings; ring++)
                {
                    int current = ring * segments + i;
                    vertices[current] = direction * (radii[ring] * (1f + ripple * .035f)) +
                        Vector3.up * (heights[ring] + (ring == 0 ? 0f : ripple * .11f));
                    if (ring == rings - 1)
                    {
                        triangles[triangle++] = current;
                        triangles[triangle++] = vertices.Length - 1;
                        triangles[triangle++] = ring * segments + next;
                        continue;
                    }
                    int outerNext = ring * segments + next;
                    triangles[triangle++] = current;
                    triangles[triangle++] = current + segments;
                    triangles[triangle++] = outerNext;
                    triangles[triangle++] = current + segments;
                    triangles[triangle++] = outerNext + segments;
                    triangles[triangle++] = outerNext;
                }
            }
            vertices[vertices.Length - 1] = new Vector3(.057f, .91f, -.072f);
            var mesh = new Mesh { name = "Профиль объёмной снежной шапки", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _cityMeshes.Add(mesh);
            return mesh;
        }

        private void BuildTokyoWinter()
        {
            var winter = new GameObject("Токио — зимняя иллюминация").transform;
            winter.SetParent(_city, false);
            var gold = Material("Иллюминация цвета шампанского", new Color(.90f, .66f, .34f), true, city: true);
            var bark = Material("Тёмные зимние ветви", new Color(.12f, .086f, .095f), city: true);
            var powder = Material("Свежий снег", new Color(.70f, .78f, .86f), city: true);
            var oldSnow = Material("Плотный снег в тени", new Color(.48f, .57f, .67f), city: true);
            var pine = Material("Хвоя кадомацу", new Color(.074f, .28f, .16f), city: true);
            var bamboo = Material("Бамбук кадомацу", new Color(.25f, .47f, .20f), city: true);
            var straw = Material("Солома и срезы бамбука", new Color(.67f, .46f, .25f), city: true);
            var red = Material("Красная лента кадомацу", new Color(.61f, .077f, .078f), city: true);

            Mesh drift = BuildSnowDriftMesh();
            BuildArenaChristmasTree(winter, bark, pine, powder, gold, red);
            BuildImportedRoofSnow(winter);
            BuildAlleySnowDrifts(winter, drift, powder);
            InstallDeformableSnow(winter);
            for (int side = 0; side < 3; side++)
            {
                var verge = new GameObject("Снежная обочина " + side).transform;
                verge.SetParent(winter, false);
                verge.localRotation = Quaternion.Euler(0f, side == 0 ? 0f : side == 1 ? 90f : -90f, 0f);
                BuildPlowedSnowbank(verge, powder, side);
                for (int i = 0; i < 13; i++)
                {
                    float x = -26.4f + 4.4f * i;
                    float z = 31.18f + (i % 3) * .19f;
                    AddWinterMesh(verge, "Снежный нанос", drift, new Vector3(x, .065f, z),
                        new Vector3(1.38f + (i % 4) * .43f, .16f + .035f * (i % 3), .61f), oldSnow);
                    AddWinterMesh(verge, "Светлая кромка снега", drift, new Vector3(x + .22f, .123f, z + .08f),
                        new Vector3(1.08f + (i % 3) * .35f, .14f, .50f), powder);
                }
                for (int i = -1; i <= 1; i++)
                    BuildWinterTree(verge, new Vector3(11.9f * i + side * 1.15f, .12f, 31.83f), bark, gold);
                CombineCityParts(verge, false);
            }

            var entries = new GameObject("Новогодние украшения у входов").transform;
            entries.SetParent(winter, false);
            foreach (float x in new[] { -3.09f, 3.09f, -23.76f, -18.24f })
            {
                float z = Mathf.Abs(x) < 4f ? -30.62f : -30.89f;
                BuildKadomatsu(entries, new Vector3(x, .14f, z), pine, bamboo, straw, red);
                AddWinterMesh(entries, "Снег у края тротуара", drift, new Vector3(x + .23f, .12f, z + .17f),
                    new Vector3(.91f, .18f, .43f), powder);
            }

            // The cleared plaza entrance and the two station/parking approaches remain legible.
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 5; i++)
                {
                    float x = side * (6.6f + i * 1.65f);
                    AddWinterMesh(entries, "Снежный вал у торговой площади", drift,
                        new Vector3(x, .12f, -30.35f - .14f * (i % 2)),
                        new Vector3(2.15f + .46f * (i % 3), .44f + .08f * (i % 2), 1.20f), powder);
                }

            const float bannerX = 4.97f;
            AddRoofSnow(entries, new Vector3(bannerX, 4.97f, -30.69f), 2.98f, .24f, .123f, Quaternion.identity);
            Part(entries, "Корпус новогодней вывески", PrimitiveType.Cube,
                new Vector3(bannerX, 4.53f, -30.69f), new Vector3(2.98f, .88f, .19f), bark);
            Vector3 previous = default;
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                var lamp = new Vector3(bannerX + (t - .5f) * 3.15f, 4.08f - .28f * Mathf.Sin(t * Mathf.PI), -30.49f);
                if (i > 0) AddWinterGarlandCable(entries, previous, lamp, bark);
                Part(entries, "Лампочка гирлянды", PrimitiveType.Cube, lamp + Vector3.down * .045f,
                    new Vector3(.09f, .11f, .09f), gold);
                previous = lamp;
            }
            CombineCityParts(entries, false);
            AddAlleyPrint(winter, "謹賀新年", "TokyoNewYear", new Vector3(bannerX, 4.53f, -30.589f),
                Vector3.forward, new Vector2(2.88f, .81f), new Color(.72f, .50f, .30f));
            InstallSnowfall(winter);
        }

        private void InstallDeformableSnow(Transform parent)
        {
            var mech = FindFirstObjectByType<EvaVr.Player.MechLocomotion>();
            var shader = Resources.Load<Shader>("Shaders/ArenaSnowCover");
            if (mech == null || shader == null || !shader.isSupported) return;

            var material = new Material(shader) { name = "Снег на площади" };
            _materials.Add(material);
            var snow = new GameObject("Снег на площади") { layer = CityVisualLayer };
            snow.transform.SetParent(parent, false);
            snow.AddComponent<ArenaSnowCover>().Initialize(mech, material);
        }

        private void BuildAlleySnowDrifts(Transform winter, Mesh drift, Material powder)
        {
            var roadside = new GameObject("Сугробы у тротуаров торгового переулка").transform;
            roadside.SetParent(winter, false);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int pile = 0; pile < 6; pile++)
                {
                    float z = -32.2f - pile * 2.75f + .34f * Mathf.Sin(pile * 2.4f + side);
                    float x = side * (AlleyHalfRoad + .24f + .075f * Mathf.Sin(pile * 1.87f));
                    float height = .36f + .17f * (.5f + .5f * Mathf.Cos(pile * 1.69f + side));
                    AddWinterMesh(roadside, "Нанос у бордюра", drift, new Vector3(x, .155f, z),
                        new Vector3(.64f + .11f * (pile % 3), height, 1.65f + .39f * (pile % 4)), powder);
                }
            }
            CombineCityParts(roadside, false);
        }

        private void BuildPlowedSnowbank(Transform parent, Material powder, int side)
        {
            const int sections = 41;
            const int rows = 5;
            var vertices = new Vector3[sections * rows];
            var triangles = new int[(sections - 1) * (rows - 1) * 6];
            for (int section = 0; section < sections; section++)
            {
                float x = Mathf.Lerp(-28.5f, 28.5f, section / (sections - 1f));
                float crest = .5f + .5f * Mathf.Sin(section * .71f + side * 1.23f);
                float ripple = Mathf.Sin(section * 1.62f + side * 2.1f);
                float taper = Mathf.SmoothStep(0f, 1f, Mathf.Min(section, sections - 1 - section) / 3f);
                float height = taper * (.32f + .26f * crest);
                float edge = 30.38f + .055f * ripple;
                int v = section * rows;
                vertices[v] = new Vector3(x, .014f, edge);
                vertices[v + 1] = new Vector3(x, .019f + height * .32f, edge + .22f);
                vertices[v + 2] = new Vector3(x, .022f + height, edge + .59f + .09f * ripple);
                vertices[v + 3] = new Vector3(x, .035f + height * .63f, edge + 1.03f);
                vertices[v + 4] = new Vector3(x, .045f, edge + 1.60f + .10f * ripple);

                if (section == sections - 1) continue;
                for (int row = 0; row < rows - 1; row++)
                {
                    int i = v + row;
                    int t = (section * (rows - 1) + row) * 6;
                    triangles[t] = i;
                    triangles[t + 1] = i + 1;
                    triangles[t + 2] = i + rows;
                    triangles[t + 3] = i + 1;
                    triangles[t + 4] = i + rows + 1;
                    triangles[t + 5] = i + rows;
                }
            }

            var mesh = new Mesh { name = "Полоса снега вдоль края площади", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _cityMeshes.Add(mesh);
            AddWinterMesh(parent, "Снег вдоль кромки площади", mesh, Vector3.zero, Vector3.one, powder);
        }

        private Mesh BuildSnowDriftMesh()
        {
            const int segments = 10;
            var vertices = new Vector3[2 * segments + 1];
            var indices = new int[segments * 9];
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float edge = .48f + .035f * Mathf.Sin(i * 2.8f);
                vertices[i] = radial * edge + Vector3.down * .5f;
                vertices[i + segments] = radial * (edge * .72f) + Vector3.up * (.25f + .05f * Mathf.Sin(i));
                int next = (i + 1) % segments;
                int t = i * 9;
                indices[t] = i;
                indices[t + 1] = i + segments;
                indices[t + 2] = next;
                indices[t + 3] = i + segments;
                indices[t + 4] = next + segments;
                indices[t + 5] = next;
                indices[t + 6] = 2 * segments;
                indices[t + 7] = next + segments;
                indices[t + 8] = i + segments;
            }
            vertices[2 * segments] = new Vector3(.045f, .5f, -.06f);
            var mesh = new Mesh { name = "Профиль снежного наноса", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _cityMeshes.Add(mesh);
            return mesh;
        }

        private static Transform AddWinterMesh(Transform parent, string name, Mesh mesh, Vector3 position,
            Vector3 scale, Material material)
        {
            var part = new GameObject(name) { layer = CityVisualLayer };
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        private void BuildWinterTree(Transform place, Vector3 feet, Material bark, Material gold)
        {
            Part(place, "Ствол зимнего дерева", PrimitiveType.Cylinder, feet + Vector3.up * 1.56f,
                new Vector3(.25f, 1.56f, .25f), bark);
            for (int branch = 0; branch < 6; branch++)
            {
                float angle = branch * 2.39996f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 start = feet + Vector3.up * (1.36f + .22f * branch);
                Vector3 end = start + direction * (1.45f - branch * .093f) + Vector3.up * 1.25f;
                var limb = Part(place, "Ветвь зимнего дерева", PrimitiveType.Cube, (start + end) * .5f,
                    new Vector3(.068f, .068f, Vector3.Distance(start, end)), bark);
                limb.transform.localRotation = Quaternion.LookRotation(end - start);
                for (int bulb = 1; bulb <= 7; bulb++)
                {
                    Vector3 light = Vector3.Lerp(start, end, bulb / 7f);
                    light += (bulb % 2 == 0 ? Vector3.up : Vector3.down) * .057f;
                    Part(place, "Золотая лампочка на ветке", PrimitiveType.Cube, light, Vector3.one * .087f, gold);
                }
            }
        }

        private void BuildKadomatsu(Transform place, Vector3 feet, Material pine, Material bamboo, Material straw, Material red)
        {
            Part(place, "Соломенное основание кадомацу", PrimitiveType.Cylinder, feet + Vector3.up * .20f,
                new Vector3(.56f, .20f, .56f), straw);
            Part(place, "Красный пояс кадомацу", PrimitiveType.Cylinder, feet + Vector3.up * .27f,
                new Vector3(.576f, .047f, .576f), red);
            for (int i = 0; i < 3; i++)
            {
                float height = i == 1 ? 1.08f : .79f + .11f * i;
                Vector3 stalk = feet + new Vector3((i - 1) * .12f, 0f, (i % 2) * .095f);
                Part(place, "Бамбуковый стебель", PrimitiveType.Cylinder, stalk + Vector3.up * (height * .5f + .14f),
                    new Vector3(.108f, height * .5f, .108f), bamboo);
                var cut = Part(place, "Светлый срез бамбука", PrimitiveType.Cylinder, stalk + Vector3.up * (height + .139f),
                    new Vector3(.108f, .016f, .108f), straw);
                cut.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
            }

            for (int i = 0; i < 7; i++)
            {
                float angle = i * 360f / 7f;
                Quaternion around = Quaternion.Euler(0f, angle, 0f);
                var needles = Part(place, "Веточка сосны", PrimitiveType.Cube,
                    feet + Vector3.up * .44f + around * (Vector3.forward * .171f),
                    new Vector3(.126f, .10f, .34f), pine);
                needles.transform.localRotation = around * Quaternion.Euler(20f, 0f, 0f);
            }
        }

        private void InstallSnowfall(Transform parent)
        {
            var player = FindFirstObjectByType<MechHealth>();
            var shader = Resources.Load<Shader>("Shaders/ArenaSnowflake");
            if (player == null || shader == null || !shader.isSupported) return;

            _snowAnchor = player.GetComponentInChildren<Camera>()?.transform ?? player.transform;
            var emitter = new GameObject("Снег вокруг мехи") { layer = CityVisualLayer };
            emitter.transform.SetParent(parent, false);
            _arenaSnow = emitter.AddComponent<ParticleSystem>();
            _arenaSnow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _arenaSnow.main;
            main.duration = 8f;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = 1024;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.8f, 6.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(.060f, .158f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startSpeed = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.82f, .90f, 1f, .62f), new Color(.97f, .98f, 1f, .94f));
            var emission = _arenaSnow.emission;
            emission.rateOverTime = 165f;
            var shape = _arenaSnow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 10.1f, 24f);
            var velocity = _arenaSnow.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(.26f, .68f);
            velocity.y = new ParticleSystem.MinMaxCurve(-1.36f, -.75f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.22f, .19f);
            var spin = _arenaSnow.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-.26f, .22f);
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.maxParticleSize = .018f;
            renderer.allowRoll = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var material = new Material(shader) { name = "Мягкие снежинки" };
            renderer.sharedMaterial = material;
            _materials.Add(material);
            emitter.transform.position = SnowPosition();
            _arenaSnow.Simulate(4f, true, true, true);
            _arenaSnow.Play();
        }

        private Vector3 SnowPosition() => new Vector3(_snowAnchor.position.x, 7.3f, _snowAnchor.position.z);

        private void FollowSnow()
        {
            if (_arenaSnow == null || _snowAnchor == null) return;
            Vector3 next = SnowPosition();
            bool movedFar = (_arenaSnow.transform.position - next).sqrMagnitude > 196f;
            _arenaSnow.transform.position = next;
            if (movedFar)
            {
                _arenaSnow.Simulate(4f, true, true, true);
                _arenaSnow.Play();
            }
        }
    }
}
