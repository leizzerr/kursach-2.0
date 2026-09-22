using UnityEngine;
using EvaVr.Haptics;
using EvaVr.Motion;

namespace EvaVr.Player
{
    /// <summary>
    /// Forward/strafe locomotion (pedals on the 2-DOF rig, or WASD in editor) with a
    /// footstep beat tied to distance travelled — each "step" fires a haptic pulse and a
    /// pod kick so walking has weight instead of gliding.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MechLocomotion : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 3f;
        [SerializeField] private float strideLength = 2f;
        [SerializeField] private MonoBehaviour hapticFeedbackBehaviour; // implements IHapticFeedback
        [SerializeField] private MechMotionController motionController;

        private Rigidbody _body;
        private float _distanceSinceStep;

        private void Awake() => _body = GetComponent<Rigidbody>();

        private void FixedUpdate()
        {
            Vector2 input = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
            Vector3 move = (transform.forward * input.y + transform.right * input.x) * moveSpeed;
            _body.linearVelocity = move; // not MovePosition: MechMotionController reads velocity deltas as accel

            _distanceSinceStep += move.magnitude * Time.fixedDeltaTime;
            if (_distanceSinceStep >= strideLength)
            {
                _distanceSinceStep = 0f;
                (hapticFeedbackBehaviour as IHapticFeedback)?.Play(HapticEvents.Footstep);
                motionController?.AddImpactKick(1f, 0f);
            }
        }
    }
}
