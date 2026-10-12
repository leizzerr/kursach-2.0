using UnityEngine;
using UnityEngine.Events;
using EvaVr.Fx;

namespace EvaVr.Combat
{
    /// <summary>
    /// Boss shell: body soaks hits for a token amount, the core (a child AngelCore) is the
    /// real weak point. Simple telegraphed-attack loop so the player has a window to block
    /// (raise weapon) or dodge (lean the pod) before the hit lands.
    /// </summary>
    public class AngelController : MonoBehaviour, IDamageable
    {
        public enum State { Idle, Telegraph, Attack, Cooldown, Dead }

        [SerializeField] private float bodyHealth = 500f;
        [SerializeField] private float telegraphDuration = 1.2f;
        [SerializeField] private float cooldownDuration = 2f;
        [SerializeField] private float attackDamage = 60f;
        [SerializeField] private MonoBehaviour targetBehaviour; // implements IDamageable; the Mech to hit on attack
        [SerializeField] private AudioSource audioSource;

        public UnityEvent OnAttackTelegraphed;
        public UnityEvent OnAttackLaunched;
        public UnityEvent OnCoreExposed;
        public UnityEvent OnDeath;

        public State CurrentState { get; private set; } = State.Idle;

        private float _stateTimer;

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
        {
            if (CurrentState == State.Dead) return;
            bodyHealth -= amount;
            if (bodyHealth <= 0f) Die();
        }

        private void Update()
        {
            if (CurrentState == State.Dead) return;

            _stateTimer -= Time.deltaTime;
            if (_stateTimer > 0f) return;

            switch (CurrentState)
            {
                case State.Idle:
                    CurrentState = State.Telegraph;
                    _stateTimer = telegraphDuration;
                    OnAttackTelegraphed?.Invoke();
                    break;
                case State.Telegraph:
                    CurrentState = State.Attack;
                    _stateTimer = 0.3f;
                    OnAttackLaunched?.Invoke();
                    ResolveAttack();
                    break;
                case State.Attack:
                    CurrentState = State.Cooldown;
                    _stateTimer = cooldownDuration;
                    break;
                case State.Cooldown:
                    CurrentState = State.Idle;
                    _stateTimer = 0f;
                    break;
            }
        }

        private void Die()
        {
            CurrentState = State.Dead;
            CombatFx.SpawnHitFlash(transform.position, Color.yellow, 0.4f);
            CombatFx.PlayTone(audioSource, 80f, 0.6f);
            OnDeath?.Invoke();
        }

        private void ResolveAttack()
        {
            if (targetBehaviour is not IDamageable target) return;

            Vector3 hitPoint = targetBehaviour.transform.position + Vector3.up * 0.5f;
            Vector3 hitNormal = (targetBehaviour.transform.position - transform.position).normalized;
            target.TakeDamage(attackDamage, hitPoint, hitNormal);
        }
    }
}
