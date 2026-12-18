using System;
using System.Collections;
using System.Collections.Generic;
using EvaVr.Player;
using UnityEngine;

namespace EvaVr.Combat
{
    [DefaultExecutionOrder(100)]
    public sealed class AngelFeedingPreview : MonoBehaviour
    {
        [SerializeField] private AngelController angel;
        [SerializeField] private Camera shot;

        private static readonly string[] Titles = { "Захват", "На коленях", "Поглощение ядром", "Смять и бросить" };
        private static readonly float[] Durations = { 6.6f, FeedingDuration + RiseDuration, 7.2f, 8.8f };
        private static readonly float[] BiteTimes = { .73f, KneelingBite, .76f, CrushContact };
        private const float PreyScale = .212f;
        private const float KneelingGrip = .275f;
        private const float KneelingBite = .79f;
        private const float FeedingDuration = 7.5f;
        private const float RiseDuration = 3.1f;
        private const float LeadFootPlant = .34f;
        private const float RearFootPlant = .87f;
        private const float KneelingEndPitch = 2f;
        private const float KneelingEndYaw = -7f;
        private const float FlatAnkleHeight = .295f;
        private const int CrushVariant = 3;
        private const float CrushContact = .43f;
        private const float ThrowRelease = .635f;
        private const float WallContact = .80f;
        private static readonly Vector3 CarStart = new Vector3(.03f, .425f, -2.75f);
        private static readonly Vector3 ThrowPoint = new Vector3(-2.35f, 3.12f, -1.30f);
        private static readonly Vector3 MouthOffset = new Vector3(0f, -.04f, -.58f);
        private static readonly Vector3 MouthPivot = new Vector3(0f, 6.89f, -.13f);
        private static readonly Vector3 KneelingLeftPalm = new Vector3(-1.31f, .68f, -1.53f);
        private static readonly Vector3 KneelingRightPalm = new Vector3(1.31f, .68f, -1.53f);
        private static readonly Vector3 KneelingCamera = new Vector3(3.9f, 4.16f, -7.68f);
        private static readonly Vector3 KneelingFocus = new Vector3(.03f, 4.01f, -1.48f);

        private readonly List<Material> materials = new List<Material>();
        private ArenaPresentation arena;
        private Transform rig, prey, head, mask, jaw, cavity, core, wallScuff;
        private Transform car;
        private Mesh carMesh;
        private Vector3[] carVertices, carNormals, foldVertices, foldNormals, bentVertices, bentNormals;
        private float appliedFold = -1f;
        private Transform[] masonry;
        private Vector3 wallHit;
        private float foldedCarClearance, wallClearance;
        private static readonly Vector3 FlightSpin = new Vector3(199f, 74f, -235f);
        private KneelingLeg leftLeg, rightLeg;
        private Arm left, right;
        private Transform[] sparks;
        private MaterialPropertyBlock coreColor;
        private Renderer coreRenderer;
        private Vector3 ground;
        private Quaternion facing;
        private Vector3 kneelingOrigin;
        private int variant;
        private float elapsed;
        private bool paused;
        private bool ready;
        private bool inArena;
        private GUIStyle buttonStyle;

        public int Variant => variant;
        public float Duration => Durations[variant];

        private void Awake()
        {
            if (inArena) return;
            if (angel == null || shot == null)
            {
                enabled = false;
                return;
            }

            angel.enabled = false;
            arena = gameObject.AddComponent<ArenaPresentation>();
            arena.ConfigureCinematic(angel);
            gameObject.AddComponent<CombatAudio>();
        }

        private IEnumerator Start()
        {
            if (inArena) yield break;
            yield return null;
            var debug = angel.GetComponent<AngelDebugControls>();
            if (debug != null) debug.enabled = false;
            if (Initialize()) PlayVariant(1);
        }

        private bool Initialize()
        {
            rig = arena.AngelVisual;
            if (rig == null)
            {
                Debug.LogError("Не удалось собрать модель Ангела для предпросмотра.", this);
                return false;
            }
            if (!BuildCar()) return false;
            ground = rig.position;
            facing = rig.rotation;
            left = new Arm(rig, -1);
            right = new Arm(rig, 1);
            leftLeg = new KneelingLeg(rig, -1);
            rightLeg = new KneelingLeg(rig, 1);
            SetKneelingBody(KneelingEndPitch, KneelingEndYaw);
            kneelingOrigin = rig.position;
            leftLeg.SaveKneelingPose();
            rightLeg.SaveKneelingPose();
            BuildMaw();
            coreRenderer = Array.Find(rig.GetComponentsInChildren<Renderer>(), r => r.name.StartsWith("Exposed_Core", StringComparison.Ordinal));
            core = coreRenderer.transform;
            coreColor = new MaterialPropertyBlock();

            if (!inArena)
            {
                BuildPreviewPrey();
                BuildWallImpact();
            }
            var sparkMaterial = MakeMaterial("Искры", new Color(1f, .48f, .085f), 1.8f);
            sparks = new Transform[6];
            for (int i = 0; i < sparks.Length; i++)
                sparks[i] = Shape("Обломок", PrimitiveType.Cube, transform, Vector3.zero, Vector3.one, sparkMaterial);

            ready = true;
            return true;
        }

