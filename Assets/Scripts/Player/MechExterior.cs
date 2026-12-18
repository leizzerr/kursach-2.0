using System;
using System.Collections.Generic;
using EvaVr.Combat;
using EvaVr.Visuals;
using UnityEngine;

namespace EvaVr.Player
{
    /// <summary>Articulated exterior shell driven by the same mech and hands as the cockpit.</summary>
    [DefaultExecutionOrder(180)]
    public sealed class MechExterior : MonoBehaviour
    {
        internal const int ExteriorLayer = 29;

        [Serializable] private sealed class ModelData { public PartData[] parts; }
        [Serializable] private sealed class PartData
        {
            public string name;
            public float[] vertices;
            public SurfaceData[] surfaces;
        }
        [Serializable] private sealed class SurfaceData
        {
            public string material;
            public int[] indices;
        }

        private sealed class Limb
        {
            public Transform upper;
            public Transform lower;
            public Transform end;
        }

        private readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, Material[]> partMaterials = new Dictionary<string, Material[]>();
        private readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
        private readonly Limb[] legs = new Limb[2];
        private readonly Limb[] arms = new Limb[2];
        private Transform shell, rightGrip;
        private DesktopHandSimulator hands;
        private MechLocomotion locomotion;
        private Vector3 previousPosition;
        private float strideWeight, entryPhase;

        private Transform cockpitFace;

        private void Start()
        {
            var asset = Resources.Load<TextAsset>("Models/Mech/IronSeraphMechBT");
            if (asset == null)
            {
                Debug.LogError("[MechExterior] Не найдены данные модели меха.");
                enabled = false;
                return;
            }
            var model = JsonUtility.FromJson<ModelData>(asset.text);
            foreach (var part in model.parts) BuildMesh(part);

            shell = new GameObject("Iron Seraph — внешний корпус").transform;
            shell.gameObject.layer = ExteriorLayer;
            shell.SetParent(transform, false);
            CreatePart("Torso", "Chassis");
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "Left" : "Right";
                legs[i] = CreateLimb(side, "Thigh", "Shin", "Foot");
                arms[i] = CreateLimb(side, "UpperArm", "Forearm", "Hand");
            }

            cockpitFace = CreatePart("CockpitFace", "Original cockpit face");

            var weapon = GetComponentInChildren<MechWeapon>();
            if (weapon != null && weapon.transform.parent != null)
                rightGrip = weapon.transform.parent.Find("Mech_RightArm_Visual");
            hands = GetComponent<DesktopHandSimulator>();
            locomotion = GetComponent<MechLocomotion>();
            previousPosition = transform.position;
            Pose(false);
        }

        private void BuildMesh(PartData part)
        {
            var vertices = new Vector3[part.vertices.Length / 3];
            for (int i = 0; i < vertices.Length; i++)
            {
                int j = i * 3;
                vertices[i] = new Vector3(part.vertices[j], part.vertices[j + 1], part.vertices[j + 2]);
            }

            var mesh = new Mesh { name = "IronSeraph_" + part.name };
            mesh.vertices = vertices;
            mesh.subMeshCount = part.surfaces.Length;
            var materials = new Material[part.surfaces.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                mesh.SetTriangles(part.surfaces[i].indices, i, false);
                materials[i] = GetMaterial(part.surfaces[i].material);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshes.Add(part.name, mesh);
            partMaterials.Add(part.name, materials);
        }

        private Material GetMaterial(string name)
        {
            if (palette.TryGetValue(name, out var existing)) return existing;
            Color color;
            switch (name)
            {
                case "armor": color = new Color(.25f, .12f, .40f); break;
                case "deep": color = new Color(.16f, .08f, .28f); break;
                case "edge": color = new Color(.34f, .22f, .49f); break;
                case "steel": color = new Color(.29f, .34f, .38f); break;
                case "lime": color = new Color(.48f, .80f, .12f); break;
                case "glass": color = new Color(.045f, .10f, .13f); break;
                case "cyan": color = new Color(.19f, .75f, .83f); break;
                case "amber": color = new Color(.83f, .32f, .075f); break;
                case "black": color = new Color(.028f, .033f, .047f); break;
                default: color = new Color(.075f, .088f, .11f); break;
            }
            var material = new Material(RuntimeShader.SelectLit()) { name = "Mech " + name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", name == "steel" ? .52f : .17f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", name == "glass" ? .66f : .28f);
            if ((name == "cyan" || name == "lime") && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * (name == "cyan" ? 1.1f : .25f));
            }
            palette.Add(name, material);
            return material;
        }

