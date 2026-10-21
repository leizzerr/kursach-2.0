using UnityEngine;
using UnityEngine.UI;
using EvaVr.Combat;

namespace EvaVr.UI
{
    /// <summary>Cockpit HUD: health bar fill + AT-field indicator color, read straight off MechHealth.</summary>
    public class HudController : MonoBehaviour
    {
        [SerializeField] private MechHealth mechHealth;
        [SerializeField] private Image healthFill;
        [SerializeField] private Image atFieldIndicator;
        [SerializeField] private Color atFieldOnColor = new Color(0.2f, 0.9f, 1f);
        [SerializeField] private Color atFieldOffColor = new Color(0.3f, 0.3f, 0.3f);

        private void Update()
        {
            healthFill.fillAmount = mechHealth.CurrentHealth / mechHealth.MaxHealth;
            atFieldIndicator.color = mechHealth.AtFieldActive ? atFieldOnColor : atFieldOffColor;
        }
    }
}
