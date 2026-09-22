using UnityEngine;

namespace EvaVr.Motion
{
    /// <summary>
    /// Abstraction over the physical motion rig (Futurift v2 pod or the 2-DOF rig).
    /// Both plugins expose an IP/Port-driven controller in the Inspector (see course slides) —
    /// wrap whichever concrete plugin component is imported behind this interface so gameplay
    /// code never depends on which rig is plugged in.
    /// </summary>
    public interface IMotionPlatform
    {
        Vector2 PitchRange { get; }
        Vector2 RollRange { get; }

        void SetTilt(float pitchDegrees, float rollDegrees);
    }
}