        private void BuildPreviewPrey()
        {
            prey = new GameObject("Малый мех").transform;
            var exterior = prey.gameObject.AddComponent<MechExterior>();
            exterior.enabled = false;
            exterior.BuildScenePreview();
            var preyPalette = new HashSet<Material>();
            foreach (var renderer in prey.GetComponentsInChildren<MeshRenderer>())
                foreach (var material in renderer.sharedMaterials)
                    preyPalette.Add(material);
            foreach (var material in preyPalette)
            {
                if (material.name == "Mech armor" || material.name == "Mech edge")
                {
                    material.color = material.name == "Mech armor"
                        ? new Color(.57f, .60f, .62f) : new Color(.68f, .33f, .15f);
                }
            }
        }

        internal static IEnumerator PlayInArena(ArenaPresentation presentation, Camera camera, Func<bool> skipRequested)
        {
            var stage = new GameObject("TestArena — Ангел и Mazda");
            stage.SetActive(false);
            stage.transform.SetParent(presentation.transform, false);
            var feeding = stage.AddComponent<AngelFeedingPreview>();
            feeding.inArena = true;
            feeding.arena = presentation;
            feeding.shot = camera;
            stage.SetActive(true);
            if (!feeding.Initialize())
            {
                Destroy(stage);
                yield break;
            }

            Transform view = camera.transform;
            Vector3 position = view.localPosition;
            Quaternion rotation = view.localRotation;
            float fov = camera.fieldOfView;
            int mask = camera.cullingMask;
            CameraClearFlags clear = camera.clearFlags;
            presentation.FeedingCutawayActive = true;
            try
            {
                camera.cullingMask &= ~(1 << 30);
                camera.clearFlags = CameraClearFlags.Skybox;
                feeding.PlayVariant(1);
                while (feeding.elapsed < feeding.Duration && !skipRequested()) yield return null;
            }
            finally
            {
                feeding.ResetCombatPose();
                presentation.FeedingCutawayActive = false;
                if (camera != null)
                {
                    view.SetLocalPositionAndRotation(position, rotation);
                    camera.fieldOfView = fov;
                    camera.cullingMask = mask;
                    camera.clearFlags = clear;
                }
            }
        }

        private void ResetCombatPose()
        {
            paused = true;
            rig.SetPositionAndRotation(ground, facing);
            left.Stand();
            right.Stand();
            leftLeg.Stand();
            rightLeg.Stand();
            PoseMaw(Quaternion.identity, 0f);
            car.gameObject.SetActive(false);
            PoseSparks(0f, Vector3.zero);
        }

        [Serializable]
        private sealed class CarPalette
        {
            public CarColor[] colors;
        }

        [Serializable]
        private sealed class CarColor
        {
            public float r, g, b;
        }

        private bool BuildCar()
        {
            const string model = "Models/Angel/MazdaRX7";
            var mesh = Resources.Load<Mesh>(model);
            var palette = Resources.Load<TextAsset>(model + "Palette");
            if (mesh == null || !mesh.isReadable || mesh.blendShapeCount != 1 || palette == null)
            {
                Debug.LogError("Не удалось загрузить модель Mazda RX-7 для сцены Ангела.", this);
                return false;
            }

            var colors = JsonUtility.FromJson<CarPalette>(palette.text).colors;
            if (colors == null || colors.Length != mesh.subMeshCount)
            {
                Debug.LogError("Палитра Mazda RX-7 не совпадает с материалами модели.", this);
                return false;
            }
            var carMaterials = new Material[mesh.subMeshCount];
            for (int i = 0; i < carMaterials.Length; i++)
            {
                var color = colors[i];
                var material = MakeMaterial("Mazda RX-7", new Color(color.r, color.g, color.b), 0f);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", i == 2 ? .24f : .52f);
                if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", i == 2 ? .24f : .52f);
                carMaterials[i] = material;
            }
            car = Pivot("Mazda RX-7", transform, Vector3.zero);
            carMesh = Instantiate(mesh);
            carMesh.MarkDynamic();
            carVertices = mesh.vertices;
            carNormals = mesh.normals;
            foldVertices = new Vector3[mesh.vertexCount];
            foldNormals = new Vector3[mesh.vertexCount];
            bentVertices = new Vector3[mesh.vertexCount];
            bentNormals = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(0, 0, foldVertices, foldNormals, null);
            Quaternion wallRotation = facing * Quaternion.Euler(-9f, -26f, -11f) * Quaternion.Euler(FlightSpin);
            for (int i = 0; i < carVertices.Length; i++)
            {
                Vector3 bent = carVertices[i] + foldVertices[i];
                foldedCarClearance = Mathf.Max(foldedCarClearance, -bent.y);
                wallClearance = Mathf.Max(wallClearance, -(wallRotation * bent).x);
            }
            car.gameObject.AddComponent<MeshFilter>().sharedMesh = carMesh;
            car.gameObject.AddComponent<MeshRenderer>().sharedMaterials = carMaterials;
            return true;
        }

