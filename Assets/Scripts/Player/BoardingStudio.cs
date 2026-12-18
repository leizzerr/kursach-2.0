using System;
using System.Collections;
using System.Linq;
using EvaVr.Combat;
using UnityEngine;

namespace EvaVr.Player
{
    [ExecuteAlways]
    public sealed class BoardingStudio : MonoBehaviour
    {
        private const float SeatHeight = CockpitLining.SeatHeight;
        private const float KneelEnd = 2.15f;
        private const float OpeningDelay = KneelEnd - MechBoarding.UnlockStart;
        public const float Duration = OpeningDelay + MechBoarding.OpeningEnd;
        private const float ApproachDuration = .82f;
        private const float LeftGrip = .48f;
        private const float StepLoad = 1.16f;
        private const float RightGrip = 1.52f;
        private const float EndTurn = 3.33f;
        private const float ReadyTime = 4.78f;
        private const int InteriorMask = 1 << 30;
        private const float ReachThreshold = 1.72f;
        private const float ClearThreshold = 2.06f;
        private const float SeatedTime = 3.56f;
        private const float CloseStart = 3.66f;
        private const float CloseEnd = 4.52f;
        public const float FirstBoardingEnd = Duration + ApproachDuration + 5.12f;
        public const float UnlockEnd = OpeningDelay + MechBoarding.UnlockPreviewEnd;
        private const float StandDuration = 1.6f;
        private const float CabinHandoffTime = FirstBoardingEnd + .35f;
        private GameObject model, pilot;
        private MechExterior exterior;
        private Action<float> pose;
        private Action<float> kneel;
        private Action disposeMaterials;
        private float time;
        private bool firstBoarding = true;
        private bool paused;
        private Camera studioCamera;
        private Camera arenaCamera;
        private CockpitInterior gameplayCockpit;
        private CockpitStatusBootPreview hatchStatus;
        private float arenaFov;
        private Vector3 arenaEyePosition;
        private Quaternion arenaEyeRotation;
        private Transform gameplayCabin;
        private Vector3 gameplayCabinRest;
        private Vector3 cameraPosition;
        private Quaternion cameraRotation;
        private float cameraFov, cameraNear;
        private int cameraMask;
        private Transform entry, interior, hands;
        private PilotArm left, right;
        private CombatAudio studioAudio;
        private Material gloveMaterial, sleeveMaterial;
        private CockpitLivePanels cockpitPanels;
        private Renderer[] cockpitLabels;
        private Vector3 pilotStartEye;
        private Quaternion pilotStartLook;
        private static readonly Vector3 ApproachEye = new Vector3(-.26f, .63f, 3.55f);
        private static readonly Vector3 SeatedEye = CockpitLining.SeatedEye;
        private float EndTime => firstBoarding ? FirstBoardingEnd : Duration;

