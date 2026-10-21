using UnityEngine;
using UnityEngine.SceneManagement;
using EvaVr.Combat;

namespace EvaVr.Core
{
    /// <summary>
    /// Round flow for one Mech-vs-Angel encounter: watches for either side dying, then
    /// reloads the scene (fresh health, fresh Angel state) after a delay or on key press.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private AngelController angel;
        [SerializeField] private MechHealth mechHealth;
        [SerializeField] private float autoRestartDelay = 3f;
        [SerializeField] private KeyCode manualRestartKey = KeyCode.R;

        private bool _ended;
        private float _endTimer;

        private void Update()
        {
            if (!_ended)
            {
                if (angel.CurrentState == AngelController.State.Dead)
                {
                    _ended = true;
                    Debug.Log("[GameManager] Victory - Angel destroyed. Restarting soon (press R to restart now).");
                }
                else if (mechHealth.CurrentHealth <= 0f)
                {
                    _ended = true;
                    Debug.Log("[GameManager] Defeat - Mech destroyed. Restarting soon (press R to restart now).");
                }
                return;
            }

            _endTimer += Time.deltaTime;
            if (_endTimer >= autoRestartDelay || Input.GetKeyDown(manualRestartKey))
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