        private void BuildWallImpact()
        {
            Vector3 target = new Vector3(-35.97f, 3.24f, 5.10f);
            wallHit = target;
            GameObject city = GameObject.Find("IronSeraph_Environment");
            float nearest = float.PositiveInfinity;
            if (city != null)
            {
                foreach (Transform building in city.transform)
                {
                    if (building.name != "Foreground infill") continue;
                    foreach (var facade in building.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (facade.sharedMaterial == null || facade.sharedMaterial.name != "Infill concrete") continue;
                        Bounds bounds = facade.bounds;
                        float distance = Vector3.Distance(bounds.center, target);
                        if (distance >= nearest) continue;
                        nearest = distance;
                        wallHit = new Vector3(bounds.max.x + .035f, 3.24f, bounds.center.z);
                    }
                }
            }
            var scuff = MakeMaterial("След удара", new Color(.105f, .09f, .085f), 0f);
            wallScuff = Shape("След на фасаде", PrimitiveType.Sphere, transform, wallHit,
                new Vector3(.075f, .80f, 1.27f), scuff);
            wallScuff.rotation = Quaternion.Euler(17f, 0f, 0f);
            var concrete = MakeMaterial("Кусок фасада", new Color(.36f, .37f, .34f), 0f);
            masonry = new Transform[12];
            for (int i = 0; i < masonry.Length; i++)
                masonry[i] = Shape("Обломок фасада", PrimitiveType.Cube, transform, wallHit, Vector3.one, concrete);
        }

        private void BuildMaw()
        {
            head = Pivot("Поворот головы", rig, MouthPivot);
            mask = Pivot("Подвижная маска", head, new Vector3(0f, .53f, -.24f));
            foreach (var renderer in rig.GetComponentsInChildren<Renderer>())
            {
                if (renderer.name.StartsWith("Mask", StringComparison.Ordinal))
                    renderer.transform.SetParent(mask, true);
                else if (renderer.name == "Head")
                    renderer.transform.SetParent(head, true);
            }
            var inner = MakeMaterial("Внутренняя полость", new Color(.076f, .019f, .032f), 0f);
            var bone = MakeMaterial("Костяная челюсть", new Color(.59f, .55f, .40f), 0f);
            cavity = Shape("Пасть", PrimitiveType.Sphere, head, new Vector3(0f, .07f, -.26f),
                new Vector3(.76f, .64f, .42f), inner);
            jaw = Pivot("Нижняя челюсть", head, new Vector3(0f, -.12f, -.05f));
            Shape("Подбородок", PrimitiveType.Sphere, jaw, new Vector3(0f, -.075f, -.33f),
                new Vector3(.58f, .18f, .43f), bone);
            foreach (int side in new[] { -1, 1 })
            {
                var fang = Shape("Клык", PrimitiveType.Capsule, jaw,
                    new Vector3(side * .219f, .008f, -.46f), new Vector3(.095f, .13f, .10f), bone);
                fang.localRotation = Quaternion.Euler(12f, 0f, -side * 21f);
            }
        }

        public void PlayVariant(int index)
        {
            if (!ready || index < 0 || index >= Titles.Length) return;
            variant = index;
            elapsed = 0f;
            paused = false;
            Pose(0f);
        }

        public void SetPreviewTime(float seconds)
        {
            if (!ready) return;
            paused = true;
            elapsed = Mathf.Clamp(seconds, 0f, Duration);
            Pose(elapsed / Duration);
        }

        private void Update()
        {
            if (!ready || paused || elapsed >= Duration) return;
            float previous = elapsed;
            elapsed = Mathf.Min(Duration, elapsed + Time.unscaledDeltaTime);
            float progress = elapsed / Duration;
            if (variant == 1)
            {
                CueAt(previous, elapsed, FeedingDuration * .12f, CombatAudio.Cue.Step);
                CueAt(previous, elapsed, FeedingDuration * KneelingGrip, CombatAudio.Cue.Attack);
                CueAt(previous, elapsed, FeedingDuration * KneelingBite, CombatAudio.Cue.Damage);
                CueAt(previous, elapsed, FeedingDuration + RiseDuration * LeadFootPlant, CombatAudio.Cue.Step);
                CueAt(previous, elapsed, FeedingDuration + RiseDuration * RearFootPlant, CombatAudio.Cue.Step);
            }
            else if (variant == CrushVariant)
            {
                CueAt(previous, elapsed, .23f * Duration, CombatAudio.Cue.HatchLatch);
                CueAt(previous, elapsed, CrushContact * Duration, CombatAudio.Cue.Damage);
                CueAt(previous, elapsed, ThrowRelease * Duration, CombatAudio.Cue.Swing);
                CueAt(previous, elapsed, WallContact * Duration, CombatAudio.Cue.CoreHit);
            }
            else
            {
                CueAt(previous, elapsed, .29f * Duration, CombatAudio.Cue.HatchLatch);
                CueAt(previous, elapsed, BiteTimes[variant] * Duration,
                    variant == 2 ? CombatAudio.Cue.CoreHit : CombatAudio.Cue.Damage);
            }
            Pose(progress);
        }

