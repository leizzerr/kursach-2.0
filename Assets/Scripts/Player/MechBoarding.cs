using System.Collections.Generic;
using EvaVr.Visuals;
using UnityEngine;

namespace EvaVr.Player
{
    public static class MechBoarding
    {
        public const float UnlockStart = .72f;
        public const float UnlockPreviewEnd = 1.42f;
        public const float OpeningEnd = 2.8f;
        internal const float LiftStart = 1.48f;
        private const float EntryOffsetZ = -.88f;
        private const float DoorZ = -1.46f;
        private const float HingeZ = -1.26f;

        private static void AlignFrontEntry(Transform entry, Transform mech)
        {
            entry.SetParent(mech, false);
            entry.SetLocalPositionAndRotation(new Vector3(0f, 0f, EntryOffsetZ), Quaternion.Euler(0f, 180f, 0f));
        }

        public static System.Action<float> BuildScenePreview(Transform root, float seatHeight, out System.Action dispose, Transform pilotParent = null, bool useSharedInterior = false)
        {
            var materials = new List<Material>();
            Material hull = MakeMaterial(new Color(.24f, .13f, .36f));
            Material steel = MakeMaterial(new Color(.24f, .30f, .34f));
            Material grip = MakeMaterial(new Color(.66f, .83f, .18f));
            Material seal = MakeMaterial(new Color(.036f, .047f, .055f));
            steel.SetFloat("_Metallic", .42f);
            steel.SetFloat("_Smoothness", .46f);
            materials.AddRange(new[] { hull, steel, grip, seal });
            float sill = seatHeight - 1.72f;
            var entry = new GameObject("Передний вход в кабину").transform;
            AlignFrontEntry(entry, root);
            var hatch = new BoardingHatch(entry, sill, hull, steel, grip, seal, root.GetComponent<MechExterior>(), useSharedInterior);
            var pilot = SaitamaPilot.Create(entry, new Vector3(.30f, -1f, -5.6f), materials);
            if (pilot != null && pilotParent != null)
                pilot.SetParent(pilotParent, true);
            foreach (Material material in materials)
                material.hideFlags = HideFlags.HideAndDontSave;
            dispose = () =>
            {
                hatch.ReleaseMeshes();
                foreach (Material material in materials)
                {
                    if (Application.isPlaying) Object.Destroy(material);
                    else Object.DestroyImmediate(material);
                }
            };
            return hatch.Pose;
        }

        private sealed class BoardingHatch
        {
            private readonly List<Mesh> armorMeshes = new List<Mesh>();
            private readonly Transform hinge, ramp;
            private readonly Light entryLight;
            private readonly Transform[] boltHeads = new Transform[2];
            private readonly Transform[] barrels = new Transform[2];
            private readonly Transform[] rods = new Transform[2];
            private readonly float sill;

            private float previousPose = -1f;

