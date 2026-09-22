using UnityEngine;
using EvaVr.Combat;

namespace EvaVr.Core
{
    /// <summary>Round flow for one Mech-vs-Angel encounter: watches for either side dying.</summary>
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private AngelController angel;
        [SerializeField] private MechHealth mechHealth;

        private bool _ended;

        private void Update()
        {
            if (_ended) return;

            if (angel.CurrentState == AngelController.State.Dead)
            {
                _ended = true;
                Debug.Log("[GameManager] Victory - Angel destroyed.");
            }
            else if (mechHealth.CurrentHealth <= 0f)
            {
                _ended = true;
                Debug.Log("[GameManager] Defeat - Mech destroyed.");
            }
        }
    }
}