        private void Pose(float t)
        {
            if (variant == CrushVariant)
            {
                PoseCrushAndThrow(t);
                return;
            }

            if (masonry != null) PoseWallImpact(-1f);
            if (variant == 1)
            {
                float seconds = t * Duration;
                if (seconds <= FeedingDuration)
                    PoseKneeling(seconds / FeedingDuration);
                else
                    PoseRise((seconds - FeedingDuration) / RiseDuration);
                return;
            }

            car.gameObject.SetActive(false);
            leftLeg.Stand();
            rightLeg.Stand();
            float grab = Ease(t, .07f, .30f);
            float raise = Ease(t, .31f, .55f);
            float reset = Ease(t, .82f, 1f);
            float impactTime = BiteTimes[variant];
            float shock = Pulse(t, impactTime - .014f, .018f, .085f);
            float endLook = Ease(t, .78f, 1f);

            float duck = grab * (1f - raise);
            float pitch = -19f * duck;
            float roll = (variant == 2 ? 0f : -7f * grab) * (1f - raise);
            Vector3 offset = new Vector3(0f, -.43f * duck - .10f * shock, -.72f * grab + .58f * reset);
            rig.SetPositionAndRotation(World(offset), facing * Quaternion.Euler(pitch, -10f * duck, roll));

            Vector3 preyStart = new Vector3(variant == 2 ? -.10f : 1.38f, .90f, -2.38f);
            float jawOpen;
            float swallow;
            float tippedHead;

            if (variant == 0)
            {
                jawOpen = Pulse(t, .48f, .14f, .13f) + .42f * Pulse(t, .75f, .032f, .044f);
                swallow = Ease(t, .66f, .77f);
                tippedHead = -12f * duck + 13f * raise * (1f - reset) - 8f * shock;
            }
            else
            {
                jawOpen = .12f * Pulse(t, .47f, .12f, .24f);
                swallow = Ease(t, .55f, .81f);
                tippedHead = -20f * grab * (1f - reset);
            }
            PoseMaw(Quaternion.Euler(tippedHead, 6f * endLook, 0f), jawOpen);

            Vector3 mouth = rig.InverseTransformPoint(head.TransformPoint(MouthOffset));
            Vector3 intake = variant == 2 ? new Vector3(0f, 5.97f, -.70f) : mouth;
            Vector3 startInRig = rig.InverseTransformPoint(World(preyStart));
            Vector3 liftPoint = variant == 2 ? new Vector3(0f, 5.6f, -1.75f) : new Vector3(.38f, 6.04f, -1.48f);
            Vector3 position = Vector3.Lerp(startInRig, liftPoint, raise);
            float angle = 75f * raise;
            position = Vector3.Lerp(position, intake, swallow);
            float struggle = Mathf.Sin(t * 63f) * grab * (1f - swallow);
            PositionPrey(rig.TransformPoint(position), Quaternion.Euler(14f * struggle, 32f - angle * .80f, -angle), 1f - swallow);

            float leftGrip = variant == 2 ? grab * (1f - Ease(t, .65f, .84f)) : .28f * grab * (1f - reset);
            float rightGrip = grab * (1f - Ease(t, .75f, .97f));
            if (variant == 2) rightGrip = leftGrip;
            left.Reach(position + new Vector3(-.35f, 0f, .13f), leftGrip);
            right.Reach(position + new Vector3(.32f, -.02f, .13f), rightGrip);

            float charge = variant == 2 ? Pulse(t, .38f, .28f, .26f) : .14f * jawOpen;
            SetCorePulse(charge, shock);
            Vector3 burstAt = variant == 2 ? core.position + facing * new Vector3(0f, 0f, -.50f)
                : head.TransformPoint(new Vector3(0f, -.03f, -.53f));
            PoseSparks(t, burstAt);
            PoseCamera(t);
        }

        private void PoseKneeling(float t)
        {
            if (prey != null) prey.gameObject.SetActive(false);
            float search = Ease(t, .04f, .23f);
            float lift = Ease(t, .33f, .63f);
            float approach = Ease(t, .61f, KneelingBite);
            float swallow = Ease(t, KneelingBite, .85f);
            float jolt = Pulse(t, KneelingBite, .026f, .095f);
            float recover = Ease(t, .83f, .99f);

            float lean = -3f - 13f * search * (1f - lift) + 5f * lift - 3.1f * jolt;
            SetKneelingBody(lean, Mathf.Lerp(-4f, 0f, search) + KneelingEndYaw * recover);

            float jawOpen = Ease(t, .55f, .70f) * (1f - Ease(t, .815f, .866f));
            float headPitch = -22f * search * (1f - lift) + 12f * lift - 19f * jolt - 9f * recover;
            PoseMaw(Quaternion.Euler(headPitch, 6f * Ease(t, .03f, .14f) * (1f - search) - 16f * recover, 0f),
                jawOpen * 1.27f);

            Vector3 mouth = head.TransformPoint(MouthOffset);
            Vector3 carried = rig.TransformPoint(new Vector3(0f, 5.78f, -1.79f));
            Quaternion carryPose = facing * Quaternion.Euler(0f, Mathf.Lerp(-14f, 18f, lift),
                -56f * approach - 13f * swallow);
            float fold = Ease(t, .725f, .87f);
            float scale = 1f - swallow;
            Vector3 hood = Vector3.Lerp(new Vector3(-1.26f, .12f, 0f), new Vector3(-.55f, 1.02f, 0f), fold);
            Vector3 bumper = carryPose * (hood * scale);
            Vector3 desired = Vector3.Lerp(World(CarStart), carried, lift);
            Vector3 bitePosition = mouth - bumper + head.forward * Mathf.Lerp(-.64f, .18f, swallow);
            desired = Vector3.Lerp(desired, bitePosition, approach);
            float grab = Ease(t, .07f, KneelingGrip) * (1f - Ease(t, .81f, .96f));
            HoldCar(desired, carryPose, fold, scale, grab);
            SetCar(desired, carryPose, fold, scale);

            SetCorePulse(jawOpen * .14f, jolt * .55f);
            PoseSparks(t, mouth);
            float dolly = Ease(t, 0f, .87f);
            Vector3 eye = Vector3.Lerp(new Vector3(5.25f, 2.75f, -9.75f), KneelingCamera, dolly);
            Vector3 focus = KneelingFocus - Vector3.up * (1.26f * (1f - lift) + .32f * (1f - approach));
            AimCamera(eye, focus, Mathf.Lerp(48f, 42f, dolly));
        }

