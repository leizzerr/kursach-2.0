using System.Collections.Generic;
using UnityEngine;

namespace EvaVr.Player
{
    internal sealed class CockpitLining : MonoBehaviour
    {
        internal const float SeatHeight = 5f;
        internal static readonly Vector3 BoardingInteriorPosition = new Vector3(0f, SeatHeight - .74f, -.13f);
        internal static readonly Vector3 SeatedEye = new Vector3(0f, .06f, -.53f);
        internal static readonly Vector3 BoardingScale = new Vector3(.44f, .70f, .54f);
        internal const float AssetToBoardingScale = .01f;

        private Material cabinLining, cabinMetal, deckGrip, ceilingDiffuser;
        private readonly List<Mesh> cabinMeshes = new List<Mesh>();
        // Cross-section in mech space, from the left shoulder of the roof to the right.
        private static readonly Vector2[] CeilingProfile =
        {
            new Vector2(-.76f, 4.92f), new Vector2(-.59f, 5.13f), new Vector2(-.33f, 5.26f),
            new Vector2(.33f, 5.26f), new Vector2(.59f, 5.13f), new Vector2(.76f, 4.92f)
        };
        private const float CabinFront = .35f;
        private const float CabinBack = -1.31f;
        private const float CabinBackWidth = .82f;
        private const float CabinBackDrop = .14f;

        internal static void InstallInGameplay(Transform cockpit)
        {
            var mount = new GameObject("Обшивка боевой кабины") { layer = 30 };
            mount.transform.SetParent(cockpit, false);
            // The gameplay overlay uses the FBX's unscaled centimetre mesh.
            Vector3 units = BoardingScale * AssetToBoardingScale;
            mount.transform.localScale = new Vector3(1f / units.x, 1f / units.y, 1f / units.z);
            mount.transform.localPosition = -Vector3.Scale(
                BoardingInteriorPosition + SeatedEye, mount.transform.localScale);
            var lining = mount.AddComponent<CockpitLining>();
            lining.Build();
            lining.CloseAboveDisplays();
        }

        private void CloseAboveDisplays()
        {
            // The lip overlaps the first display row from behind and stays behind the instruments.
            const float edgeZ = .001f;
            const float edgeHeight = 4.739f;
            var top = new Vector2[CeilingProfile.Length];
            var bottom = new Vector2[CeilingProfile.Length];
            for (int i = 0; i < top.Length; i++)
            {
                Vector2 point = CeilingProfile[i];
                top[i] = new Vector2(point.x * .965f, point.y + .02f);
                bottom[i] = new Vector2(top[i].x, edgeHeight);
            }
            BuildCabinShell("Обшивка над обзорными модулями", bottom, top, edgeZ, CabinFront, 1,
                Vector3.forward * .036f);
            CabinPlate("Перемычка над экранами", new Vector3(0f, edgeHeight + .138f, edgeZ + .015f),
                new Vector3(1.33f, .276f, .03f), cabinLining);
        }

