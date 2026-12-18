using System;
using UnityEngine;

namespace EvaVr.Combat
{
    /// <summary>Shared anatomical pivots for combat and the cinematic poses.</summary>
    internal sealed class AngelRig
    {
        internal const string ArmName = "Angel_ArmPivot_";
        internal const string ElbowName = "Angel_ElbowPivot_";
        internal const string WristName = "Angel_WristPivot_";
        internal const string HipName = "Angel_LegPivot_";
        internal const string KneeName = "Angel_KneePivot_";
        internal const string AnkleName = "Angel_AnklePivot_";

        internal static Vector3 Palm(int side) => new Vector3(side * 2.29f, 2.82f, -.26f);
        private static Vector3 Shoulder(int side) => new Vector3(side * 1.4f, 6.8f, 0f);
        private static Vector3 ElbowPoint(int side) => new Vector3(side * 1.9f, 5.15f, -.03f);
        internal const float HipHeight = 4.2f;
        private static Vector3 HipPoint(int side) => new Vector3(side * .55f, HipHeight, 0f);
        private static Vector3 KneePoint(int side) => new Vector3(side * 1.08f, 2.55f, -.20f);
        private static Vector3 AnklePoint(int side) => new Vector3(side * .83f, .39f, .025f);

        internal readonly Transform Arm, Elbow, Wrist, Hip, Knee, Ankle;
        private readonly Transform shoulderCover, patella;

        internal AngelRig(Transform root, Renderer[] meshes, int side)
        {
            Vector3 shoulder = Shoulder(side), elbow = ElbowPoint(side);
            Vector3 hip = HipPoint(side), knee = KneePoint(side);
            Arm = Pivot(root, ArmName + side, shoulder);
            Elbow = Pivot(Arm, ElbowName + side, elbow - shoulder);
            Wrist = Pivot(Elbow, WristName + side, Palm(side) - elbow);
            Hip = Pivot(root, HipName + side, hip);
            Knee = Pivot(Hip, KneeName + side, knee - hip);
            Ankle = Pivot(Knee, AnkleName + side, AnklePoint(side) - knee);
            shoulderCover = Pivot(root, "Angel_ShoulderCover_" + side, shoulder);
            patella = Pivot(Hip, "Angel_Patella_" + side, knee - hip);

            foreach (var mesh in meshes)
            {
                if (root.InverseTransformPoint(mesh.bounds.center).x * side <= 0f) continue;
                Transform attachment = Attachment(mesh.name);
                if (attachment != null) mesh.transform.SetParent(attachment, true);
            }
        }

        private Transform Attachment(string name)
        {
            // Plate shells, soft joint sleeves, and the following segment use separate owners.
            if (Starts(name, "Shoulder_FlexSleeve")) return Arm;
            if (Starts(name, "Shoulder_")) return shoulderCover;
            if (Starts(name, "UpperArm") || Starts(name, "Elbow_")) return Arm;
            if (Starts(name, "Forearm") || Starts(name, "Wrist_")) return Elbow;
            if (Starts(name, "Hand") || Starts(name, "Long_Claw") || Starts(name, "Thumb")
                || Starts(name, "Finger_") || Starts(name, "Claw_Knuckle")) return Wrist;
            if (Starts(name, "Thigh") || Starts(name, "Hip_")) return Hip;
            if (Starts(name, "Knee_")) return patella;
            if (Starts(name, "Shin") || Starts(name, "Ankle_")) return Knee;
            if (Starts(name, "Foot") || Starts(name, "Toe_") || Starts(name, "Heel_")) return Ankle;
            return null;
        }

        internal void SetWalk(float stride, float blend)
        {
            Hip.localRotation = Quaternion.Slerp(Hip.localRotation, Quaternion.Euler(12f * stride, 0f, 0f), blend);
            float bend = Mathf.Max(0f, stride);
            Knee.localRotation = Quaternion.Slerp(Knee.localRotation, Quaternion.Euler(-19f * bend, 0f, 0f), blend);
            Ankle.localRotation = Quaternion.Slerp(Ankle.localRotation, Quaternion.Euler(-5f * stride + 8f * bend, 0f, 0f), blend);
        }

        internal void PlantForGroundStrike(float weight, float bodyPitch)
        {
            float thigh = 54f;
            float knee = -106f;
            Hip.localRotation = Quaternion.Slerp(Hip.localRotation, Quaternion.Euler(thigh - bodyPitch, 0f, 0f), weight);
            Knee.localRotation = Quaternion.Slerp(Knee.localRotation, Quaternion.Euler(knee, 0f, 0f), weight);
            Ankle.localRotation = Quaternion.Slerp(Ankle.localRotation, Quaternion.Euler(-thigh - knee, 0f, 0f), weight);
        }

        internal float LowestSole => Mathf.Min(Ankle.TransformPoint(0f, -.295f, .22f).y,
            Ankle.TransformPoint(0f, -.269f, -.866f).y);

        internal void SyncCovers()
        {
            // The scapular shell slides with the shoulder without following the full weapon swing.
            Vector3 reach = Arm.localRotation * Vector3.down;
            shoulderCover.localRotation = Quaternion.Euler(-18f * reach.z, 0f, 15f * reach.x);
            patella.localRotation = Quaternion.Slerp(Quaternion.identity, Knee.localRotation, .42f);
        }

        private static Transform Pivot(Transform parent, string name, Vector3 position)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = position;
            return pivot;
        }

        private static bool Starts(string name, string prefix) => name.StartsWith(prefix, StringComparison.Ordinal);
    }
}