        private void PoseCrushAndThrow(float t)
        {
            prey.gameObject.SetActive(false);
            float reach = Ease(t, .04f, .23f);
            float lift = Ease(t, .23f, .38f);
            float crush = Ease(t, .39f, .51f);
            float recoil = Pulse(t, CrushContact, .035f, .13f);
            float windup = Ease(t, .50f, .58f);
            float swing = Ease(t, .57f, ThrowRelease);
            float followThrough = Ease(t, ThrowRelease, .78f);
            float settle = Ease(t, .77f, .99f);

            float lean = -4f - 12f * reach * (1f - lift) + 6f * lift - 7f * recoil - 8f * swing * (1f - settle);
            SetKneelingBody(lean, 23f * windup - 60f * swing + 12f * settle);
            PoseMaw(Quaternion.Euler(-20f * reach * (1f - lift) + 9f * swing,
                -20f * swing, 4f * recoil), .22f * recoil);

            Vector3 raised = World(new Vector3(0f, 2.88f, -1.90f));
            Vector3 loaded = raised + facing * new Vector3(1.32f, .43f, .33f);
            Vector3 center = Vector3.Lerp(Vector3.Lerp(World(CarStart), raised, lift), loaded, windup);
            center = Vector3.Lerp(center, World(ThrowPoint), swing);
            Quaternion rotation = facing * Quaternion.Euler(-9f * windup, -14f + 29f * windup - 41f * swing, -11f * crush);
            float armRecovery = 1f - Ease(t, ThrowRelease, .89f);
            Vector3 handFollow = center + facing * (Vector3.left * (.64f * followThrough));
            HoldCar(handFollow, rotation, crush, 1f, reach * armRecovery);

            float flight = Mathf.InverseLerp(ThrowRelease, WallContact, t);
            Vector3 approachWall = wallHit + Vector3.right * wallClearance;
            if (t >= ThrowRelease)
            {
                center = Vector3.Lerp(World(ThrowPoint), approachWall, flight)
                    + Vector3.up * (2.9f * 4f * flight * (1f - flight));
                rotation *= Quaternion.Euler(FlightSpin * flight);
            }

            float bounce = Mathf.InverseLerp(WallContact, .965f, t);
            float drop = bounce * bounce;
            center += new Vector3(2.45f * bounce, (foldedCarClearance + .015f - approachWall.y) * drop, .72f * bounce);
            Quaternion ricochet = rotation * Quaternion.Euler(45f * bounce, -36f * bounce, -93f * bounce);
            rotation = Quaternion.Slerp(ricochet, Quaternion.Euler(0f, 28f, 0f), Ease(bounce, .63f, 1f));
            SetCar(center, rotation, Mathf.Max(crush, Ease(t, WallContact, .827f)), 1f);
            SetCorePulse(.14f * crush * (1f - swing), recoil);
            PoseSparks(t, raised);
            PoseWallImpact(t - WallContact);
            PoseThrowCamera(t, center);
        }

        private void HoldCar(Vector3 center, Quaternion rotation, float fold, float scale, float grip)
        {
            float halfWidth = Mathf.Lerp(1.04f, .45f, fold) * scale;
            float height = Mathf.Lerp(.12f, .86f, fold) * scale;
            Vector3 leftTarget = Vector3.Lerp(World(KneelingLeftPalm),
                center + rotation * new Vector3(-halfWidth, height, .02f), grip);
            Vector3 rightTarget = Vector3.Lerp(World(KneelingRightPalm),
                center + rotation * new Vector3(halfWidth, height, .02f), grip);
            left.Reach(rig.InverseTransformPoint(leftTarget), 1f);
            right.Reach(rig.InverseTransformPoint(rightTarget), 1f);
            left.TurnWrist(Quaternion.Euler(-48f * grip, 17f * grip, -30f * grip));
            right.TurnWrist(Quaternion.Euler(-48f * grip, -17f * grip, 30f * grip));
        }

        private void SetCar(Vector3 center, Quaternion rotation, float fold, float scale)
        {
            car.gameObject.SetActive(scale > .035f);
            car.SetPositionAndRotation(center, rotation);
            car.localScale = Vector3.one * Mathf.Max(scale, .01f);
            if (Mathf.Approximately(appliedFold, fold)) return;
            appliedFold = fold;
            for (int i = 0; i < carVertices.Length; i++)
            {
                bentVertices[i] = carVertices[i] + foldVertices[i] * fold;
                bentNormals[i] = (carNormals[i] + foldNormals[i] * fold).normalized;
            }
            carMesh.SetVertices(bentVertices);
            carMesh.SetNormals(bentNormals);
            carMesh.RecalculateBounds();
        }

