namespace EvaVr.Haptics
{
    /// <summary>
    /// Abstraction over bHaptics so gameplay code triggers feedback by intent, not by device.
    /// The bHaptics Unity SDK plays events by the string key you create in the web Designer
    /// (course slides: Developer Window -> App ID/API Key -> events -> deploy) — concrete class
    /// names from that SDK aren't in the deck, so wire them inside BhapticsFeedback once imported.
    /// </summary>
    public interface IHapticFeedback
    {
        void Play(string eventKey);
        void Stop(string eventKey);
    }
}
