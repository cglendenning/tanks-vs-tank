using System;

namespace TreadShred.Progression
{
    public enum EnemyWeapon
    {
        Cannon,
        TripleShot,
        ArcShot,
        Seeker
    }

    public readonly struct TierCombat
    {
        public const float VolleyGap = 0.25f;
        public const float TripleSpreadDegrees = 12f;
        public const int WeaponCount = 4;

        public TierCombat(int waves, float sightRange, float shellSpeed, bool leadsShots, int volleyShots)
        {
            Waves = waves;
            SightRange = sightRange;
            ShellSpeed = shellSpeed;
            LeadsShots = leadsShots;
            VolleyShots = volleyShots;
        }

        public int Waves { get; }

        public float SightRange { get; }

        public float ShellSpeed { get; }

        public bool LeadsShots { get; }

        public int VolleyShots { get; }

        public static TierCombat For(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.Veteran:
                    return new TierCombat(2, 1.5f, 1.3f, false, 3);
                case DifficultyTier.Elite:
                    return new TierCombat(3, 1.5f, 1.3f, true, 4);
                default:
                    return new TierCombat(1, 1f, 1f, false, 0);
            }
        }

        public static EnemyWeapon VolleyWeapon(int shot) => (EnemyWeapon)(((shot % WeaponCount) + WeaponCount) % WeaponCount);

        public static bool NextWaveDue(int destroyedThisWave, int waveSize, int wavesLeft) =>
            wavesLeft > 0 && waveSize > 0 && destroyedThisWave * 2 >= waveSize;

        public static (float x, float z) Lead(float fromX, float fromZ, float targetX, float targetZ,
            float velocityX, float velocityZ, float shellSpeed)
        {
            if (shellSpeed <= 0f)
                return (targetX, targetZ);
            var flight = Distance(fromX, fromZ, targetX, targetZ) / shellSpeed;
            flight = Distance(fromX, fromZ, targetX + velocityX * flight, targetZ + velocityZ * flight) / shellSpeed;
            return (targetX + velocityX * flight, targetZ + velocityZ * flight);
        }

        public static int TargetHealth(float enemyHealth) => (int)Math.Round(10f * enemyHealth);

        public static int ShellDamage(float damageMultiplier) => Math.Max(1, (int)Math.Round(10f * damageMultiplier));

        private static float Distance(float ax, float az, float bx, float bz) =>
            (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
    }
}