        private void PoseWallImpact(float time)
        {
            wallScuff.gameObject.SetActive(time >= 0f);
            for (int i = 0; i < masonry.Length; i++)
            {
                Transform piece = masonry[i];
                bool visible = time >= 0f && time < .18f;
                piece.gameObject.SetActive(visible);
                if (!visible) continue;
                float seconds = time * Durations[CrushVariant];
                float spread = (i % 6 - 2.5f) * .83f;
                float height = 1.8f + (i % 4) * .63f;
                piece.position = wallHit + new Vector3((1.5f + i * .19f) * seconds,
                    Mathf.Max(.09f - wallHit.y, height * seconds - 6.8f * seconds * seconds), spread * seconds);
                piece.rotation = Quaternion.Euler(37f * i + 430f * seconds, -340f * seconds, 26f * i);
                piece.localScale = Vector3.one * (.13f + .06f * (i % 4));
            }
        }

        private void PoseThrowCamera(float t, Vector3 center)
        {
            if (t < ThrowRelease)
            {
                float dolly = Ease(t, .04f, .52f);
                Vector3 eye = Vector3.Lerp(new Vector3(4.65f, 2.58f, -9.4f), new Vector3(2.6f, 3.65f, -7.9f), dolly);
                AimCamera(eye, new Vector3(-.3f, 2.58f + .69f * dolly, -1.6f), 50f);
                return;
            }

            float tracking = Mathf.InverseLerp(ThrowRelease, WallContact, t);
            Vector3 camera = World(new Vector3(Mathf.Lerp(-7f, -27f, tracking), 5.5f, -10f));
            Vector3 focus = center + Vector3.left * (1f + 1.4f * tracking);
            shot.transform.SetPositionAndRotation(camera, Quaternion.LookRotation(focus - camera));
            shot.fieldOfView = 51f;
        }

        private void SetKneelingBody(float pitch, float yaw)
        {
            rig.rotation = facing * Quaternion.Euler(pitch, yaw, 0f);
            leftLeg.Pose(pitch);
            rightLeg.Pose(pitch);
            Vector3 knees = (leftLeg.KneePosition + rightLeg.KneePosition) * .5f - rig.position;
            rig.position = World(new Vector3(0f, .185f, -1.37f)) - knees;
        }

        private void PoseRise(float t)
        {
            if (prey != null) prey.gameObject.SetActive(false);
            car.gameObject.SetActive(false);

            float push = Ease(t, LeadFootPlant, .79f);
            float weightShift = Pulse(t, LeadFootPlant, .19f, .32f);
            float settle = Pulse(t, RearFootPlant, .035f, .08f);
            Vector3 body = Vector3.Lerp(kneelingOrigin, World(new Vector3(0f, -.095f, -.68f)), push);
            body += facing * new Vector3(.38f * weightShift, -.065f * settle, -.37f * weightShift);
            float pitch = Mathf.Lerp(KneelingEndPitch, 0f, push) - 12f * weightShift;
            float yaw = Mathf.Lerp(KneelingEndYaw, 0f, Ease(t, .45f, .91f));
            rig.SetPositionAndRotation(body, facing * Quaternion.Euler(pitch, yaw, -4f * weightShift));

            // The left knee bears the load until the right sole is on the pavement.
            float leadSwing = Ease(t, .08f, LeadFootPlant);
            float rearSwing = Ease(t, .59f, RearFootPlant);
            rightLeg.PlaceFoot(World(new Vector3(.97f, FlatAnkleHeight, -1.38f)), facing, leadSwing, .33f, leadSwing,
                Ease(t, .66f, 1f));
            leftLeg.PlaceFoot(World(new Vector3(-.87f, FlatAnkleHeight, .04f)), facing, rearSwing, .28f, push,
                Ease(t, .72f, 1f));

            Vector3 brace = rightLeg.KneePosition + facing * new Vector3(.13f, .35f, -.08f);
            float handOnKnee = Ease(t, .07f, .35f) * (1f - Ease(t, .60f, .81f));
            Vector3 rightTarget = Vector3.Lerp(World(KneelingRightPalm), brace, handOnKnee);
            Vector3 leftTarget = World(KneelingLeftPalm) +
                facing * new Vector3(-.68f * weightShift, 1.10f * push + .52f * weightShift, -.24f * weightShift);
            left.Reach(rig.InverseTransformPoint(leftTarget), 1f - Ease(t, .26f, .88f));
            right.Reach(rig.InverseTransformPoint(rightTarget), 1f - Ease(t, .63f, .96f));
            right.TurnWrist(Quaternion.Euler(-48f * handOnKnee, 0f, 20f * handOnKnee));

            float look = Ease(t, .40f, .89f);
            PoseMaw(Quaternion.Euler(Mathf.Lerp(3f, -4f, look) - 13f * weightShift,
                Mathf.Lerp(-16f, -10f, look), 0f), 0f);
            SetCorePulse(.12f * weightShift, 0f);
            PoseSparks(0f, head.position);

            float reveal = Ease(t, 0f, .38f);
            float pullback = Ease(t, .12f, .95f);
            Vector3 eye = KneelingCamera + new Vector3(1.6f * pullback, .09f * pullback,
                -2.32f * reveal - 2.2f * pullback);
            Vector3 focus = Vector3.Lerp(KneelingFocus, new Vector3(0f, 4.05f, -.76f), push);
            focus.y -= .85f * reveal * (1f - push);
            AimCamera(eye, focus, Mathf.Lerp(42f, 45f, reveal));
        }