        internal static IEnumerator PlayInArena(Rigidbody body, Camera camera, Transform right,
            Transform left, Transform spear, Action beginEntry, bool entryOnly, Func<bool> skipRequested, Func<IEnumerator> onSeated)
        {
            Transform view = camera.transform;
            Vector3 viewPosition = view.localPosition;
            Quaternion viewRotation = view.localRotation;
            float fov = camera.fieldOfView;
            float near = camera.nearClipPlane;
            int mask = camera.cullingMask;
            CameraClearFlags clear = camera.clearFlags;
            Color background = camera.backgroundColor;
            var overlay = body.GetComponentInChildren<CockpitRenderLayer>(true);
            var panels = overlay != null ? overlay.GetComponent<CockpitLivePanels>() : null;
            var exterior = body.GetComponent<MechExterior>();
            Transform spearGrip = spear.parent;
            Vector3 spearPosition = spear.localPosition;
            Quaternion spearRotation = spear.localRotation;
            bool rightVisible = right.gameObject.activeSelf;
            bool leftVisible = left.gameObject.activeSelf;
            bool cockpitVisible = overlay != null && overlay.gameObject.activeSelf;
            var playback = new GameObject("TestArena — посадка в мех");
            playback.SetActive(false);
            var studio = playback.AddComponent<BoardingStudio>();
            studio.arenaCamera = camera;
            studio.gameplayCockpit = body.GetComponent<CockpitInterior>();
            studio.arenaFov = fov;
            studio.arenaEyePosition = viewPosition;
            studio.arenaEyeRotation = viewRotation;
            bool completed = false;

            try
            {
                Vector3 start = new Vector3(0f, body.position.y, MechEntry.StartZ);
                body.position = start;
                body.transform.position = start;
                playback.transform.SetPositionAndRotation(start, body.rotation);
                overlay?.SetVisible(false);
                panels?.SetDirectWorldView(true);
                if (cockpitVisible) overlay.gameObject.SetActive(false);
                exterior?.SetShellVisible(false);
                right.gameObject.SetActive(false);
                left.gameObject.SetActive(false);

                playback.SetActive(true);
                if (studio.interior == null) yield break;
                spear.SetParent(studio.model.transform, false);
                spear.SetLocalPositionAndRotation(MechEntry.SpearMount, MechEntry.SpearMountRotation);
                float end = FirstBoardingEnd + StandDuration;
                if (entryOnly)
                    studio.SetTime(end);
                else
                {
                    if (onSeated != null)
                    {
                        float seated = Duration + ApproachDuration + SeatedTime;
                        while (studio.time < seated && !skipRequested())
                        {
                            yield return null;
                            studio.Advance(seated);
                        }
                        if (!skipRequested()) yield return onSeated();
                    }

                    while (studio.time < end && !skipRequested())
                    {
                        yield return null;
                        studio.Advance(end);
                        if (cockpitVisible && panels != null && studio.gameplayCabin == null
                            && studio.time >= CabinHandoffTime)
                            studio.UseGameplayCabin(overlay, panels);
                    }
                }

                // The upright pose is also the first pose of the alley sequence.
                view.SetLocalPositionAndRotation(viewPosition, viewRotation);
                camera.fieldOfView = fov;
                camera.nearClipPlane = near;
                playback.SetActive(false);
                if (overlay != null)
                {
                    overlay.gameObject.SetActive(cockpitVisible);
                    overlay.SetVisible(cockpitVisible);
                }
                if (studio.gameplayCabin != null)
                    studio.gameplayCabin.localPosition = studio.gameplayCabinRest;
                if (panels != null)
                    panels.ShowSeatedView();
                else
                {
                    camera.cullingMask = mask;
                    camera.clearFlags = clear;
                    camera.backgroundColor = background;
                }
                exterior?.SetShellVisible(true);
                spear.SetParent(spearGrip, false);
                spear.SetLocalPositionAndRotation(spearPosition, spearRotation);
                right.gameObject.SetActive(rightVisible);
                left.gameObject.SetActive(leftVisible);
                if (skipRequested()) MechEntry.PlaceAtBattleStart(body);
                else
                {
                    beginEntry();
                    yield return MechEntry.Play(body, view, right, left, spear, skipRequested);
                }
                completed = true;
            }
            finally
            {
                if (spear != null && spearGrip != null)
                {
                    spear.SetParent(spearGrip, false);
                    spear.SetLocalPositionAndRotation(spearPosition, spearRotation);
                }
                if (studio.gameplayCabin != null)
                    studio.gameplayCabin.localPosition = studio.gameplayCabinRest;
                if (playback != null)
                {
                    playback.SetActive(false);
                    Destroy(playback);
                }
                if (!completed)
                {
                    if (overlay != null)
                    {
                        overlay.gameObject.SetActive(cockpitVisible);
                        overlay.SetVisible(cockpitVisible);
                    }
                    panels?.SetDirectWorldView(false);
                    if (camera != null)
                    {
                        view.SetLocalPositionAndRotation(viewPosition, viewRotation);
                        camera.fieldOfView = fov;
                        camera.nearClipPlane = near;
                        camera.cullingMask = mask;
                        camera.clearFlags = clear;
                        camera.backgroundColor = background;
                    }
                    if (exterior != null) exterior.SetShellVisible(true);
                }
                if (right != null) right.gameObject.SetActive(rightVisible);
                if (left != null) left.gameObject.SetActive(leftVisible);
            }
        }