        internal void Build()
        {
            cabinLining = CockpitFinish.Apply(MechBoarding.MakeMaterial(new Color(.140f, .161f, .174f)),
                "Enamel", 1.4f, .03f, .49f);
            cabinMetal = CockpitFinish.Apply(MechBoarding.MakeMaterial(new Color(.365f, .397f, .399f)),
                "BrushedAlloy", 1.5f, .80f, .54f);
            deckGrip = CockpitFinish.Apply(MechBoarding.MakeMaterial(new Color(.153f, .175f, .172f)),
                "DeckGrip", 1f, .01f, .44f, .54f);
            ceilingDiffuser = MechBoarding.MakeMaterial(new Color(.47f, .70f, .66f));
            if (ceilingDiffuser.HasProperty("_EmissionColor"))
            {
                ceilingDiffuser.EnableKeyword("_EMISSION");
                ceilingDiffuser.SetColor("_EmissionColor", new Color(.23f, .39f, .34f));
            }
            const float floor = SeatHeight - 1.70f;
            const float deck = floor + .19f;

            // The fixed threshold meets the raised deck behind the moving boarding step.
            CabinPlate("Порог кабины", new Vector3(0f, floor, .47f),
                new Vector3(1.06f, .09f, .30f), cabinMetal);
            var slope = CabinPlate("Наклонный настил", new Vector3(0f, (floor + deck) * .5f, .12f),
                new Vector3(1.04f, .075f, .53f), deckGrip);
            slope.localRotation = Quaternion.Euler(22f, 0f, 0f);
            CabinPlate("Пол под креслом", new Vector3(0f, deck, -.43f),
                new Vector3(1.24f, .12f, .89f), cabinLining);
            CabinPlate("Задний настил", new Vector3(0f, deck, -1.08f),
                new Vector3(1.12f, .12f, .44f), cabinLining);
            CabinPlate("Поперечина кресла", new Vector3(0f, 3.63f, -.83f),
                new Vector3(.35f, .075f, .24f), cabinMetal);

            for (int side = -1; side <= 1; side += 2)
            {
                BuildSideLining(side, deck);
                CabinPlate("Направляющая кресла", new Vector3(side * .13f, 3.635f, -.76f),
                    new Vector3(.055f, .10f, .66f), cabinMetal);
                CabinPlate("Закрытый короб под пультом", new Vector3(side * .404f, 3.626f, -.62f),
                    new Vector3(.19f, .23f, .62f), cabinLining);
                CabinPlate("Крепление короба пульта", new Vector3(side * .406f, 3.733f, -.62f),
                    new Vector3(.202f, .038f, .59f), cabinMetal);
                CabinPlate("Боковина порога", new Vector3(side * .55f, floor + .105f, .31f),
                    new Vector3(.15f, .29f, .60f), cabinLining);
            }

            for (int i = 0; i < 3; i++)
                CabinPlate("Противоскользящий профиль порога",
                    new Vector3(0f, floor + .049f, .38f + i * .066f),
                    new Vector3(.84f, .012f, .024f), cabinLining);
            foreach (float x in new[] { -.31f, .31f })
            {
                CabinPlate("Накладка пола", new Vector3(x, deck + .061f, -.57f),
                    new Vector3(.23f, .024f, .36f), deckGrip);
                for (int i = 0; i < 4; i++)
                    CabinPlate("Рифление накладки", new Vector3(x, deck + .076f, -.69f + i * .076f),
                        new Vector3(.185f, .012f, .021f), cabinMetal);
            }
            BuildRearLining(deck);
            BuildCeiling();
        }

        private void BuildSideLining(int side, float deck)
        {
            // Four rows follow the lower shell out to the shoulder where it meets the roof.
            var front = new Vector2[]
            {
                new Vector2(.56f, deck - .045f), new Vector2(.665f, 3.79f),
                new Vector2(.743f, 4.24f), CeilingProfile[CeilingProfile.Length - 1]
            };
            var back = new Vector2[]
            {
                new Vector2(.51f, deck - .045f), new Vector2(.555f, 3.79f),
                new Vector2(.606f, 4.24f), new Vector2(front[3].x * CabinBackWidth, front[3].y - CabinBackDrop)
            };
            BuildCabinShell(side < 0 ? "Левая стенка кабины" : "Правая стенка кабины",
                front, back, CabinFront, CabinBack, side, Vector3.right * (.065f * side), side > 0);

            for (int i = 0; i < front.Length - 1; i++)
            {
                Vector2 a = front[i], b = front[i + 1];
                var seal = CabinPlate("Уплотнение боковины люка",
                    new Vector3(side * ((a.x + b.x) * .5f - .008f), (a.y + b.y) * .5f, CabinFront - .017f),
                    new Vector3(.043f, Vector2.Distance(a, b) + .013f, .073f), cabinMetal);
                seal.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(side * (b.x - a.x), b.y - a.y, 0f));
            }

