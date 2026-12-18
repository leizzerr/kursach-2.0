using System;
using System.Reflection;
using EvaVr.Player;
using UnityEngine;

public static class VrCockpitAudit
{
    public static void Run()
    {
        var world = new GameObject("VR seat audit");
        var cockpit = new GameObject("Cabin audit");
        try
        {
            world.transform.SetPositionAndRotation(new Vector3(3, 1, -8), Quaternion.Euler(0, 30, 0));
            var cameraObject = new GameObject("Pilot");
            cameraObject.transform.SetParent(world.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 5, .3f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.cullingMask = (1 << 0) | (1 << 29);
            var part = new GameObject("Cabin part");
            part.transform.SetParent(cockpit.transform, false);

            var renderer = cockpit.AddComponent<CockpitRenderLayer>();
            renderer.Initialize(camera, useStereoWorld: true);
            renderer.SetVisible(true);
            if (world.GetComponentsInChildren<Camera>().Length != 1
                || camera.cullingMask != ((1 << 0) | (1 << 30))
                || part.layer != 30)
                throw new Exception("XR cabin rendering must use one camera and exclude exterior parts");

            var type = typeof(CockpitInterior).Assembly.GetType("EvaVr.Player.XrSeatedView");
            var tracking = cameraObject.AddComponent(type);
            const BindingFlags Methods = BindingFlags.Instance | BindingFlags.NonPublic;
            type.GetMethod("CaptureSeat", Methods).Invoke(tracking, null);
            var apply = type.GetMethod("ApplyTrackingPose", Methods);
            var readSeat = type.GetMethod("GetRestPose", Methods);
            Vector3 seat = camera.transform.position;
            var firstPose = new Pose(new Vector3(.35f, 1.65f, -.6f), Quaternion.Euler(0, 72, 0));
            apply.Invoke(tracking, new object[] { firstPose });
            Check(camera.transform.position, seat, "floor-level headset calibration");
            Check(camera.transform.localPosition, firstPose.position, "raw tracking-space pose");
            Check(camera.transform.forward, world.transform.forward, "seat yaw calibration");

            var moved = new Pose(firstPose.position + Vector3.up * .25f, firstPose.rotation);
            apply.Invoke(tracking, new object[] { moved });
            Check(camera.transform.position, seat + Vector3.up * .25f, "natural head movement");
            Check(((Pose)readSeat.Invoke(tracking, null)).position, seat, "seat stays attached to mech");

            type.GetField("centered", Methods).SetValue(tracking, false);
            apply.Invoke(tracking, new object[] { moved });
            Check(camera.transform.position, seat, "manual seat recenter");
            Debug.Log("VR COCKPIT AUDIT PASSED: camera masks, seated alignment, head motion, and recenter");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cockpit);
            UnityEngine.Object.DestroyImmediate(world);
        }
    }

    private static void Check(Vector3 actual, Vector3 expected, string description)
    {
        if (Vector3.Distance(actual, expected) > .001f)
            throw new Exception($"{description}: expected {expected}, got {actual}");
    }
}
