using UnityEngine;

namespace EvaVr.Combat
{
    /// <summary>A spear strike on the exposed core takes a larger share of the Angel's health.</summary>
    public class AngelCore : MonoBehaviour, IDamageable
    {
        [SerializeField] private float coreHealth = 360f;
        [SerializeField] private AngelController owner;

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
        {
            if (owner != null) owner.TakeCoreDamage(amount, coreHealth, hitPoint, hitNormal);
        }
    }
}
