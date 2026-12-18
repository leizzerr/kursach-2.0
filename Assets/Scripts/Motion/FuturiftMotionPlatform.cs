using System;
using EvaVr.Combat;
using Futurift;
using Futurift.DataSenders;
using Futurift.Options;
using UnityEngine;
using UnityEngine.XR;

namespace EvaVr.Motion
{
    /// <summary>Feeds the course-supplied Futurift controller through the local controller-emulator.</summary>
    public sealed class FuturiftMotionPlatform : MonoBehaviour, IMotionPlatform
    {
        private FutuRiftController controller;
        private string currentStatus;
        private bool startFailed;

        private void Report(string status)
        {
            if (currentStatus == status) return;
            currentStatus = status;
            Debug.Log("[Futurift] " + status);
        }
        internal static bool Requested =>
            (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor)
            && Array.IndexOf(Environment.GetCommandLineArgs(), "-futurift") >= 0;

        public Vector2 PitchRange => new Vector2(-15f, 21f);
        public Vector2 RollRange => new Vector2(-18f, 18f);
        internal bool CanMove => BlockReason() == null;

        private static string BlockReason()
        {
            if (!Application.isFocused) return "Waiting for game window focus.";
            if (!XRSettings.isDeviceActive) return "Waiting for OpenXR headset.";
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            bool tracking = head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked)
                ? tracked
                : head.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state)
                    && (state & InputTrackingState.Rotation) != 0;
            if (!tracking) return "Waiting for headset tracking.";
            if (BattleFlow.Instance == null || !BattleFlow.AllowsCombat)
                return "Neutral output. Waiting for combat.";
            return null;
        }

        private void OnEnable()
        {
            if (!Requested || controller != null) return;
            startFailed = false;
            try
            {
                controller = new FutuRiftController(new UdpPortSender(new UdpOptions { ip = "127.0.0.1", port = 6065 }));
                controller.Start();
                Debug.Log("[Futurift] UDP sender started at 127.0.0.1:6065. Receiver status is managed by the controller application.");
            }
            catch (Exception exception)
            {
                controller = null;
                startFailed = true;
                Debug.LogError("[Futurift] UDP sender failed: " + exception.Message);
            }
        }

        private void Update()
        {
            if (controller != null && !CanMove) SetTilt(0f, 0f);
        }

        public void SetTilt(float pitchDegrees, float rollDegrees)
        {
            if (controller == null || startFailed) return;

            string reason = BlockReason();
            Report(reason ?? "Combat active. Sending tilt.");
            bool active = reason == null;
            controller.Pitch = active && float.IsFinite(pitchDegrees)
                ? Mathf.Clamp(pitchDegrees, PitchRange.x, PitchRange.y) : 0f;
            controller.Roll = active && float.IsFinite(rollDegrees)
                ? Mathf.Clamp(rollDegrees, RollRange.x, RollRange.y) : 0f;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && controller != null)
                controller.Pitch = controller.Roll = 0f;
        }

        private void OnDisable()
        {
            if (controller == null) return;
            controller.Pitch = controller.Roll = 0f;
            controller.Stop();
            controller = null;
        }
    }
}
