namespace TreadShred.Progression
{
    public enum HapticPulse
    {
        Hit = 0,
        Kill = 1,
        Tap = 2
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
            if (pulse == HapticPulse.Kill)
                return 80;
            if (pulse == HapticPulse.Tap)
                return 16;
            return 40;
        }

        public static int AndroidAmplitude(HapticPulse pulse)
        {
            if (pulse == HapticPulse.Kill)
                return 255;
            if (pulse == HapticPulse.Tap)
                return 110;
            return 150;
        }
    }
}