            // The edge guard sits flush against the wall at the forward edge of the pilot's view.
            var guard = CabinPlate("Накладка передней боковины",
                new Vector3(side * .728f, 4.375f, .205f),
                new Vector3(.043f, .24f, .206f), cabinMetal);
            var inlay = CabinPart(guard, "Матовый индикатор на боковине",
                new Vector3(-side * .51f, .22f, .06f),
                new Vector3(.10f, .044f, .74f), ceilingDiffuser);
            guard.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            inlay.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Service covers sit on the inner walls, clear of the controls and the entrance.
            float coverZ = side < 0 ? -.65f : -.49f;
            var panel = CabinPlate("Крышка обслуживания", new Vector3(side * .635f, 4.39f, coverZ),
                new Vector3(.04f, .24f, .38f), cabinMetal);
            panel.localRotation = Quaternion.Euler(0f, side * -4f, 0f);
            CabinPart(panel, "Вставка крышки", new Vector3(-side * .48f, 0f, 0f),
                new Vector3(.28f, .79f, .83f), cabinLining);
            for (int i = 0; i < 4; i++)
            {
                CabinPart(panel, "Вентиляционная щель", new Vector3(-side * .655f, (i - 1.5f) * .145f, .02f),
                    new Vector3(.14f, .048f, .57f), cabinMetal);
            }
            foreach (float z in new[] { -.43f, .43f })
                CabinPart(panel, "Крепёж крышки", new Vector3(-side * .58f, .38f, z),
                    new Vector3(.17f, .075f, .052f), cabinMetal);
        }

