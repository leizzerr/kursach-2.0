using UnityEngine;
using EvaVr.Fx;
using EvaVr.Haptics;
using EvaVr.Motion;

namespace EvaVr.Combat
{
    /// <summary>
    /// Player mech's health and AT-field block. Routes every hit to a distinct haptic pattern
    /// and pod kick so the player can feel "blocked" vs "hit" without looking at a health bar.
    /// </summary>
    public class MechHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] private float maxHealth = 300f;
        [SerializeField] private MonoBehaviour hapticFeedbackBehaviour; // implements IHapticFeedback
        [SerializeField] private MechMotionController motionController;
        [SerializeField] private AudioSource audioSource;

        public bool AtFieldActive { get; set; }
        public float CurrentHealth { get; private set; }
        public float MaxHealth => maxHealth;

        private IHapticFeedback _haptics;

        private void Awake()
        {
            CurrentHealth = maxHealth;
            _haptics = hapticFeedbackBehaviour as IHapticFeedback;
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
        {
            bool wasBlocked = AtFieldActive;
            float applied = wasBlocked ? amount * 0.15f : amount;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - applied);

            string hapticEvent = wasBlocked ? HapticEvents.AtFieldBlock
                : (hitPoint.y > transform.position.y ? HapticEvents.HitHead : HapticEvents.HitChest);
            _haptics?.Play(hapticEvent);

            float kick = wasBlocked ? applied * 0.3f : applied;
            motionController?.AddImpactKick(-kick * 0.05f, Random.Range(-1f, 1f) * kick * 0.05f);

            CombatFx.SpawnHitFlash(hitPoint, wasBlocked ? Color.cyan : Color.red, 0.08f);
            CombatFx.PlayTone(audioSource, wasBlocked ? 500f : 150f, wasBlocked ? 0.08f : 0.2f);
        }
    }
}
