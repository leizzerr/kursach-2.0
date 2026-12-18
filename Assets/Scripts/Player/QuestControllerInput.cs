using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace EvaVr.Player
{
    internal readonly struct QuestControllerInput
    {
        private readonly UnityEngine.XR.InputDevice device;
        private readonly XRController controller;

        public QuestControllerInput(XRNode hand)
        {
            device = InputDevices.GetDeviceAtXRNode(hand);
            controller = hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
        }

        public string Name => controller?.displayName ?? device.name ?? "unavailable";

        public Vector2 Stick
        {
            get
            {
                device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 native);
                var input = controller?.TryGetChildControl<Vector2Control>("thumbstick")?.ReadValue() ?? Vector2.zero;
                return input.sqrMagnitude > native.sqrMagnitude ? input : native;
            }
        }

        public bool Pressed(InputFeatureUsage<bool> usage, string control)
        {
            return (device.TryGetFeatureValue(usage, out bool pressed) && pressed)
                || controller?.TryGetChildControl<ButtonControl>(control)?.isPressed == true;
        }

        public bool Trigger => Pressed(CommonUsages.triggerButton, "triggerPressed")
            || (device.TryGetFeatureValue(CommonUsages.trigger, out float value) && value >= .68f)
            || (controller?.TryGetChildControl<AxisControl>("trigger")?.ReadValue() ?? 0f) >= .68f;

        public bool TryPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked
                && device.TryGetFeatureValue(CommonUsages.devicePosition, out position)
                && device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation))
                return true;

            if (controller == null || !controller.isTracked.isPressed) return false;
            position = controller.devicePosition.ReadValue();
            rotation = controller.deviceRotation.ReadValue();
            return true;
        }
    }
}
