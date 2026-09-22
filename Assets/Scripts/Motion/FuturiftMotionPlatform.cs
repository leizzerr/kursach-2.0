using UnityEngine;

namespace EvaVr.Motion
{
    /// <summary>
    /// Adapter for the Futurift v2 pod. Ranges from the course slides:
    /// Pitch -15..21 deg, Roll -18..18 deg. Drag the imported Futurift "Simple Controller"
    /// component onto the same object and wire its SetTilt-equivalent call in TODO below —
    /// the plugin's actual method names aren't in the deck, only its Inspector fields
    /// (Ip Address / Port), so this adapter is the one place to patch once you have the plugin.
    /// </summary>
    public class FuturiftMotionPlatform : MonoBehaviour, IMotionPlatform
    {
        [SerializeField] private string ipAddress = "127.0.0.1";
        [SerializeField] private int port = 6065;

        public Vector2 PitchRange => new Vector2(-15f, 21f);
        public Vector2 RollRange => new Vector2(-18f, 18f);

        public void SetTilt(float pitchDegrees, float rollDegrees)
        {
            pitchDegrees = Mathf.Clamp(pitchDegrees, PitchRange.x, PitchRange.y);
            rollDegrees = Mathf.Clamp(rollDegrees, RollRange.x, RollRange.y);

            // TODO: call into the imported Futurift plugin component here, e.g.
            // futuriftController.Pitch = pitchDegrees;
            // futuriftController.Roll = rollDegrees;
        }
    }
}