        private void BuildRearLining(float deck)
        {
            int count = CeilingProfile.Length;
            var top = new Vector2[count];
            var bottom = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 p = CeilingProfile[i];
                top[i] = new Vector2(p.x * CabinBackWidth, p.y - CabinBackDrop + .045f);
                bottom[i] = new Vector2(top[i].x, deck - .045f);
            }
            BuildCabinShell("Задняя стенка кабины", bottom, top, CabinBack, CabinBack, 1,
                Vector3.back * .075f, true);
            for (int side = -1; side <= 1; side += 2)
            {
                CabinPlate("Накладка задней стенки", new Vector3(side * .424f, 4.375f, -1.284f),
                    new Vector3(.20f, .77f, .07f), cabinMetal);
                CabinPlate("Уплотнение у кресла", new Vector3(side * .265f, 4.30f, -1.239f),
                    new Vector3(.045f, .70f, .055f), cabinLining);
                var relay = CabinPlate(side < 0 ? "Блок питания кабины" : "Блок связи кабины",
                    new Vector3(side * .416f, 4.09f, -1.231f), new Vector3(.17f, .24f, .085f), cabinLining);
                for (int i = 0; i < 3; i++)
                    CabinPart(relay, "Ребро корпуса", new Vector3(0f, (i - 1) * .20f, .52f),
                        new Vector3(.74f, .081f, .19f), cabinMetal);
            }
        }

        private void BuildCeiling()
        {
            int count = CeilingProfile.Length;
            var back = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 p = CeilingProfile[i];
                back[i] = new Vector2(p.x * CabinBackWidth, p.y - CabinBackDrop);
            }
            Transform ceiling = BuildCabinShell("Потолок кабины", CeilingProfile, back, CabinFront, CabinBack, 1,
                Vector3.up * .075f);

            for (int i = 0; i < count - 1; i++)
            {
                Vector3 a = CeilingProfile[i], b = CeilingProfile[i + 1];
                a.z = b.z = CabinFront;
                var frame = CabinPart(ceiling, "Уплотнитель над люком",
                    (a + b) * .5f + new Vector3(0f, -.018f, -.015f),
                    new Vector3(Vector3.Distance(a, b) + .018f, .055f, .085f), cabinMetal);
                frame.localRotation = Quaternion.FromToRotation(Vector3.right, b - a);
            }

            // Recess the light strips above the pilot and use the existing cabin fill.
            foreach (float x in new[] { -.22f, .22f })
            {
                var channel = CabinPart(ceiling, "Корпус потолочного светильника",
                    new Vector3(x, 5.182f, -.48f), new Vector3(.087f, .038f, .78f), cabinMetal);
                channel.localRotation = Quaternion.Euler(-4.8f, 0f, 0f);
                CabinPart(channel, "Рассеиватель", new Vector3(0f, -.51f, 0f),
                    new Vector3(.62f, .22f, .88f), ceilingDiffuser);
            }

            var vent = CabinPart(ceiling, "Потолочный вентиляционный блок",
                new Vector3(0f, 5.137f, -.93f), new Vector3(.24f, .045f, .26f), cabinMetal);
            vent.localRotation = Quaternion.Euler(-4.8f, 0f, 0f);
            for (int i = 0; i < 5; i++)
                CabinPart(vent, "Щель воздуховода", new Vector3(0f, -.52f, (i - 2) * .145f),
                    new Vector3(.72f, .11f, .065f), cabinLining);
        }

        private Transform BuildCabinShell(string name, Vector2[] first, Vector2[] second,
            float firstZ, float secondZ, int mirror, Vector3 thickness, bool reverse = false)
        {
            var part = new GameObject(name);
            part.transform.SetParent(transform, false);
            part.layer = 30;
            int count = first.Length;
            var points = new Vector3[4 * count];
            var uv = new Vector2[points.Length];
            bool crossSection = Mathf.Approximately(firstZ, secondZ);
            float edgeDistance = 0f;
            float depth = Mathf.Abs(secondZ - firstZ);
            Vector2 lip = Vector2.one * thickness.magnitude;
            for (int i = 0; i < count; i++)
            {
                points[i] = new Vector3(first[i].x * mirror, first[i].y, firstZ);
                points[i + count] = new Vector3(second[i].x * mirror, second[i].y, secondZ);
                points[i + 2 * count] = points[i] + thickness;
                points[i + 3 * count] = points[i + count] + thickness;
                if (i > 0) edgeDistance += Vector2.Distance(first[i - 1], first[i]);
                uv[i] = crossSection ? new Vector2(first[i].x * mirror, first[i].y) : new Vector2(edgeDistance, 0f);
                uv[i + count] = crossSection
                    ? new Vector2(second[i].x * mirror, second[i].y) : new Vector2(edgeDistance, depth);
                uv[i + 2 * count] = uv[i] + lip;
                uv[i + 3 * count] = uv[i + count] + lip;
            }
            var triangles = new List<int>();
            void Quad(int a, int b, int c, int d)
            {
                triangles.Add(a);
                triangles.Add(reverse ? d : b);
                triangles.Add(c);
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(reverse ? b : d);
            }
            for (int i = 0; i < count - 1; i++)
            {
                Quad(i, i + count, i + count + 1, i + 1);
                Quad(i + 2 * count, i + 2 * count + 1, i + 3 * count + 1, i + 3 * count);
                Quad(i, i + 1, i + 2 * count + 1, i + 2 * count);
                Quad(i + count, i + 3 * count, i + 3 * count + 1, i + count + 1);
            }
            Quad(0, 2 * count, 3 * count, count);
            Quad(count - 1, 2 * count - 1, 4 * count - 1, 3 * count - 1);
            var mesh = new Mesh { name = name, vertices = points, uv = uv };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = cabinLining;
            cabinMeshes.Add(mesh);
            return part.transform;
        }

        private static Transform CabinPart(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var part = MechBoarding.Box(parent, name, position, size, material);
            part.gameObject.layer = 30;
            return part;
        }

        private Transform CabinPlate(string name, Vector3 position, Vector3 size, Material material) =>
            CabinPart(transform, name, position, size, material);

        private void OnDestroy()
        {
            if (cabinLining != null) Destroy(cabinLining);
            if (cabinMetal != null) Destroy(cabinMetal);
            if (deckGrip != null) Destroy(deckGrip);
            if (ceilingDiffuser != null) Destroy(ceilingDiffuser);
            foreach (Mesh mesh in cabinMeshes) Destroy(mesh);
        }
    }
}
