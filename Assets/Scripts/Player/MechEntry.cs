using System.Collections;
using UnityEngine;
using EvaVr.Combat;

namespace EvaVr.Player
{
    internal static class MechEntry
    {
        internal const float StartZ = -35.4f;
        internal static readonly Vector3 SpearMount = new Vector3(.76f, 4.82f, -.95f);
        internal static readonly Quaternion SpearMountRotation = Quaternion.Euler(9f, 0f, -17f);
        private const float ExitTime = 7.25f; // Timing of the authored hand poses.
        private const float ExitDuration = 5.15f;
        private const float GrabTime = 8.30f;
        private const float DrawTime = 10.10f;
        private const float ApproachTime = 13.8f;
        private const float AlleyExitZ = -28.5f;
        private const float BattleStartZ = -11.5f;
        private static readonly Vector3 LeftFacade = new Vector3(-2.86f, 4.75f, -33.35f);
        private static readonly Vector3 RightFacade = new Vector3(2.86f, 5.34f, -31.85f);
        private static readonly float[] StepTimes = { 1.25f, 2.8f, 4.28f, 5.43f, 6.7f, 10.48f, 11.31f, 12.14f, 12.97f };

        public static IEnumerator Play(Rigidbody body, Transform view, Transform right, Transform left, Transform spear, System.Func<bool> skipRequested)
        {
            Vector3 rightHome = right.localPosition;
            Quaternion rightRotation = right.localRotation;
            Vector3 leftHome = left.localPosition;
            Quaternion leftRotation = left.localRotation;
            Transform spearGrip = spear.parent;
            Vector3 spearOffset = spear.localPosition;
            Quaternion spearRotation = spear.localRotation;
            Vector3 spearScale = spear.localScale;
            Quaternion viewRotation = view.localRotation;
            bool gravity = body.useGravity;
            float floorHeight = body.position.y;
            Transform leftPivot = left.parent;
            bool leftWasActive = leftPivot.gameObject.activeSelf;

            body.useGravity = false;
            body.linearVelocity = Vector3.zero;
            leftPivot.gameObject.SetActive(true);
            spear.SetParent(body.transform, true);
            spear.SetLocalPositionAndRotation(SpearMount, SpearMountRotation);
            bool holding = false;
            int nextStep = 0;
            const float finishTime = ExitDuration + ApproachTime - ExitTime;
            try
            {
                for (float elapsed = 0f; elapsed < finishTime && !skipRequested(); elapsed += Time.unscaledDeltaTime)
                {
                    float t = elapsed < ExitDuration
                        ? elapsed * ExitTime / ExitDuration
                        : elapsed + ExitTime - ExitDuration;
                    // Cross the tight part of the alley slowly while the palms are planted.
                    float alleyZ = t < 5.05f
                        ? Mathf.Lerp(StartZ, -33.3f, Ease(t, .85f, 5.05f))
                        : Mathf.Lerp(-33.3f, AlleyExitZ, Ease(t, 5.05f, ExitTime));
                    float approach = Ease(t, DrawTime, ApproachTime);
                    float stride = Mathf.Sin(t * 7.1f) * (Ease(t, .85f, 1.3f) * (1f - Ease(t, 6.50f, ExitTime))
                        + Ease(t, DrawTime, DrawTime + .4f) * (1f - Ease(t, ApproachTime - .55f, ApproachTime)));
                    float z = alleyZ + (BattleStartZ - AlleyExitZ) * approach;
                    float leftBrace = BraceWeight(t, 1.35f, 3.95f);
                    float rightBrace = BraceWeight(t, 3.35f, 5.35f);
                    float weightShift = .20f * (rightBrace - leftBrace);
                    var position = new Vector3(.15f * stride + weightShift, floorHeight, z);
                    body.position = position;
                    body.transform.position = position;
                    float raiseHands = Ease(t, .13f, 1.35f);
                    float stepBob = .65f * stride;
                    view.localRotation = viewRotation * Quaternion.Euler(
                        7f * Ease(t, 0f, .85f) * (1f - Ease(t, 5.95f, ExitTime))
                        - 6f * Mathf.Sin(Ease(t, ExitTime, DrawTime) * Mathf.PI) + .4f * stride,
                        43f * (rightBrace - leftBrace), stepBob + 1.3f * (leftBrace - rightBrace));
                    if (nextStep < StepTimes.Length && t >= StepTimes[nextStep])
                    {
                        CombatAudio.PlayFootstep(.15f);
                        nextStep++;
                    }

                    Vector3 rightRest = right.parent.TransformPoint(rightHome);
                    Quaternion rightRestRotation = right.parent.rotation * rightRotation;
                    Vector3 leftRest = view.TransformPoint(new Vector3(-.73f, -.76f, 1.45f))
                        - view.up * (1.3f * (1f - raiseHands));
                    float withdrawLeft = Ease(t, 6.05f, ExitTime);
                    left.SetPositionAndRotation(
                        Vector3.Lerp(Vector3.Lerp(leftRest, LeftFacade, leftBrace), view.TransformPoint(new Vector3(-.6f, -1.7f, .6f)), withdrawLeft),
                        Quaternion.Slerp(view.rotation, Quaternion.Euler(0f, -85f, -12f), leftBrace));

                    if (t < ExitTime)
                    {
                        float lowerRight = 1f - Ease(t, 6.4f, ExitTime);
                        Vector3 idle = rightRest - view.up * (.56f * lowerRight + 1.3f * (1f - raiseHands));
                        right.SetPositionAndRotation(Vector3.Lerp(idle, RightFacade, rightBrace),
                            Quaternion.Slerp(rightRestRotation, Quaternion.Euler(0f, 85f, 12f), rightBrace));
                    }
                    else
                    {
                        Quaternion grabRotation = body.rotation * Quaternion.Euler(-46f, 0f, -17f);
                        Vector3 shoulder = body.transform.TransformPoint(SpearMount);
                        Vector3 grab = shoulder - grabRotation * spearOffset;
                        if (t < GrabTime)
                        {
                            float reach = Ease(t, ExitTime, GrabTime);
                            right.SetPositionAndRotation(Arc(rightRest, grab, reach, .56f),
                                Quaternion.Slerp(rightRestRotation, grabRotation, reach));
                        }
                        else
                        {
                            if (!holding)
                            {
                                spear.SetParent(spearGrip, false);
                                spear.localPosition = spearOffset;
                                spear.localRotation = spearRotation;
                                spear.localScale = spearScale;
                                holding = true;
                                CombatAudio.Play(CombatAudio.Cue.Swing);
                            }
                            float draw = Ease(t, GrabTime, DrawTime);
                            right.SetPositionAndRotation(Arc(grab, rightRest, draw, 1.05f),
                                Quaternion.Slerp(grabRotation, rightRestRotation, draw));
                        }
                    }
                    yield return null;
                }
                PlaceAtBattleStart(body);
            }
            finally
            {
                if (spear != null && spearGrip != null)
                {
                    spear.SetParent(spearGrip, false);
                    spear.localPosition = spearOffset;
                    spear.localRotation = spearRotation;
                    spear.localScale = spearScale;
                }
                if (right != null) right.SetLocalPositionAndRotation(rightHome, rightRotation);
                if (left != null) left.SetLocalPositionAndRotation(leftHome, leftRotation);
                if (leftPivot != null) leftPivot.gameObject.SetActive(leftWasActive);
                if (view != null) view.localRotation = viewRotation;
                if (body != null) body.useGravity = gravity;
            }
        }

        internal static void PlaceAtBattleStart(Rigidbody body)
        {
            var position = new Vector3(0f, body.position.y, BattleStartZ);
            body.position = position;
            body.transform.position = position;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        private static float Ease(float t, float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        private static float BraceWeight(float t, float from, float to) =>
            Ease(t, from, from + .55f) * (1f - Ease(t, to - .52f, to));

        private static Vector3 Arc(Vector3 a, Vector3 b, float t, float lift) =>
            Vector3.Lerp(a, b, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * lift);
    }
}
