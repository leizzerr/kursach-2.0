using UnityEngine;
using EvaVr.Combat;
using EvaVr.Fx;
using EvaVr.Haptics;
using EvaVr.Motion;

namespace EvaVr.Player
{
    /// <summary>
    /// Melee weapon tracked 1:1 to a VR controller (progressive knife). Put this on a
    /// trigger collider at the blade tip; damage only applies while swinging fast enough
    /// so resting the blade against an Angel doesn't tick damage every frame.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class MechWeapon : MonoBehaviour
    {
        [SerializeField] private float damage = 40f;
        [SerializeField] private float minSwingSpeed = 1.5f;
        [SerializeField] private MonoBehaviour hapticFeedbackBehaviour; // implements IHapticFeedback
        [SerializeField] private MechMotionController motionController;
        [SerializeField] private AudioSource audioSource;

        private Vector3 _lastPosition;
        private float _currentSpeed;

        private void FixedUpdate()
        {
            _currentSpeed = (transform.position - _lastPosition).magnitude / Time.fixedDeltaTime;
            _lastPosition = transform.position;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_currentSpeed < minSwingSpeed) return;

            var target = other.GetComponentInParent<IDamageable>();
            if (target == null) return;

            target.TakeDamage(damage, transform.position, transform.forward);
            (hapticFeedbackBehaviour as IHapticFeedback)?.Play(HapticEvents.WeaponRecoilHands);
            motionController?.AddImpactKick(-1.5f, 0f);

            CombatFx.SpawnHitFlash(transform.position, Color.white);
            CombatFx.PlayTone(audioSource, 900f, 0.06f);
        }
    }
}
