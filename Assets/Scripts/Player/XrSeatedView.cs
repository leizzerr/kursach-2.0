using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace EvaVr.Player
{
    /// <summary>Aligns OpenXR tracking space with the neutral pilot seat.</summary>
    [RequireComponent(typeof(Camera))]
    internal sealed class XrSeatedView : MonoBehaviour
    {
        private Vector3 restPosition;
        private Quaternion restRotation;
        private Transform trackingOrigin;
        private Camera pilotCamera;
        private bool centered;
        private bool reportEyeAlignment;
        private bool isMechCamera;

        private void Awake()
        {
            CaptureSeat();
            pilotCamera = GetComponent<Camera>();
            isMechCamera = GetComponentInParent<MechLocomotion>() != null;
        }

        private void CaptureSeat()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
        }

        private void OnEnable()
        {
            Application.onBeforeRender += UpdateView;
            Camera.onPreRender += ReportEyeAlignment;
            RenderPipelineManager.beginCameraRendering += ReportScriptableEyeAlignment;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= UpdateView;
            Camera.onPreRender -= ReportEyeAlignment;
            RenderPipelineManager.beginCameraRendering -= ReportScriptableEyeAlignment;
        }

        private void Update()
        {
            if (isMechCamera && Keyboard.current?.f8Key.wasPressedThisFrame == true) centered = false;
            UpdateView();
        }

        private void UpdateView()
        {
            if (!XRSettings.isDeviceActive || !TryHeadPose(out Pose head)) return;
            ApplyTrackingPose(head);
        }

        private void ApplyTrackingPose(Pose head)
        {
            if (trackingOrigin == null)
            {
                trackingOrigin = new GameObject("Pilot XR Tracking Origin").transform;
                trackingOrigin.SetParent(transform.parent, false);
                transform.SetParent(trackingOrigin, false);
            }
            if (!centered)
            {
                Vector3 forward = Vector3.ProjectOnPlane(head.rotation * Vector3.forward, Vector3.up);
                Quaternion heading = forward.sqrMagnitude > .001f
                    ? Quaternion.LookRotation(forward) : Quaternion.identity;
                Quaternion originRotation = restRotation * Quaternion.Inverse(heading);
                trackingOrigin.SetLocalPositionAndRotation(restPosition - originRotation * head.position, originRotation);
                centered = true;
                reportEyeAlignment = isMechCamera;
                if (isMechCamera)
                    Debug.Log($"[Cockpit XR] Seat local={restPosition:F3}, headset origin pose={head.position:F3}");
            }

            // The camera carries the raw tracking-space pose, as with a Tracked Pose Driver.
            // World-space offsets belong to its parent, where both eyes and hands inherit them.
            transform.SetLocalPositionAndRotation(head.position, head.rotation);
        }

        internal Transform SeatMount => trackingOrigin != null ? trackingOrigin : transform;

        internal Pose GetRestPose()
        {
            var parent = trackingOrigin != null ? trackingOrigin.parent : transform.parent;
            return parent == null
                ? new Pose(restPosition, restRotation)
                : new Pose(parent.TransformPoint(restPosition), parent.rotation * restRotation);
        }

        internal bool TryGetHandPose(XRNode hand, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!centered || trackingOrigin == null ||
                !new QuestControllerInput(hand).TryPose(out var handPosition, out var handRotation)) return false;
            position = trackingOrigin.TransformPoint(handPosition);
            rotation = trackingOrigin.rotation * handRotation;
            return true;
        }

        private void ReportScriptableEyeAlignment(ScriptableRenderContext context, Camera camera)
            => ReportEyeAlignment(camera);

        private void ReportEyeAlignment(Camera camera)
        {
            if (!reportEyeAlignment || camera != pilotCamera || !camera.stereoEnabled) return;
            reportEyeAlignment = false;
            Vector3 left = camera.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse.GetColumn(3);
            Vector3 right = camera.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse.GetColumn(3);
            Debug.Log($"[Cockpit XR] Seat={GetRestPose().position:F3}, camera={transform.position:F3}, stereo midpoint={(left + right) * .5f:F3}");
        }

        private static bool TryHeadPose(out Pose pose)
        {
            pose = default;
            var device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return false;
            if (device.TryGetFeatureValue(CommonUsages.centerEyePosition, out var position)
                && device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out var rotation))
            {
                pose = new Pose(position, rotation);
                return true;
            }
            if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out position)
                || !device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation)) return false;
            pose = new Pose(position, rotation);
            return true;
        }
    }
}
