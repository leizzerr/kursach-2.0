using UnityEngine;

namespace EvaVr.Motion
{
    /// <summary>
    /// Adapter for the 2-DOF rig (seat + wheel/joystick + pedals). Range from the slides:
    /// Pitch/Roll -15..15 deg. Same TODO pattern as FuturiftMotionPlatform.
    /// </summary>
    public class TwoDofMotionPlatform : MonoBehaviour, IMotionPlatform
    {
        [SerializeField] private string ipAddress = "127.0.0.1";
        [SerializeField] private int port = 6065;

        public Vector2 PitchRange => new Vector2(-15f, 15f);
        public Vector2 RollRange => new Vector2(-15f, 15f);

        public void SetTilt(float pitchDegrees, float rollDegrees)
        {
            pitchDegrees = Mathf.Clamp(pitchDegrees, PitchRange.x, PitchRange.y);
            rollDegrees = Mathf.Clamp(rollDegrees, RollRange.x, RollRange.y);

            // TODO: call into the imported 2-DOF plugin component here.
        }
    }
}