        private void PoseMaw(Quaternion look, float openness)
        {
            head.localRotation = look;
            mask.localRotation = Quaternion.Euler(45f * openness, 0f, 0f);
            jaw.localRotation = Quaternion.Euler(-38f * openness, 0f, 0f);
            cavity.gameObject.SetActive(openness > .03f);
            jaw.gameObject.SetActive(openness > .03f);
        }

        private void PositionPrey(Vector3 center, Quaternion rotation, float scale)
        {
            prey.gameObject.SetActive(scale > .008f);
            prey.localScale = Vector3.one * (PreyScale * Mathf.Max(.008f, scale));
            Quaternion worldRotation = facing * rotation;
            prey.SetPositionAndRotation(center - worldRotation * (Vector3.up * (3.55f * prey.localScale.x)), worldRotation);
        }

        private void SetCorePulse(float charge, float shock)
        {
            coreColor.SetColor("_EmissionColor", new Color(1.2f + 4.4f * charge + 2f * shock, .035f + .65f * charge, .03f));
            coreRenderer.SetPropertyBlock(coreColor);
        }

        private void PoseSparks(float t, Vector3 origin)
        {
            float time = t - BiteTimes[variant];
            float age = Mathf.Clamp01(time / .17f);
            for (int i = 0; i < sparks.Length; i++)
            {
                bool visible = time >= 0f && age < 1f;
                var spark = sparks[i];
                spark.gameObject.SetActive(visible);
                if (!visible) continue;
                float angle = i * 2.4f;
                var velocity = new Vector3(Mathf.Cos(angle) * 1.2f, .42f + Mathf.Sin(angle) * .65f, -.4f - i * .12f);
                spark.position = origin + facing * (velocity * age + Vector3.down * (.85f * age * age));
                spark.rotation = Quaternion.Euler(age * 100f, i * 38f, age * 290f);
                spark.localScale = new Vector3(.07f, .035f, .12f) * (1f - age * .85f);
            }
        }

        private void PoseCamera(float t)
        {
            float dolly = Ease(t, .02f, .86f);
            Vector3 from = variant == 0 ? new Vector3(7.2f, 4.5f, -13.8f) : new Vector3(-5.9f, 4.8f, -13.2f);
            Vector3 to = variant == 0 ? new Vector3(4.6f, 5.7f, -10.2f) : new Vector3(-1.8f, 5.6f, -10.2f);
            AimCamera(Vector3.Lerp(from, to, dolly), new Vector3(.20f, Mathf.Lerp(4.08f, 5.5f, dolly), -.54f), 49f);
        }

        private void AimCamera(Vector3 position, Vector3 focus, float fieldOfView)
        {
            Vector3 eye = World(position);
            shot.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(World(focus) - eye));
            shot.fieldOfView = fieldOfView;
        }

        private static void CueAt(float previous, float time, float beat, CombatAudio.Cue cue)
        {
            if (previous < beat && time >= beat) CombatAudio.Play(cue);
        }

        private void OnGUI()
        {
            if (!ready || inArena) return;
            buttonStyle ??= new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            for (int i = 0; i < Titles.Length; i++)
                if (GUI.Button(new Rect(14f, 14f + i * 34f, 155f, 29f), Titles[i], buttonStyle))
                    PlayVariant(i);
            if (GUI.Button(new Rect(14f, 158f, 155f, 27f), paused ? "Продолжить" : "Пауза", buttonStyle))
                paused = !paused;
            float position = GUI.HorizontalSlider(new Rect(14f, 192f, 155f, 22f), elapsed, 0f, Duration);
            if (Mathf.Abs(position - elapsed) > .001f) SetPreviewTime(position);
        }

        private Material MakeMaterial(string name, Color color, float emission)
        {
            var material = new Material(EvaVr.Visuals.RuntimeShader.SelectLit()) { name = name, color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (emission > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            materials.Add(material);
            return material;
        }

        private static Transform Shape(string name, PrimitiveType type, Transform parent, Vector3 position,
            Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            return go.transform;
        }

        private static Transform Pivot(string name, Transform parent, Vector3 position)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.localPosition = position;
            return node;
        }

        private Vector3 World(Vector3 point) => ground + facing * point;
        private static float Ease(float t, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));
        private static float Pulse(float t, float start, float rise, float fall) =>
            Ease(t, start, start + rise) * (1f - Ease(t, start + rise, start + rise + fall));

        private void OnDestroy()
        {
            if (prey != null) Destroy(prey.gameObject);
            if (carMesh != null) Destroy(carMesh);
            foreach (var material in materials) Destroy(material);
        }

        private sealed class KneelingLeg
        {
            private readonly Transform rig, hip, knee, ankle;
            private readonly Vector3 upper, lower;
            private readonly float side;
            private Vector3 kneelingFoot;
            private Quaternion kneelingHipRotation, kneelingKneeRotation, kneelingFootRotation;

