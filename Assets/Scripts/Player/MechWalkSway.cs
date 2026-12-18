using UnityEngine;
using UnityEngine.XR;
using EvaVr.Combat;

namespace EvaVr.Player
{
    /// <summary>Desktop cockpit suspension: affects presentation, never the physics body or headset pose.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class MechWalkSway : MonoBehaviour
    {
        [SerializeField] private float stepLength = 2.4f;
        [SerializeField] private float verticalTravel = 0.10f;
        [SerializeField] private float lateralTravel = 0.065f;
        [SerializeField] private float rollDegrees = 1.15f;
        [SerializeField] private float response = 5f;
        private Transform rig;
        private MechHealth health;
        private Vector3 previousPosition;
        private Vector3 smoothedVelocity;
        private float phase, weight;
        private MechLocomotion locomotion;
        private float impactAge = 10f, impactStrength;
        private int footSide = 1;
        private Vector3 previousVelocity;
        private Vector3 smoothedAcceleration;
        private Vector3 suspensionPosition;
        private Quaternion suspensionRotation = Quaternion.identity;
        private float spearDischargeTime = float.NegativeInfinity;

        internal void NotifySpearDischarge()
        {
            if (rig == null || XRSettings.isDeviceActive) return;
            spearDischargeTime = Time.time;
            ApplyRecoil();
        }

        private float hullHitTime = float.NegativeInfinity;
        private Vector3 hullHitDirection;
        private float hullHitStrength;

        internal void NotifyHullHit(Vector3 direction, bool heavy)
        {
            if (rig == null || XRSettings.isDeviceActive) return;
            Vector3 local = transform.InverseTransformDirection(direction);
            local.y = 0f;
            hullHitDirection = local.sqrMagnitude > .001f ? local.normalized : Vector3.back;
            hullHitStrength = heavy ? 1f : .65f;
            hullHitTime = Time.time;
            ApplyRecoil();
        }

        private void ApplyRecoil()
        {
            Vector3 offset = Vector3.zero;
            Vector3 angles = Vector3.zero;
            float age = Time.time - spearDischargeTime;
            if (age < .55f)
            {
                float kick = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .26f));
                float bounce = Mathf.Sin(age * 28f) * Mathf.Exp(-age * 10f);
                float rattle = Mathf.Sin(age * 62f) * Mathf.Exp(-age * 17f);
                offset = new Vector3(.025f * rattle, -.12f * kick - .055f * bounce, -.30f * kick + .08f * bounce);
                angles = new Vector3(-4.6f * kick + 1.3f * bounce, 0f, .75f * rattle);
            }

