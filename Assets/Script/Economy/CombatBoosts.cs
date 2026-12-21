using System;

namespace TreadShred.Economy
{
    public interface IBoostFlags
    {
        bool IsSet(string key);
        void Set(string key);
        void Clear(string key);
    }

    public readonly struct MissionLoadout
    {
        public MissionLoadout(int armorHits, int roundsPerTap)
        {
            ArmorHits = armorHits;
            RoundsPerTap = roundsPerTap;
        }

        public int ArmorHits { get; }
        public int RoundsPerTap { get; }
    }

    public sealed class CombatBoosts
    {
        public const string RedeployKey = "TreadShredArmorCache";
        public const string OverdriveKey = "TreadShredOverdrive";
        public const string OverdriveLostKey = "TreadShredOverdriveLost";
        public const int RedeployExtraHits = 1;
        public const int OverdriveRoundsPerTap = 2;

        private readonly IBoostFlags flags;
        private readonly Func<bool> overdriveSupplied;

        public CombatBoosts(IBoostFlags flags, Func<bool> overdriveSupplied)
        {
            this.flags = flags ?? throw new ArgumentNullException(nameof(flags));
            this.overdriveSupplied = overdriveSupplied ?? throw new ArgumentNullException(nameof(overdriveSupplied));
        }

        public bool OverdriveActive => overdriveSupplied();

        public void ArmRedeploy() => flags.Set(RedeployKey);

        public bool TakeLegacyOverdrive()
        {
            var had = flags.IsSet(OverdriveKey) || flags.IsSet(OverdriveLostKey);
            flags.Clear(OverdriveKey);
            flags.Clear(OverdriveLostKey);
            return had;
        }

        public MissionLoadout ConsumeForMission(int baseArmorHits)
        {
            var hits = baseArmorHits;
            if (flags.IsSet(RedeployKey))
            {
                hits += RedeployExtraHits;
                flags.Clear(RedeployKey);
            }
            return new MissionLoadout(hits, OverdriveActive ? OverdriveRoundsPerTap : 1);
        }
    }
}