            public BoardingHatch(Transform root, float sill, Material armor, Material steel, Material accent,
                Material seal, MechExterior exterior, bool useSharedInterior)
            {
                this.sill = sill;
                hinge = Pivot(root, "Upper hinge", new Vector3(0f, sill + 2.05f, HingeZ));
                exterior?.AttachCockpitFace(hinge);
                ramp = Pivot(root, "Lower boarding ramp", new Vector3(0f, sill - .08f, DoorZ - .06f));

                var moving = new HatchMesh();
                moving.Beam(new Vector3(-.68f, -.075f, .026f), new Vector3(.68f, -.075f, .026f), .061f, steel);
                moving.Beam(new Vector3(-.63f, -1.81f, -.03f), new Vector3(.63f, -1.81f, -.03f), .042f, steel);
                for (int side = -1; side <= 1; side += 2)
                {
                    moving.Beam(new Vector3(side * .63f, -.07f, .03f), new Vector3(side * .81f, -.32f, .008f), .05f, seal);
                    moving.Beam(new Vector3(side * .81f, -.32f, .008f), new Vector3(side * .77f, -1.52f, -.02f), .05f, seal);
                    moving.Beam(new Vector3(side * .77f, -1.52f, -.02f), new Vector3(side * .61f, -1.81f, -.03f), .05f, seal);
                    moving.Box(new Vector3(side * .69f, -.83f, -.17f), new Vector3(.16f, .19f, .13f), armor, .036f);
                    moving.Box(new Vector3(side * .744f, -1.30f, -.065f), new Vector3(.15f, .21f, .095f), steel, .021f);
                    moving.Box(new Vector3(side * .65f, -.075f, .075f), new Vector3(.15f, .08f, .046f), steel, .015f);
                }
                armorMeshes.Add(moving.Build(hinge, "Подрамник и уплотнение створки"));

                var steps = new HatchMesh();
                steps.Box(new Vector3(0f, 0f, -.31f), new Vector3(1.04f, .13f, .62f), armor, .054f);
                steps.Box(new Vector3(0f, .064f, -.317f), new Vector3(.93f, .035f, .49f), seal, .014f);
                for (int i = 0; i < 5; i++)
                    steps.Box(new Vector3(0f, .088f, -.12f - i * .095f), new Vector3(.79f, .013f, .021f), steel);
                for (int side = -1; side <= 1; side += 2)
                {
                    steps.Box(new Vector3(side * .459f, .077f, -.32f), new Vector3(.047f, .048f, .48f), steel, .012f);
                    steps.Box(new Vector3(side * .457f, .105f, -.48f), new Vector3(.021f, .009f, .113f), accent);
                }
                armorMeshes.Add(steps.Build(ramp, "Трап с противоскользящими накладками"));

                var frame = new HatchMesh();
                frame.Box(new Vector3(0f, sill - .04f, -1.020f), new Vector3(1.25f, .12f, .66f), steel);
                frame.Box(new Vector3(0f, sill + 1.39f, -1.260f), new Vector3(.86f, .071f, .092f), seal, .026f);
                frame.Box(new Vector3(0f, sill + 1.372f, -1.295f), new Vector3(.73f, .027f, .028f), accent, .01f);
                frame.Box(new Vector3(0f, sill - 1.27f, -1.180f), new Vector3(1.04f, .12f, .55f), steel, .026f);
                if (!useSharedInterior)
                    AddPreviewInterior(frame, armor, steel, accent);
                entryLight = Pivot(root, "Entry lamp", new Vector3(0f, sill + 1.19f, -1.300f)).gameObject.AddComponent<Light>();
                entryLight.type = LightType.Point;
                entryLight.range = 1.9f;
                entryLight.color = new Color(.68f, .89f, 1f);
                entryLight.shadows = LightShadows.None;
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    frame.Box(new Vector3(side * .81f, sill + 2.03f, HingeZ + .05f),
                        new Vector3(.28f, .20f, .24f), armor, .045f);
                    if (useSharedInterior)
                    {
                        frame.Box(new Vector3(side * .79f, sill + .70f, -1.06f),
                            new Vector3(.21f, .29f, .34f), armor, .044f);
                        frame.Box(new Vector3(side * .67f, sill + .14f, -.98f),
                            new Vector3(.20f, .27f, .48f), armor, .047f);
                    }
                    else
                    {
                        frame.Box(new Vector3(side * .615f, sill + .64f, -.87f),
                            new Vector3(.19f, 1.61f, .55f), armor, .061f);
                        frame.Box(new Vector3(side * .54f, sill + .69f, -1.080f),
                            new Vector3(.043f, 1.27f, .52f), steel);
                    }

                    var lockPosition = new Vector3(side * .78f, sill + .74f, DoorZ + .13f);
                    frame.Box(lockPosition + new Vector3(side * .07f, 0f, .044f), new Vector3(.30f, .24f, .075f), seal, .024f);
                    foreach (int edge in new[] { -1, 1 })
                        frame.Box(lockPosition + Vector3.up * (.077f * edge), new Vector3(.27f, .047f, .13f), steel, .013f);
                    boltHeads[i] = Pivot(root, "Retracting lock bolt", lockPosition);
                    var bolt = new HatchMesh();
                    bolt.Box(Vector3.zero, new Vector3(.27f, .080f, .09f), steel, .015f);
                    bolt.Box(new Vector3(-side * .070f, 0f, -.051f), new Vector3(.072f, .039f, .015f), accent);
                    armorMeshes.Add(bolt.Build(boltHeads[i], "Ригель с маркировкой"));

                    frame.Box(new Vector3(side * .70f, sill - .33f, -1.370f), new Vector3(.088f, 1.40f, .09f), steel, .011f);
                    foreach (float y in new[] { -.93f, -.19f, .32f })
                        frame.Box(new Vector3(side * .70f, sill + y, -1.010f), new Vector3(.13f, .11f, .72f), steel);
                    for (int rung = 0; rung < 3; rung++)
                        frame.Box(Handhold(side, rung), new Vector3(.18f, .071f, .105f), accent, .02f);
                    frame.Box(new Vector3(side * .43f, sill - 1.08f, -.880f),
                        new Vector3(.10f, .50f, .11f), armor, .019f, Quaternion.Euler(-46f, 0f, 0f));

                    var hydraulic = new HatchMesh();
                    hydraulic.Tube(.06f, -.5f, .5f, armor);
                    hydraulic.Tube(.068f, -.5f, -.32f, seal);
                    hydraulic.Tube(.067f, .31f, .5f, steel);
                    barrels[i] = Pivot(root, "Hydraulic cylinder", Vector3.zero);
                    armorMeshes.Add(hydraulic.Build(barrels[i], "Гидроцилиндр"));
                    var rod = new HatchMesh();
                    rod.Tube(.025f, -.5f, .5f, steel);
                    rods[i] = Pivot(root, "Hydraulic rod", Vector3.zero);
                    armorMeshes.Add(rod.Build(rods[i], "Шток"));
                }
                armorMeshes.Add(frame.Build(root, "Неподвижная рама люка"));
                Pose(0f);
            }