        private Transform CreatePart(string meshName, string objectName)
        {
            var part = new GameObject(objectName) { layer = ExteriorLayer };
            part.transform.SetParent(shell, false);
            part.AddComponent<MeshFilter>().sharedMesh = meshes[meshName];
            part.AddComponent<MeshRenderer>().sharedMaterials = partMaterials[meshName];
            return part.transform;
        }

        private Limb CreateLimb(string side, string upper, string lower, string end) => new Limb
        {
            upper = CreatePart(side + upper, side + " " + upper),
            lower = CreatePart(side + lower, side + " " + lower),
            end = CreatePart(side + end, side + " " + end)
        };

        private void LateUpdate()
        {
            if (shell == null) return;
            var movement = transform.position - previousPosition;
            previousPosition = transform.position;
            movement.y = 0f;
            float distance = movement.magnitude < .5f ? movement.magnitude : 0f;
            float dt = Mathf.Max(Time.unscaledDeltaTime, .0001f);
            bool entry = BattleFlow.Instance?.CurrentPhase == BattleFlow.Phase.Intro;
            if (entry) entryPhase += distance * Mathf.PI / 2.4f;
            float target = entry || BattleFlow.AllowsCombat ? Mathf.Clamp01(distance / (dt * 2.6f)) : 0f;
            strideWeight = Mathf.Lerp(strideWeight, target, 1f - Mathf.Exp(-dt * 9f));
            Pose(entry);
        }