        private void UseGameplayCabin(CockpitRenderLayer overlay, CockpitLivePanels panels)
        {
            gameplayCabin = overlay.transform;
            gameplayCabinRest = gameplayCabin.localPosition;
            cockpitPanels.SetStudioFrame(false, 0f);
            model.SetActive(false);
            overlay.gameObject.SetActive(true);
            overlay.SetVisible(true);
            studioCamera.nearClipPlane = cameraNear;
            panels.ShowSeatedView();
            FollowPilotSeat();
        }

        private void FollowPilotSeat()
        {
            // The cockpit follows the moving seat during the rise and ends at the gameplay mounting point.
            Transform view = studioCamera.transform;
            Vector3 seatShift = view.parent.TransformVector(view.localPosition - arenaEyePosition);
            gameplayCabin.localPosition = gameplayCabinRest + gameplayCabin.parent.InverseTransformVector(seatShift);
        }

        private void OnEnable()
        {
            model = new GameObject("Iron Seraph и Сайтама")
            {
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            model.transform.SetParent(transform, false);
            exterior = model.AddComponent<MechExterior>();
            exterior.enabled = false;
            exterior.BuildScenePreview();
            kneel = exterior.CreateStudioKneel();
            pose = MechBoarding.BuildScenePreview(model.transform, SeatHeight, out disposeMaterials, transform, Application.IsPlaying(gameObject));
            // The pilot is separate from the animated chassis, but has the same lifetime.
            pilot = transform.Find("Saitama — pilot")?.gameObject;
            if (pilot != null) pilot.hideFlags = model.hideFlags;
            pilotStartEye = pilot != null
                ? pilot.transform.position + transform.up * 1.58f
                : transform.TransformPoint(new Vector3(-.30f, .58f, 4.72f));
            entry = model.transform.Find("Передний вход в кабину");
            pilotStartLook = Quaternion.LookRotation(
                transform.TransformPoint(new Vector3(0f, 2.4f, .5f)) - pilotStartEye, transform.up);
            if (Application.IsPlaying(gameObject))
            {
                PrepareFirstPerson();
                if (arenaCamera == null)
                    studioAudio = gameObject.AddComponent<CombatAudio>();
            }
            firstBoarding = true;
            paused = false;
            time = 0f;
            SetTime(time);
        }

        private void Update()
        {
            if (arenaCamera != null || !Application.IsPlaying(gameObject) || paused || time >= EndTime) return;
            Advance(EndTime);
        }

        private void Advance(float end)
        {
            float previous = time;
            time = Mathf.Min(time + Time.unscaledDeltaTime, end);
            SetTime(time);
            PlayCues(previous, time);
        }

        private void OnGUI()
        {
            if (arenaCamera != null || !Application.IsPlaying(gameObject)) return;
            if (GUI.Button(new Rect(16f, 16f, 188f, 30f), "Первая посадка"))
                Replay(true);
            if (GUI.Button(new Rect(16f, 52f, 188f, 30f), "Только открытие"))
                Replay(false);
            if (GUI.Button(new Rect(16f, 88f, 188f, 30f), paused ? "Продолжить" : "Пауза"))
                paused = !paused;
            float frame = GUI.HorizontalSlider(new Rect(16f, 127f, 188f, 22f), time, 0f, EndTime);
            if (Mathf.Abs(frame - time) > .001f)
            {
                paused = true;
                time = frame;
                SetTime(time);
            }
        }

        private void Replay(bool embark)
        {
            firstBoarding = embark;
            paused = false;
            time = 0f;
            SetTime(time);
        }

        public void SetTime(float value)
        {
            float amount = Mathf.InverseLerp(.12f, KneelEnd, value);
            if (arenaCamera != null && value > FirstBoardingEnd)
                amount = 1f - Mathf.InverseLerp(FirstBoardingEnd, FirstBoardingEnd + StandDuration, value);
            kneel?.Invoke(amount);
            float board = value - Duration - ApproachDuration;
            float hatchTime = board > CloseStart && firstBoarding
                ? Mathf.Lerp(MechBoarding.OpeningEnd, 0f, Ease(board, CloseStart, CloseEnd))
                : Mathf.Max(0f, value - OpeningDelay);
            pose?.Invoke(hatchTime);
            if (firstBoarding && value >= Duration)
            {
                ShowFirstPerson(board);
                if (arenaCamera != null && value > FirstBoardingEnd)
                {
                    float settle = Ease(value, CabinHandoffTime, FirstBoardingEnd + StandDuration);
                    Transform view = studioCamera.transform;
                    Vector3 eye = view.parent.TransformPoint(arenaEyePosition);
                    Quaternion look = view.parent.rotation * arenaEyeRotation;
                    view.SetPositionAndRotation(Vector3.Lerp(view.position, eye, settle),
                        Quaternion.Slerp(view.rotation, look, settle));
                }
                if (gameplayCabin != null) FollowPilotSeat();
            }
            else
                ShowExterior();
            hatchStatus?.SetHatchActivationTime(board - CloseEnd);
        }

        private void PrepareFirstPerson()
        {
            if (entry == null) return;
            studioCamera = arenaCamera != null ? arenaCamera : Camera.main;
            if (studioCamera == null) return;
            cameraPosition = studioCamera.transform.position;
            cameraRotation = studioCamera.transform.rotation;
            cameraFov = studioCamera.fieldOfView;
            cameraNear = studioCamera.nearClipPlane;
            cameraMask = studioCamera.cullingMask;
            if (arenaCamera != null)
            {
                cameraPosition = transform.TransformPoint(new Vector3(.95f, 2.7f, 9.4f));
                cameraRotation = Quaternion.LookRotation(
                    transform.TransformPoint(new Vector3(0f, 2.6f, 0f)) - cameraPosition, transform.up);
                cameraFov = 58f;
                cameraMask |= 1 << MechExterior.ExteriorLayer;
            }
            foreach (var node in model.GetComponentsInChildren<Transform>(true))
                node.gameObject.layer = MechExterior.ExteriorLayer;

            interior = new GameObject("Интерьер для посадки").transform;
            interior.SetParent(model.transform, false);
            interior.localPosition = CockpitLining.BoardingInteriorPosition;
            var cockpit = interior.gameObject.AddComponent<CockpitInterior>();
            Transform cabinRoot = cockpit.BuildBoardingInterior(studioCamera, SeatedEye, gameplayCockpit);
            if (arenaCamera != null && gameplayCockpit != null &&
                gameplayCockpit.gameObject.scene.name == BattleFlow.VisualArena)
                hatchStatus = cabinRoot.gameObject.AddComponent<CockpitStatusBootPreview>();
            cockpitLabels = cabinRoot.GetComponentsInChildren<TextMesh>(true)
                .Select(label => label.GetComponent<Renderer>()).ToArray();
            cockpitPanels = cabinRoot.GetComponent<CockpitLivePanels>();
            model.AddComponent<CockpitLining>().Build();
            var hinge = entry.Find("Upper hinge");
            var visor = new GameObject("Панели крышки кабины").transform;
            visor.gameObject.layer = 30;
            visor.SetPositionAndRotation(hinge.position, model.transform.rotation);
            visor.SetParent(hinge, true);
            var hatchDisplays = cabinRoot.GetComponentsInChildren<Renderer>(true);
            foreach (var display in hatchDisplays)
            {
                if (!IsHatchDisplay(display.name)) continue;
                cockpit.MountDisplayOnHatch(display, visor);
                if (display.name == "Hull_HoloProjector" || display.name == "AT_HoloProjector")
                    AddProjectorBracket(hinge, display);
            }

            hatchStatus?.PrepareHatchActivation();

            hands = new GameObject("Руки Сайтамы").transform;
            hands.SetParent(transform, false);
            gloveMaterial = MechBoarding.MakeMaterial(new Color(.62f, .13f, .10f));
            sleeveMaterial = MechBoarding.MakeMaterial(new Color(.88f, .61f, .16f));
            left = new PilotArm(hands, -1f, gloveMaterial, sleeveMaterial);
            right = new PilotArm(hands, 1f, gloveMaterial, sleeveMaterial);
        }

        private void AddProjectorBracket(Transform hinge, Renderer projector)
        {
            Bounds housing = projector.bounds;
            Vector3 housingMount = hinge.InverseTransformPoint(
                housing.center - model.transform.up * (.65f * housing.extents.y));
            // The lower crossmember of the hatch frame sits directly below the projectors.
            Vector3 frameMount = new Vector3(Mathf.Clamp(housingMount.x, -.59f, .59f), -1.81f, -.03f);
            Vector3 span = housingMount - frameMount;
            Transform bracket = MechBoarding.Box(hinge, "Опора проектора на крышке",
                (housingMount + frameMount) * .5f, new Vector3(.075f, span.magnitude + .045f, .05f),
                projector.sharedMaterial);
            bracket.localRotation = Quaternion.FromToRotation(Vector3.up, span);
            bracket.gameObject.layer = projector.gameObject.layer;
        }

        private static bool IsHatchDisplay(string name) =>
            name.StartsWith("Hull_Holo", StringComparison.Ordinal) ||
            name.StartsWith("AT_Holo", StringComparison.Ordinal) ||
            name.StartsWith("Rounded_", StringComparison.Ordinal) ||
            name.StartsWith("TF_Header", StringComparison.Ordinal) ||
            name.StartsWith("TF_Overhead", StringComparison.Ordinal) ||
            name.StartsWith("TF_DisplayPixel", StringComparison.Ordinal) ||
            name.StartsWith("TF_CouplerSocket", StringComparison.Ordinal) ||
            name.StartsWith("TF_CableClamp", StringComparison.Ordinal);

        private void ShowExterior()
        {
            if (studioCamera == null) return;
            studioCamera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            studioCamera.fieldOfView = cameraFov;
            studioCamera.nearClipPlane = cameraNear;
            studioCamera.cullingMask = cameraMask | InteriorMask;
            cockpitPanels.SetStudioFrame(false, 0f);
            SetCockpitLabels(false);
            hands.gameObject.SetActive(false);
            if (pilot != null) pilot.SetActive(true);
        }

        private void ShowFirstPerson(float board)
        {
            if (studioCamera == null) return;
            if (pilot != null) pilot.SetActive(false);
            var view = studioCamera.transform;
            Vector3 seat = interior.TransformPoint(SeatedEye);
            Vector3 eye = PilotEye(board, seat);
            bool inside = entry.InverseTransformPoint(eye).z >= -1.47f;
            if (gameplayCabin == null)
            {
                SetCockpitLabels(inside && board >= ReadyTime);
                bool powerOn = board >= CloseStart;
                cockpitPanels.SetStudioFrame(powerOn, powerOn ? board - CloseStart : 0f);
                studioCamera.cullingMask = cameraMask | InteriorMask;
                studioCamera.nearClipPlane = .025f;
            }
            float survey = Ease(board, 1.42f, 2.22f) * (1f - Ease(board, 2.85f, SeatedTime));
            float seatedFov = arenaCamera != null ? arenaFov : 81f;
            studioCamera.fieldOfView = Mathf.Lerp(71f, seatedFov, Ease(board, ClearThreshold, SeatedTime)) + 21f * survey;

            Vector3 leftHold = entry.TransformPoint(new Vector3(-.70f, SeatHeight - 1.935f, -1.50f));
            Vector3 rightHold = entry.TransformPoint(new Vector3(.70f, SeatHeight - 1.47f, -1.50f));
            Vector3 sill = entry.TransformPoint(new Vector3(.23f, SeatHeight - 1.74f, -1.69f));
            Vector3 face = entry.TransformPoint(new Vector3(0f, SeatHeight - .58f, -1.16f));
            float checkLeft = Ease(board, .14f, .40f) * (1f - Ease(board, .78f, 1.15f));
            float checkRight = Ease(board, 1.23f, 1.56f) * (1f - Ease(board, 1.83f, 2.17f));
            Vector3 aim = Vector3.Lerp(face, leftHold, checkLeft * .70f);
            aim = Vector3.Lerp(aim, rightHold, checkRight * .52f);
            Quaternion outsideLook = Quaternion.LookRotation(aim - eye, transform.up);
            Vector3 headAtThreshold = PilotEye(ReachThreshold, seat);
            Quaternion thresholdLook = Quaternion.LookRotation(face - headAtThreshold, transform.up);
            outsideLook = Quaternion.Slerp(outsideLook, thresholdLook, Ease(board, 1.46f, ReachThreshold));
            if (board < 0f)
                outsideLook = Quaternion.Slerp(pilotStartLook, outsideLook, Ease(board, -ApproachDuration, 0f));
            Quaternion seatedLook = model.transform.rotation * Quaternion.Euler(14f, 0f, 0f);
            // Look into the cabin while the left hand is still on the sill.
            Quaternion acrossCabin = model.transform.rotation * Quaternion.Euler(25f, -45f, -3f);
            Quaternion look = board < 2.54f
                ? Quaternion.Slerp(outsideLook, acrossCabin, Ease(board, 1.94f, 2.43f))
                : Quaternion.Slerp(acrossCabin, seatedLook, Ease(board, 2.54f, EndTurn));
            float cushion = Impulse(board, 3.28f, .42f);
            view.SetPositionAndRotation(eye - model.transform.up * (.052f * cushion),
                look * Quaternion.Euler(2.5f * cushion, 0f, 0f));

            if (gameplayCabin != null) return;
            hands.gameObject.SetActive(board >= -.20f && board < 4.18f);
            float leftContact = Ease(board, .20f, LeftGrip) * (1f - Ease(board, RightGrip, 1.71f));
            float rightContact = Ease(board, 1.19f, RightGrip) * (1f - Ease(board, 1.90f, 2.12f));
            float sillContact = Ease(board, 1.71f, 1.90f) * (1f - Ease(board, 2.22f, 2.58f));
            Vector3 leftRest = view.TransformPoint(new Vector3(-.30f, -.43f, .40f));
            Vector3 rightRest = view.TransformPoint(new Vector3(.31f, -.44f, .39f));
            Vector3 leftPalm = Vector3.Lerp(leftRest, leftHold, leftContact);
            leftPalm = Vector3.Lerp(leftPalm, sill, sillContact);
            Vector3 rightPalm = Vector3.Lerp(rightRest, rightHold, rightContact);
            var panel = interior.TransformPoint(SeatedEye + new Vector3(.05f, -.36f, .52f));
            float confirm = Ease(board, 3.67f, 3.96f) * (1f - Ease(board, 4.04f, 4.18f));
            rightPalm = Vector3.Lerp(rightPalm, panel, confirm);

            left.Pose(view, entry.rotation, leftPalm, Mathf.Max(leftContact, sillContact * .65f));
            right.Pose(view, entry.rotation, rightPalm, rightContact);

        }

        private void SetCockpitLabels(bool visible)
        {
            foreach (Renderer label in cockpitLabels)
                label.enabled = visible;
        }

        private Vector3 PilotEye(float time, Vector3 seat)
        {
            // Pause at each change of support. The head leads the hips through the opening.
            Vector3 approach = transform.TransformPoint(ApproachEye);
            if (time < 0f)
            {
                float walk = Ease(time, -ApproachDuration, 0f);
                float bob = .023f * Mathf.Sin(walk * Mathf.PI * 4f) * Mathf.Sin(walk * Mathf.PI);
                return Vector3.Lerp(pilotStartEye, approach, walk) + transform.up * bob;
            }
            Vector3 reach = entry.TransformPoint(new Vector3(-.27f, SeatHeight - 1.66f, -2.89f));
            Vector3 step = entry.TransformPoint(new Vector3(-.22f, SeatHeight - 1.36f, -2.38f));
            Vector3 threshold = entry.TransformPoint(new Vector3(.06f, SeatHeight - .69f, -1.53f));
            Vector3 through = entry.TransformPoint(new Vector3(.07f, SeatHeight - .65f, -.69f));
            Vector3 overSeat = interior.TransformPoint(SeatedEye + new Vector3(.16f, .10f, .24f));
            if (time < .51f) return Vector3.Lerp(approach, reach, Ease(time, 0f, .51f));
            if (time < 1.20f) return Vector3.Lerp(reach, step, Ease(time, .51f, 1.20f));
            if (time < ReachThreshold) return Vector3.Lerp(step, threshold, Ease(time, 1.20f, ReachThreshold));
            if (time < ClearThreshold) return Vector3.Lerp(threshold, through, Ease(time, ReachThreshold, ClearThreshold));
            if (time < 2.66f) return Vector3.Lerp(through, overSeat, Ease(time, ClearThreshold, 2.66f));
            return Vector3.Lerp(overSeat, seat, Ease(time, 2.66f, SeatedTime));
        }

        private void PlayCues(float previous, float current)
        {
            PlayCue(previous, current, KneelEnd - .24f, CombatAudio.Cue.HatchLatch);
            PlayCue(previous, current, OpeningDelay + MechBoarding.UnlockStart, CombatAudio.Cue.HatchLatch);
            PlayCue(previous, current, OpeningDelay + MechBoarding.LiftStart, CombatAudio.Cue.HatchDrive);
            if (!firstBoarding) return;
            float climbStart = Duration + ApproachDuration;
            PlayCue(previous, current, Duration + .24f, CombatAudio.Cue.Step);
            PlayCue(previous, current, Duration + .60f, CombatAudio.Cue.Step);
            PlayCue(previous, current, climbStart + LeftGrip, CombatAudio.Cue.HatchLatch);
            PlayCue(previous, current, climbStart + StepLoad, CombatAudio.Cue.Step);
            PlayCue(previous, current, climbStart + SeatedTime - .22f, CombatAudio.Cue.Step);
            PlayCue(previous, current, climbStart + CloseStart, CombatAudio.Cue.HatchDrive);
            PlayCue(previous, current, climbStart + CloseEnd, CombatAudio.Cue.HatchLatch);
        }

        private static void PlayCue(float previous, float current, float at, CombatAudio.Cue cue)
        {
            if (previous < at && current >= at) CombatAudio.Play(cue);
        }

        private static float Impulse(float time, float start, float duration)
        {
            float progress = Mathf.Clamp01((time - start) / duration);
            return Mathf.Sin(progress * Mathf.PI) * (1f - progress);
        }

        private sealed class PilotArm
        {
            private readonly float side;
            private readonly Transform glove, forearm, upperArm;
            private readonly Transform[] fingers = new Transform[4];

            public PilotArm(Transform parent, float side, Material leather, Material cloth)
            {
                this.side = side;
                glove = new GameObject(side < 0f ? "Левая рука" : "Правая рука").transform;
                glove.SetParent(parent, false);
                MechBoarding.Box(glove, "Ладонь", Vector3.zero, new Vector3(.126f, .083f, .135f), leather);
                MechBoarding.Box(glove, "Большой палец", new Vector3(-side * .067f, -.024f, .035f),
                    new Vector3(.035f, .044f, .082f), leather).localRotation = Quaternion.Euler(0f, -side * 25f, 0f);
                for (int i = 0; i < fingers.Length; i++)
                {
                    Transform joint = new GameObject("Сустав пальца").transform;
                    joint.SetParent(glove, false);
                    joint.localPosition = new Vector3((i - 1.5f) * .029f, -.018f, .057f);
                    MechBoarding.Box(joint, "Палец", new Vector3(0f, 0f, .042f),
                        new Vector3(.024f, .036f, .086f - .008f * Mathf.Abs(i - 1)), leather);
                    fingers[i] = joint;
                }
                forearm = MechBoarding.Box(parent, "Рукав", Vector3.zero, Vector3.one, cloth);
                upperArm = MechBoarding.Box(parent, "Плечо", Vector3.zero, Vector3.one, cloth);
            }

            public void Pose(Transform eye, Quaternion entryRotation, Vector3 palm, float grip)
            {
                Quaternion rotation = Quaternion.Slerp(eye.rotation, entryRotation * Quaternion.Euler(22f, 0f, -side * 68f), grip);
                glove.SetPositionAndRotation(palm, rotation);
                foreach (Transform joint in fingers)
                    joint.localRotation = Quaternion.Euler(Mathf.Lerp(10f, 77f, grip), 0f, 0f);

                Vector3 wrist = palm - glove.forward * .067f;
                Vector3 shoulder = eye.TransformPoint(new Vector3(side * .205f, -.29f, -.12f));
                Vector3 delta = wrist - shoulder;
                float distance = Mathf.Max(.05f, delta.magnitude);
                Vector3 axis = delta / distance;
                Vector3 bend = Vector3.ProjectOnPlane(eye.right * side - eye.up, axis).normalized;
                float half = distance * .5f;
                float elbowHeight = Mathf.Sqrt(Mathf.Max(.0025f, .35f * .35f - half * half));
                Vector3 elbow = shoulder + axis * half + bend * elbowHeight;
                Link(upperArm, shoulder, elbow, .132f);
                Link(forearm, elbow, wrist, .108f);
            }

            private static void Link(Transform part, Vector3 from, Vector3 to, float width)
            {
                Vector3 delta = to - from;
                part.SetPositionAndRotation((from + to) * .5f, Quaternion.LookRotation(delta));
                part.localScale = new Vector3(width, width, delta.magnitude);
            }
        }

        private static float Ease(float time, float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, time));

        private void OnDisable()
        {
            if (studioCamera != null && interior != null && hands != null)
            {
                if (arenaCamera == null) ShowExterior();
                else cockpitPanels.SetStudioFrame(false, 0f);
            }
            if (hands != null) Destroy(hands.gameObject);
            if (gloveMaterial != null) Destroy(gloveMaterial);
            if (sleeveMaterial != null) Destroy(sleeveMaterial);
            studioCamera = null;
            if (studioAudio != null) Destroy(studioAudio);
            studioAudio = null;
            pose = null;
            kneel = null;
            if (exterior != null) exterior.DisposeScenePreview();
            exterior = null;
            if (model != null)
            {
                if (Application.IsPlaying(gameObject)) Destroy(model);
                else DestroyImmediate(model);
            }
            model = null;
            if (pilot != null)
            {
                if (Application.IsPlaying(gameObject)) Destroy(pilot);
                else DestroyImmediate(pilot);
            }
            pilot = null;
            disposeMaterials?.Invoke();
            disposeMaterials = null;
        }
    }
}
