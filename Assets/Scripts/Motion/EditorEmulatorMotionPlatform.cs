using UnityEngine;

namespace EvaVr.Motion
{
    /// <summary>
    /// No-hardware stand-in so gameplay can be iterated on without booting the rig
    /// (mirrors the "x-DOF emulator" / "Futurift controller-emulator" tools from the course).
    /// Draws the current tilt as gizmos in the Scene view.
    /// </summary>
    public class EditorEmulatorMotionPlatform : MonoBehaviour, IMotionPlatform
    {
        public Vector2 PitchRange => new Vector2(-15f, 21f);
        public Vector2 RollRange => new Vector2(-18f, 18f);

        public float CurrentPitch { get; private set; }
        public float CurrentRoll { get; private set; }

        public void SetTilt(float pitchDegrees, float rollDegrees)
        {
            CurrentPitch = Mathf.Clamp(pitchDegrees, PitchRange.x, PitchRange.y);
            CurrentRoll = Mathf.Clamp(rollDegrees, RollRange.x, RollRange.y);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.Euler(CurrentPitch, 0f, CurrentRoll), Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(1.5f, 0.2f, 1.5f));
        }
    }
}
