using UnityEngine;

namespace EvaVr.Motion
{
    /// <summary>
    /// Drives the motion rig from the mech's physics, per the course's own checklist for what
    /// capsule movement should depend on: linear acceleration, angular velocity, surface
    /// roughness/collisions. World position/orientation is intentionally ignored — we're not
    /// simulating absolute attitude, just inertial feedback.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MechMotionController : MonoBehaviour
    {
        [Header("Platform")]
        [SerializeField] private MonoBehaviour motionPlatformBehaviour; // must implement IMotionPlatform
        [SerializeField] private float accelToPitchDegrees = 2.5f;
        [SerializeField] private float angularVelToRollDegrees = 4f;
        [SerializeField] private float smoothing = 8f;

        [Header("Impact kick")]
        [SerializeField] private float kickDecay = 6f;

        private IMotionPlatform _platform;
        private Rigidbody _body;
        private Vector3 _lastVelocity;
        private float _pitch, _roll;
        private float _kickPitch, _kickRoll;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _platform = FuturiftMotionPlatform.Requested
                ? gameObject.AddComponent<FuturiftMotionPlatform>()
                : motionPlatformBehaviour as IMotionPlatform;
            if (_platform == null)
                Debug.LogError($"{name}: assigned motionPlatformBehaviour does not implement IMotionPlatform.");
        }

        /// <summary>Call on hits, weapon fire, footsteps — anything that should jolt the pod.</summary>
        public void AddImpactKick(float pitchDegrees, float rollDegrees)
        {
            _kickPitch += pitchDegrees;
            _kickRoll += rollDegrees;
        }

        private void FixedUpdate()
        {
            if (_platform == null) return;

            Vector3 worldAccel = (_body.linearVelocity - _lastVelocity) / Time.fixedDeltaTime;
            _lastVelocity = _body.linearVelocity;
            Vector3 localAccel = transform.InverseTransformDirection(worldAccel);
            Vector3 localAngularVel = transform.InverseTransformDirection(_body.angularVelocity);

            float targetPitch = -localAccel.z * accelToPitchDegrees;
            float targetRoll = localAccel.x * accelToPitchDegrees + localAngularVel.y * angularVelToRollDegrees;

            _pitch = Mathf.Lerp(_pitch, targetPitch, smoothing * Time.fixedDeltaTime);
            _roll = Mathf.Lerp(_roll, targetRoll, smoothing * Time.fixedDeltaTime);

            _kickPitch = Mathf.Lerp(_kickPitch, 0f, kickDecay * Time.fixedDeltaTime);
            _kickRoll = Mathf.Lerp(_kickRoll, 0f, kickDecay * Time.fixedDeltaTime);

            _platform.SetTilt(_pitch + _kickPitch, _roll + _kickRoll);
        }

        private void OnCollisionEnter(Collision collision)
        {
            float magnitude = Mathf.Clamp(collision.relativeVelocity.magnitude, 0f, 10f);
            AddImpactKick(-magnitude, Random.Range(-1f, 1f) * magnitude * 0.5f);
        }
    }
}