            age = Time.time - hullHitTime;
            if (age < .61f)
            {
                float push = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .28f));
                float rebound = Mathf.Sin(age * 31f) * Mathf.Exp(-age * 11f);
                float impulse = hullHitStrength * (push - .25f * rebound);
                offset += hullHitDirection * (.32f * impulse) - Vector3.up * (.09f * impulse);
                angles += new Vector3(5.4f * hullHitDirection.z, 0f, -4.5f * hullHitDirection.x) * impulse;
                angles.z += hullHitStrength * Mathf.Sin(age * 61f) * Mathf.Exp(-age * 15f) * 1.4f;
            }
            float defeatAge = BattleFlow.Instance?.DefeatAge ?? float.NegativeInfinity;
            if (defeatAge >= 0f && health != null && health.IsDead)
            {
                Vector3 incoming = transform.InverseTransformDirection(health.FatalHitDirection);
                float lean = Mathf.Abs(incoming.x) < .15f ? 1f : Mathf.Sign(incoming.x);
                float buckle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .98f, defeatAge));
                float bounceAge = Mathf.Max(0f, defeatAge - .88f);
                float bounce = Mathf.Sin(bounceAge * 25f) * Mathf.Exp(-bounceAge * 8.5f);
                offset += new Vector3(.26f * lean, -.98f, .15f) * buckle + Vector3.down * (.16f * bounce);
                angles += new Vector3(15f, 0f, -12f * lean) * buckle + new Vector3(3.1f, 0f, -2f * lean) * bounce;
            }
            rig.SetLocalPositionAndRotation(suspensionPosition + offset, suspensionRotation * Quaternion.Euler(angles));
        }

        public void NotifyFootstep(float strength, float running = 0f)
        {
            if (XRSettings.isDeviceActive) return;
            impactAge = 0f;
            impactStrength = Mathf.Lerp(0.55f, 1f, strength) * Mathf.Lerp(1f, 1.4f, running);
            footSide = -footSide;
        }

        private void Start()
        {
            health = GetComponent<MechHealth>();
            locomotion = GetComponent<MechLocomotion>();
            rig = new GameObject("Mech_VisualSuspension").transform;
            rig.SetParent(transform, false);
            var camera = GetComponentInChildren<Camera>();
            if (camera != null)
            {
                var seated = camera.GetComponent<XrSeatedView>();
                (seated != null ? seated.SeatMount : camera.transform).SetParent(rig, true);
            }
            previousPosition = transform.position;
            AttachInterior();
        }

        private void AttachInterior()
        {
            // These runtime objects may be created after this component's Start.
            var cockpit = transform.Find("Cockpit_Interior");
            if (cockpit != null) cockpit.SetParent(rig, true);
            var hands = transform.Find("Desktop_Hands_Anchor");
            if (hands != null) hands.SetParent(rig, true);
        }

        private void LateUpdate()
        {
            if (rig == null) return;
            AttachInterior();
            Vector3 displacement = transform.position - previousPosition;
            previousPosition = transform.position;
            displacement.y = 0f;
            bool allowed = BattleFlow.AllowsCombat && Application.isFocused
                && !XRSettings.isDeviceActive && (health == null || !health.IsDead);
            if (XRSettings.isDeviceActive)
            {
                suspensionPosition = Vector3.zero;
                suspensionRotation = Quaternion.identity;
                spearDischargeTime = hullHitTime = float.NegativeInfinity;
                rig.SetLocalPositionAndRotation(suspensionPosition, suspensionRotation);
                weight = 0f;
                smoothedVelocity = Vector3.zero;
                return;
            }
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            // Ignore discontinuities such as a respawn or editor repositioning.
            float distance = displacement.magnitude < 0.5f ? displacement.magnitude : 0f;
            float speed = distance / dt;
            float blend = 1f - Mathf.Exp(-response * dt);
            weight = Mathf.Lerp(weight, allowed ? Mathf.Clamp01(speed / 3f) : 0f, blend);
            float running = locomotion != null ? locomotion.SprintBlend : 0f;
            float gaitScale = Mathf.Lerp(1f, 1.35f, running);
            if (allowed) phase = locomotion != null
                ? locomotion.GaitPhase
                : phase + distance / Mathf.Max(0.1f, stepLength) * Mathf.PI;
            impactAge += dt;
            if (!allowed) impactStrength = 0f;
            Vector3 localVelocity = allowed ? transform.InverseTransformDirection(displacement / dt) : Vector3.zero;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, localVelocity, blend);
            Vector3 accel = (localVelocity - previousVelocity) / dt;
            previousVelocity = localVelocity;
            smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, Vector3.ClampMagnitude(accel, 8f), blend);
            float alternate = Mathf.Sin(phase);
            // Foot contact compresses the suspension, then rebounds and settles.
            float compression = impactStrength * Mathf.Sin(Mathf.Min(impactAge / 0.18f, 1f) * Mathf.PI)
                * Mathf.Exp(-impactAge * 4f);
            float rebound = impactStrength * Mathf.Sin(impactAge * 23f) * Mathf.Exp(-impactAge * 9f);
            float vibration = impactStrength * Mathf.Sin(impactAge * 64f) * Mathf.Exp(-impactAge * 19f);
            // One vertical compression per footfall, alternating lateral weight transfer.
            Vector3 offset = new Vector3(alternate * lateralTravel,
                -Mathf.Cos(phase * 2f) * verticalTravel, 0f) * weight * gaitScale;
            offset.y += -compression * 0.13f + rebound * 0.035f;
            offset.z += -compression * 0.025f;
            offset.x += vibration * 0.006f * footSide;
            float pitch = Mathf.Sin(phase * 2f) * 0.55f * weight
                + Mathf.Clamp(smoothedVelocity.z / 3f, -1f, 1f) * Mathf.Lerp(0.65f, 1.15f, running)
                + Mathf.Clamp(smoothedAcceleration.z / 6f, -1f, 1f) * 1.0f
                + compression * 1.4f - rebound * 0.5f;
            float roll = alternate * rollDegrees * weight * Mathf.Lerp(1f, 1.2f, running)
                - Mathf.Clamp(smoothedVelocity.x / 3f, -1f, 1f) * 1.15f
                + compression * footSide * 0.6f;
            suspensionPosition = Vector3.Lerp(suspensionPosition, offset, blend);
            suspensionRotation = Quaternion.Slerp(suspensionRotation, Quaternion.Euler(pitch, 0f, roll), blend);
            ApplyRecoil();
        }

        private void OnDisable()
        {
            if (rig == null) return;
            suspensionPosition = Vector3.zero;
            suspensionRotation = Quaternion.identity;
            spearDischargeTime = hullHitTime = float.NegativeInfinity;
            rig.SetLocalPositionAndRotation(suspensionPosition, suspensionRotation);
        }
    }
}
