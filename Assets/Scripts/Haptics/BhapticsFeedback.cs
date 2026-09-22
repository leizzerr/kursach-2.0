using UnityEngine;

namespace EvaVr.Haptics
{
    /// <summary>
    /// Wire this up once the bHaptics Unity SDK is imported (Developer Window, Alt+B,
    /// App ID/API Key linked per the course slides). Until then Play/Stop are no-ops so
    /// gameplay code can be written and tested before the SDK is in the project.
    /// </summary>
    public class BhapticsFeedback : MonoBehaviour, IHapticFeedback
    {
        public void Play(string eventKey)
        {
            // TODO: BhapticsLibrary.PlayHaptic(eventKey); (exact SDK call per its docs, slide 49)
            Debug.Log($"[Haptics] Play {eventKey}");
        }

        public void Stop(string eventKey)
        {
            // TODO: BhapticsLibrary.StopHaptic(eventKey);
        }
    }
}