        private void Pose(bool entry)
        {
            float gait = entry ? entryPhase : locomotion != null ? locomotion.GaitPhase : 0f;
            float running = entry || locomotion == null ? 0f : locomotion.SprintBlend;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float phase = gait + i * Mathf.PI;
                float swing = Mathf.Sin(phase);
                float reach = Mathf.Cos(phase) * strideWeight;
                var hip = new Vector3(side * .61f, 2.14f, 0f);
                var ankle = new Vector3(side * .65f,
                    -.68f + Mathf.Max(0f, swing) * strideWeight * (.37f + .12f * running),
                    .04f + reach * (.55f + .23f * running));
                PoseLimb(legs[i], hip, ankle, Vector3.forward, 1.28f, 1.54f, 1.27f, 1.43f);
                legs[i].end.localRotation = Quaternion.Euler(-Mathf.Max(0f, swing) * 12f * strideWeight, 0f, 0f);

                var shoulder = new Vector3(side * 1.32f, 4.28f, -.07f);
                Transform grip = i == 0 ? hands?.LeftArmVisual : rightGrip;
                bool useGrip = grip != null && grip.gameObject.activeInHierarchy && (entry || BattleFlow.AllowsCombat);
                var wrist = useGrip ? shell.InverseTransformPoint(grip.position)
                    : new Vector3(side * 1.42f, 1.97f + Mathf.Abs(reach) * .13f, -.02f - reach * .31f);
                var bend = new Vector3(side * .66f, -.9f, -.15f);
                PoseLimb(arms[i], shoulder, wrist, bend, 1.22f, 1.15f, 1.19f, 1.16f);
                arms[i].end.localRotation = arms[i].lower.localRotation;
                // The existing first-person arm includes the gripping hand and its spear.
                arms[i].end.gameObject.SetActive(!useGrip);
            }
        }

        private static void PoseLimb(Limb limb, Vector3 start, Vector3 end, Vector3 bend,
            float upperLength, float lowerLength, float upperMeshLength, float lowerMeshLength)
        {
            Vector3 delta = end - start;
            float distance = Mathf.Max(.001f, delta.magnitude);
            Vector3 axis = delta / distance;
            // Extend the mechanical telescopes when an authored wall contact exceeds the neutral reach.
            float stretch = Mathf.Max(1f, distance / (upperLength + lowerLength - .025f));
            upperLength *= stretch;
            lowerLength *= stretch;
            float solvedDistance = Mathf.Max(distance, Mathf.Abs(upperLength - lowerLength) + .01f);
            float along = (upperLength * upperLength - lowerLength * lowerLength + solvedDistance * solvedDistance)
                / (2f * solvedDistance);
            float offset = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 joint = start + axis * along + Vector3.ProjectOnPlane(bend, axis).normalized * offset;
            PoseBone(limb.upper, start, joint, upperMeshLength);
            PoseBone(limb.lower, joint, end, lowerMeshLength);
            limb.end.localPosition = end;
        }

        private static void PoseBone(Transform part, Vector3 start, Vector3 end, float meshLength)
        {
            Vector3 delta = end - start;
            part.SetLocalPositionAndRotation(start, Quaternion.FromToRotation(Vector3.down, delta));
            part.localScale = new Vector3(1f, delta.magnitude / meshLength, 1f);
        }

        internal void AttachCockpitFace(Transform hinge)
        {
            if (cockpitFace == null) return;
            cockpitFace.SetParent(hinge, true);
        }

        internal void SetShellVisible(bool visible)
        {
            if (shell != null) shell.gameObject.SetActive(visible);
        }

        public void BuildScenePreview()
        {
            Start();
            // Show the model on the normal layer in the animation studio.
            foreach (var child in GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = 0;
        }
        internal Action<float> CreateStudioKneel()
        {
            if (shell == null) return _ => { };
            var hipStart = new Vector3[2];
            var kneeStart = new Vector3[2];
            var ankleStart = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                hipStart[i] = legs[i].upper.localPosition;
                kneeStart[i] = legs[i].lower.localPosition;
                ankleStart[i] = legs[i].end.localPosition;
            }

            Vector3 standing = transform.localPosition;
            Quaternion standingRotation = transform.localRotation;
            return progress =>
            {
                float step = StudioEase(progress, .10f, .54f);
                float lower = StudioEase(progress, .24f, .88f);
                float shift = StudioEase(progress, 0f, .28f);
                float settle = StudioEase(progress, .86f, 1f);
                float footLift = .33f * Mathf.Sin(step * Mathf.PI);

                Vector3 drop = new Vector3(-.20f * shift + .07f * lower,
                    -.15f * shift - 1.49f * lower + .025f * settle, -.50f * lower);
                var lean = Quaternion.Euler(9f * lower - 2f * settle, 0f, -4f * shift + 2f * lower);
                transform.SetLocalPositionAndRotation(standing + standingRotation * drop, standingRotation * lean);
                Quaternion undoLean = Quaternion.Inverse(lean);

                // Keep the supporting foot planted. The other foot steps back before its knee comes down.
                for (int i = 0; i < 2; i++)
                {
                    bool planted = i == 0;
                    Vector3 kneeTarget = planted
                        ? new Vector3(-.70f, .54f, .66f)
                        : new Vector3(.69f, -.78f, -.39f);
                    Vector3 knee = Vector3.Lerp(kneeStart[i], kneeTarget, lower);
                    Vector3 ankle = ankleStart[i];
                    if (!planted)
                    {
                        ankle = Vector3.Lerp(ankle, new Vector3(.73f, -.37f, -1.76f), step);
                        ankle.y += footLift;
                    }
                    knee = undoLean * (knee - drop);
                    ankle = undoLean * (ankle - drop);
                    PoseBone(legs[i].upper, hipStart[i], knee, 1.27f);
                    PoseBone(legs[i].lower, knee, ankle, 1.43f);
                    legs[i].end.SetLocalPositionAndRotation(ankle,
                        undoLean * Quaternion.Euler(planted ? 0f : 70f * step, 0f, 0f));

                    float side = planted ? -1f : 1f;
                    var shoulder = new Vector3(side * 1.32f, 4.28f, -.07f);
                    var wrist = new Vector3(side * (1.42f + .16f * shift), 1.97f + .26f * lower,
                        -.02f + (planted ? .37f : -.18f) * lower);
                    PoseLimb(arms[i], shoulder, wrist, new Vector3(side * .66f, -.9f, -.15f),
                        1.22f, 1.15f, 1.19f, 1.16f);
                    arms[i].end.localRotation = arms[i].lower.localRotation;
                }
            };
        }

        private static float StudioEase(float progress, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, progress));

        public void DisposeScenePreview() => ReleaseResources();

        private void OnDestroy() => ReleaseResources();

        private void ReleaseResources()
        {
            if (shell != null) Release(shell.gameObject);
            shell = null;
            foreach (var mesh in meshes.Values) Release(mesh);
            foreach (var material in palette.Values) Release(material);
            meshes.Clear();
            palette.Clear();
            partMaterials.Clear();
        }
        private static void Release(UnityEngine.Object item)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                DestroyImmediate(item);
                return;
            }
#endif
            Destroy(item);
        }
    }
}