            public KneelingLeg(Transform rig, int side)
            {
                this.rig = rig;
                this.side = side;
                hip = rig.Find(AngelRig.HipName + side);
                knee = hip.Find(AngelRig.KneeName + side);
                ankle = knee.Find(AngelRig.AnkleName + side);
                upper = knee.localPosition;
                lower = ankle.localPosition;
            }

            public Vector3 KneePosition => knee.position;

            public void Pose(float torsoPitch)
            {
                hip.localRotation = Quaternion.Euler(29f - torsoPitch, 0f, 0f);
                knee.localRotation = Quaternion.Euler(-116f, 0f, 0f);
                ankle.localRotation = Quaternion.Euler(-57f, 0f, 0f);
            }

            public void SaveKneelingPose()
            {
                kneelingFoot = ankle.position;
                kneelingHipRotation = hip.localRotation;
                kneelingKneeRotation = knee.localRotation;
                kneelingFootRotation = ankle.rotation;
            }

            public void PlaceFoot(Vector3 landing, Quaternion flatFoot, float swing, float lift,
                float unfold, float straighten)
            {
                Vector3 target = Vector3.Lerp(kneelingFoot, landing, swing);
                float arc = 4f * swing * (1f - swing);
                target += flatFoot * new Vector3(side * .32f * arc, lift * arc, 0f);
                Quaternion footRotation = Quaternion.Slerp(kneelingFootRotation, flatFoot, swing);
                // Clear the pavement as the long toes rotate underneath the ankle.
                float sole = (footRotation * new Vector3(0f, -.295f, -.58f)).y;
                float toe = (footRotation * new Vector3(0f, -.269f, -.866f)).y;
                float pavement = landing.y - FlatAnkleHeight;
                target.y = Mathf.Max(target.y, pavement - Mathf.Min(sole, toe) + .08f * arc);
                Vector3 goal = rig.InverseTransformPoint(target) - hip.localPosition;
                Vector3 direction = goal.normalized;
                float a = upper.magnitude, b = lower.magnitude;
                float reach = Mathf.Clamp(goal.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
                float along = (a * a - b * b + reach * reach) / (2f * reach);
                Vector3 kneeGuide = Vector3.Lerp(kneelingHipRotation * upper,
                    new Vector3(side * .24f, 0f, -1f), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(3f * unfold)));
                kneeGuide = Vector3.Lerp(kneeGuide, upper, straighten);
                Vector3 bend = Vector3.ProjectOnPlane(kneeGuide, direction).normalized;
                Vector3 joint = direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));

                Quaternion hipReference = Quaternion.Slerp(kneelingHipRotation, Quaternion.identity, unfold);
                Quaternion kneeReference = Quaternion.Slerp(kneelingKneeRotation, Quaternion.identity, unfold);
                hip.localRotation = Quaternion.FromToRotation(hipReference * upper, joint) * hipReference;
                Vector3 shin = Quaternion.Inverse(hip.localRotation) * (direction * reach - joint);
                knee.localRotation = Quaternion.FromToRotation(kneeReference * lower, shin) * kneeReference;
                ankle.rotation = footRotation;
            }

            public void Stand()
            {
                hip.localRotation = Quaternion.identity;
                knee.localRotation = Quaternion.identity;
                ankle.localRotation = Quaternion.identity;
            }
        }

        private sealed class Arm
        {
            private readonly Transform arm, elbow, wrist;
            private readonly Vector3 upper, lower, palm;
            private readonly float side;

            public Arm(Transform rig, int side)
            {
                this.side = side;
                arm = rig.Find(AngelRig.ArmName + side);
                elbow = arm.Find(AngelRig.ElbowName + side);
                wrist = elbow.Find(AngelRig.WristName + side);
                upper = elbow.localPosition;
                palm = AngelRig.Palm(side);
                lower = wrist.localPosition;
            }

            public Vector3 Reach(Vector3 target, float weight)
            {
                Vector3 goal = Vector3.Lerp(palm, target, weight) - arm.localPosition;
                float a = upper.magnitude, b = lower.magnitude;
                float reach = Mathf.Clamp(goal.magnitude, Mathf.Abs(a - b) + .02f, a + b - .015f);
                Vector3 direction = goal.normalized;
                Vector3 bend = Vector3.ProjectOnPlane(new Vector3(side, -.28f, .30f), direction).normalized;
                Vector3 restBend = Vector3.ProjectOnPlane(upper, (palm - arm.localPosition).normalized).normalized;
                bend = Vector3.ProjectOnPlane(Vector3.Lerp(restBend, bend, weight), direction).normalized;
                float along = (a * a - b * b + reach * reach) / (2f * reach);
                Vector3 joint = direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                var shoulderPose = Quaternion.FromToRotation(upper, joint);
                arm.localRotation = shoulderPose;
                elbow.localRotation = Quaternion.FromToRotation(lower, Quaternion.Inverse(shoulderPose) * (direction * reach - joint));
                wrist.localRotation = Quaternion.identity;
                return arm.localPosition + direction * reach;
            }

            public void Stand()
            {
                arm.localRotation = Quaternion.identity;
                elbow.localRotation = Quaternion.identity;
                wrist.localRotation = Quaternion.identity;
            }

            public void TurnWrist(Quaternion rotation) => wrist.localRotation = rotation;
        }
    }
}