            private void AddPreviewInterior(HatchMesh frame, Material armor, Material steel, Material accent)
            {
                frame.Box(new Vector3(0f, sill + 1.47f, -1.020f), new Vector3(1.18f, .09f, .64f), steel);
                frame.Box(new Vector3(0f, sill + .73f, -.980f), new Vector3(1.18f, 1.46f, .08f), steel);
                frame.Box(new Vector3(0f, sill + .105f, -1.210f), new Vector3(.69f, .28f, .32f), armor, .044f);
                frame.Box(new Vector3(0f, sill + .24f, -1.190f), new Vector3(.62f, .13f, .31f), steel);
                frame.Box(new Vector3(0f, sill + .66f, -1.080f), new Vector3(.56f, .72f, .13f), steel);
                frame.Box(new Vector3(0f, sill + 1.04f, -1.100f), new Vector3(.29f, .19f, .14f), steel);
                for (int side = -1; side <= 1; side += 2)
                    frame.Box(new Vector3(side * .16f, sill + .68f, -1.154f), new Vector3(.036f, .53f, .025f), accent);
            }

            public Vector3 Handhold(int side, int rung) =>
                new Vector3(side * .70f, sill - .68f + .465f * rung, -1.44f);

            public void Pose(float time)
            {
                time = Mathf.Clamp(time, 0f, OpeningEnd);
                if (time == previousPose) return;
                previousPose = time;
                float lift = Ease(time, LiftStart, 2.72f);
                float lower = Ease(time, 1.82f, OpeningEnd);
                entryLight.intensity = 1.8f * Ease(time, 1.64f, 2.24f);
                hinge.localRotation = Quaternion.Euler(106f * lift, 0f, 0f);
                ramp.localRotation = Quaternion.Euler(Mathf.Lerp(-82f, -7f, lower), 0f, 0f);
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    float offset = .12f * i;
                    float unlock = Ease(time, UnlockStart + offset, UnlockStart + offset + .44f);
                    boltHeads[i].localPosition = new Vector3(side * Mathf.Lerp(.66f, .91f, unlock),
                        sill + .74f, DoorZ + .13f);
                    Vector3 mount = new Vector3(side * .71f, sill + .82f, DoorZ + .44f);
                    Vector3 joint = hinge.localPosition + hinge.localRotation * new Vector3(side * .69f, -.83f, -.17f);
                    Vector3 piston = mount + (joint - mount) * .65f;
                    Link(barrels[i], mount, piston);
                    Link(rods[i], piston, joint);
                }
            }

            public void ReleaseMeshes()
            {
                foreach (Mesh mesh in armorMeshes)
                {
                    if (Application.isPlaying) Object.Destroy(mesh);
                    else Object.DestroyImmediate(mesh);
                }
                armorMeshes.Clear();
            }

            private static Transform Pivot(Transform parent, string name, Vector3 position)
            {
                var pivot = new GameObject(name).transform;
                pivot.SetParent(parent, false);
                pivot.localPosition = position;
                return pivot;
            }

