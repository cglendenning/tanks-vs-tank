namespace TreadShred.Progression
{
    public enum HapticPulse
    {
        Hit = 0,
        Kill = 1
    }

    public static class HapticsRules
    {
        public const string NotSupported = "NOT SUPPORTED";

        public static bool ShouldPulse(bool vibrationOn, bool deviceCanVibrate)
        {
            return vibrationOn && deviceCanVibrate;
        }

        public static string SettingLabel(bool vibrationOn, bool deviceCanVibrate)
        {
            if (!deviceCanVibrate)
                return NotSupported;
            return vibrationOn ? "ON" : "OFF";
        }

        public static long AndroidMilliseconds(HapticPulse pulse)
        {
            return pulse == HapticPulse.Kill ? 80 : 40;
        }

        public static int AndroidAmplitude(HapticPulse pulse)
        {
            return pulse == HapticPulse.Kill ? 255 : 150;
        }
    }
}
