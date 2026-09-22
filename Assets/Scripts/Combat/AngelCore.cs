using UnityEngine;

namespace EvaVr.Combat
{
    /// <summary>Child collider on an Angel — the actual one-shot-able weak point (S2 organ analog).</summary>
    public class AngelCore : MonoBehaviour, IDamageable
    {
        [SerializeField] private float coreHealth = 80f;
        [SerializeField] private AngelController owner;

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
        {
            coreHealth -= amount;
            if (coreHealth <= 0f && owner != null)
                owner.TakeDamage(float.MaxValue, hitPoint, hitNormal);
        }
    }
}
