namespace EvaVr.Haptics
{
    /// <summary>
    /// Event keys to create in the bHaptics web Designer (one project/App ID per game).
    /// Keep this list in sync with what's actually deployed there.
    /// </summary>
    public static class HapticEvents
    {
        public const string HitChest = "hit_chest";
        public const string HitHead = "hit_head";
        public const string Footstep = "footstep";
        public const string WeaponRecoilHands = "weapon_recoil";
        public const string AtFieldBlock = "at_field_block";
        public const string AlarmVisor = "alarm_visor";
        public const string CoreBreak = "core_break";
    }
}