            private static void Link(Transform part, Vector3 start, Vector3 end)
            {
                Vector3 delta = end - start;
                part.localPosition = (start + end) * .5f;
                part.localRotation = Quaternion.FromToRotation(Vector3.up, delta);
                part.localScale = new Vector3(1f, delta.magnitude, 1f);
            }
        }

        // Each rigid hatch section owns one mesh, with one submesh for each shared material.
        private sealed class HatchMesh
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Material> materials = new List<Material>();
            private readonly List<List<int>> indices = new List<List<int>>();

            public void Box(Vector3 center, Vector3 size, Material material, float bevel = 0f,
                Quaternion? rotation = null)
            {
                Quaternion orientation = rotation ?? Quaternion.identity;
                Vector3 half = size * .5f;
                float inset = Mathf.Min(bevel, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * .95f);
                Vector2[] profile = inset > 0f
                    ? new[]
                    {
                        new Vector2(-half.x + inset, -half.y), new Vector2(half.x - inset, -half.y),
                        new Vector2(half.x, -half.y + inset), new Vector2(half.x, half.y - inset),
                        new Vector2(half.x - inset, half.y), new Vector2(-half.x + inset, half.y),
                        new Vector2(-half.x, half.y - inset), new Vector2(-half.x, -half.y + inset)
                    }
                    : new[]
                    {
                        new Vector2(-half.x, -half.y), new Vector2(half.x, -half.y),
                        new Vector2(half.x, half.y), new Vector2(-half.x, half.y)
                    };
                Prism(profile, half.z, center, orientation, material);
            }

            public void Beam(Vector3 from, Vector3 to, float width, Material material)
            {
                Vector3 direction = to - from;
                Box((from + to) * .5f, new Vector3(width, direction.magnitude + .013f, width),
                    material, .008f, Quaternion.FromToRotation(Vector3.up, direction));
            }

            public void Tube(float radius, float from, float to, Material material)
            {
                const int sides = 10;
                var circle = new Vector2[sides];
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * (2f * Mathf.PI / sides);
                    circle[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                }
                Prism(circle, (to - from) * .5f, Vector3.up * ((from + to) * .5f),
                    Quaternion.Euler(-90f, 0f, 0f), material);
            }

            private void Prism(Vector2[] profile, float depth, Vector3 center, Quaternion rotation, Material material)
            {
                int slot = materials.IndexOf(material);
                if (slot < 0)
                {
                    slot = materials.Count;
                    materials.Add(material);
                    indices.Add(new List<int>());
                }
                List<int> triangles = indices[slot];
                int count = profile.Length;
                var front = new Vector3[count];
                var back = new Vector3[count];
                int capStart = vertices.Count;
                for (int i = 0; i < count; i++)
                {
                    Vector2 p = profile[i];
                    front[i] = center + rotation * new Vector3(p.x, p.y, depth);
                    back[i] = center + rotation * new Vector3(p.x, p.y, -depth);
                    vertices.Add(front[i]);
                    normals.Add(rotation * Vector3.forward);
                }
                vertices.AddRange(back);
                for (int i = 0; i < count; i++) normals.Add(rotation * Vector3.back);
                for (int i = 1; i < count - 1; i++)
                {
                    Triangle(triangles, capStart, capStart + i, capStart + i + 1);
                    Triangle(triangles, capStart + count, capStart + count + i + 1, capStart + count + i);
                }
                for (int i = 0; i < count; i++)
                {
                    int next = (i + 1) % count;
                    int sideStart = vertices.Count;
                    vertices.Add(back[i]);
                    vertices.Add(back[next]);
                    vertices.Add(front[next]);
                    vertices.Add(front[i]);
                    Vector2 edge = profile[next] - profile[i];
                    Vector3 normal = rotation * new Vector3(edge.y, -edge.x, 0f).normalized;
                    for (int v = 0; v < 4; v++) normals.Add(normal);
                    Triangle(triangles, sideStart, sideStart + 1, sideStart + 2);
                    Triangle(triangles, sideStart, sideStart + 2, sideStart + 3);
                }
            }

            private static void Triangle(List<int> triangles, int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public Mesh Build(Transform parent, string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.subMeshCount = materials.Count;
                for (int i = 0; i < indices.Count; i++) mesh.SetTriangles(indices[i], i, false);
                mesh.RecalculateBounds();
                var part = new GameObject(name);
                part.transform.SetParent(parent, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = materials.ToArray();
                return mesh;
            }
        }

        internal static Transform Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            return part.transform;
        }

        internal static Material MakeMaterial(Color color)
        {
            var material = new Material(RuntimeShader.SelectLit());
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }

        private static float Ease(float t, float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
    }
}
