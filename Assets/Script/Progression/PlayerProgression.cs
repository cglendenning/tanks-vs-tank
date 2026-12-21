using System;
using System.Collections.Generic;
using TreadShred.Economy;

namespace TreadShred.Progression
{
    [Serializable]
    public sealed class ProgressionState
    {
        public int coins;
        public int[] upgradeLevels = new int[3];
        public int highestUnlockedTier;
        public long[] clearedMissions = new long[3];
        public List<string> claimedMilestones = new List<string>();
        public int usedWeapons;
        public int[] rentals = new int[4];

        public int[] supply = new int[SupplyRules.TrackCount];
        public int[] supplyTrackWins = new int[SupplyRules.TrackCount];

        public bool warChestRunning;
        public bool warChestChecked;
    }

    public interface IProgressionStore
    {
        ProgressionState Load();
        void Save(ProgressionState state);
    }

    public enum UpgradeResult
    {
        Upgraded,
        NotEnoughGems
    }

    public readonly struct UpgradeReceipt
    {
        public UpgradeReceipt(UpgradeTrack track, int level, int coinsPaid, int gemsSpent, UpgradeQuote quote, bool supply = false)
        {
            Track = track;
            Level = level;
            CoinsPaid = coinsPaid;
            GemsSpent = gemsSpent;
            Quote = quote;
            Supply = supply;
        }

        public bool Supply { get; }

        public UpgradeTrack Track { get; }
        public int Level { get; }
        public int CoinsPaid { get; }
        public int GemsSpent { get; }
        public UpgradeQuote Quote { get; }
    }

    public readonly struct UpgradeQuote
    {
        public UpgradeQuote(int costCoins, int coinShortfall)
        {
            CostCoins = costCoins;
            CoinShortfall = coinShortfall;
        }

        public int CostCoins { get; }
        public int CoinShortfall { get; }
        public int GemsNeeded => (CoinShortfall + ProgressionRules.CoinsPerGem - 1) / ProgressionRules.CoinsPerGem;
        public bool AffordableWithCoins => CoinShortfall == 0;
    }

    public readonly struct MissionReward
    {
        public MissionReward(int coins, int gems, DifficultyTier? unlockedTier)
        {
            Coins = coins;
            Gems = gems;
            UnlockedTier = unlockedTier;
        }

        public int Coins { get; }
        public int Gems { get; }
        public DifficultyTier? UnlockedTier { get; }
    }

    public sealed class PlayerProgression
    {
        private readonly IProgressionStore store;
        private readonly GemWallet wallet;
        internal readonly ProgressionState state;

        public PlayerProgression(IProgressionStore store, GemWallet wallet)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            state = store.Load() ?? new ProgressionState();
            if (state.upgradeLevels == null || state.upgradeLevels.Length != 3)
                state.upgradeLevels = new int[3];
            if (state.clearedMissions == null || state.clearedMissions.Length != 3)
                state.clearedMissions = new long[3];
            if (state.claimedMilestones == null)
                state.claimedMilestones = new List<string>();
            AdoptRentals(state);
            AdoptWarChest();
        }

        public bool WarChestRunning => state.warChestRunning;

        private void AdoptWarChest()
        {
            if (state.warChestChecked)
                return;
            state.warChestChecked = true;
            if (wallet.WarChestBought && !WarChest.HasRunOut(SupplyUnits))
                state.warChestRunning = true;
        }

        private static void AdoptRentals(ProgressionState held)
        {
            if (held.supply == null || held.supply.Length != SupplyRules.TrackCount)
                held.supply = new int[SupplyRules.TrackCount];
            if (held.rentals == null)
                return;
            for (var weapon = Weapon.ArcShot; weapon <= Weapon.Seeker && (int)weapon < held.rentals.Length; weapon++)
            {
                var left = held.rentals[(int)weapon];
                if (left > 0)
                    held.supply[(int)SupplyRules.ForWeapon(weapon)] += (left + SupplyRules.MissionsPerUse - 1) / SupplyRules.MissionsPerUse;
            }
            held.rentals = new int[4];
        }

        public event Action Changed;

        public void Replace(ProgressionState restored)
        {
            if (restored == null)
                throw new ArgumentNullException(nameof(restored));
            state.coins = restored.coins;
            state.highestUnlockedTier = restored.highestUnlockedTier;
            state.upgradeLevels = restored.upgradeLevels != null && restored.upgradeLevels.Length == 3
                ? (int[])restored.upgradeLevels.Clone() : new int[3];
            state.clearedMissions = restored.clearedMissions != null && restored.clearedMissions.Length == 3
                ? (long[])restored.clearedMissions.Clone() : new long[3];
            state.claimedMilestones = new List<string>(restored.claimedMilestones ?? new List<string>());
            state.usedWeapons = restored.usedWeapons;
            state.rentals = restored.rentals != null && restored.rentals.Length == 4 ? (int[])restored.rentals.Clone() : new int[4];
            state.supply = restored.supply != null && restored.supply.Length == SupplyRules.TrackCount
                ? (int[])restored.supply.Clone() : new int[SupplyRules.TrackCount];
            state.supplyTrackWins = restored.supplyTrackWins != null && restored.supplyTrackWins.Length == SupplyRules.TrackCount
                ? (int[])restored.supplyTrackWins.Clone() : new int[SupplyRules.TrackCount];
            AdoptRentals(state);
            state.warChestRunning = restored.warChestRunning;
            state.warChestChecked = restored.warChestChecked;
            AdoptWarChest();
            Commit();
        }

        public int Coins => state.coins;

        public int Level(UpgradeTrack track)
        {
            return state.upgradeLevels[(int)track];
        }

        public bool IsMaxed(UpgradeTrack track)
        {
            return Level(track) >= ProgressionRules.LevelsPerTrack;
        }

        public UpgradeTrack? CheapestNextUpgrade()
        {
            UpgradeTrack? cheapest = null;
            foreach (UpgradeTrack track in Enum.GetValues(typeof(UpgradeTrack)))
            {
                if (cheapest == null || Quote(track).CostCoins < Quote(cheapest.Value).CostCoins)
                    cheapest = track;
            }
            return cheapest;
        }

        public bool BuysSupply(UpgradeTrack track) => ProgressionRules.GemOnly(track) || IsMaxed(track);

        public int NextLevel(UpgradeTrack track) => BuysSupply(track) ? 0 : Level(track) + 1;

        public UpgradeQuote Quote(UpgradeTrack track)
        {
            if (BuysSupply(track))
            {
                var unit = SupplyRules.UnitGems * ProgressionRules.CoinsPerGem;
                return new UpgradeQuote(unit, unit);
            }
            var cost = (Level(track) + 1) * ProgressionRules.CostStepCoins;
            if (ProgressionRules.GemOnly(track))
                return new UpgradeQuote(cost, cost);
            return new UpgradeQuote(cost, Math.Max(0, cost - state.coins));
        }

        public UpgradeResult TryUpgrade(UpgradeTrack track) => TryUpgrade(track, out _);

        public UpgradeResult TryUpgrade(UpgradeTrack track, out UpgradeReceipt receipt)
        {
            receipt = default;
            var quote = Quote(track);
            if (BuysSupply(track))
            {
                if (!wallet.TrySpend(quote.GemsNeeded))
                    return UpgradeResult.NotEnoughGems;
                SupplyUnits[(int)SupplyOf(track)]++;
                receipt = new UpgradeReceipt(track, Level(track), 0, quote.GemsNeeded, quote, supply: true);
                Commit();
                return UpgradeResult.Upgraded;
            }

            var coinsBefore = state.coins;
            var gemsSpent = 0;
            if (!quote.AffordableWithCoins)
            {
                if (!wallet.TrySpend(quote.GemsNeeded))
                    return UpgradeResult.NotEnoughGems;
                gemsSpent = quote.GemsNeeded;
                state.coins += quote.GemsNeeded * ProgressionRules.CoinsPerGem;
            }

            state.coins -= quote.CostCoins;
            state.upgradeLevels[(int)track]++;
            receipt = new UpgradeReceipt(track, Level(track), coinsBefore - state.coins, gemsSpent, quote);
            Commit();
            return UpgradeResult.Upgraded;
        }

        public bool Refund(UpgradeReceipt receipt)
        {
            if (receipt.Supply)
            {
                var units = SupplyUnits;
                if (units[(int)SupplyOf(receipt.Track)] <= 0)
                    return false;
                units[(int)SupplyOf(receipt.Track)]--;
                wallet.Refund(receipt.GemsSpent);
                Commit();
                return true;
            }
            if (receipt.Level < 1 || Level(receipt.Track) != receipt.Level)
                return false;
            state.upgradeLevels[(int)receipt.Track]--;
            state.coins += receipt.CoinsPaid;
            if (receipt.GemsSpent > 0)
                wallet.Refund(receipt.GemsSpent);
            Commit();
            return true;
        }

        public void WeaponUsed(Weapon weapon)
        {
            if (weapon == Weapon.Cannon || (state.usedWeapons & WeaponRental.Bit(weapon)) != 0)
                return;
            state.usedWeapons |= WeaponRental.Bit(weapon);
            Commit();
        }

        public bool HasUsed(Weapon weapon) => weapon != Weapon.Cannon && (UsedWeapons & WeaponRental.Bit(weapon)) != 0;

        private int[] testDrive;
        private int testDriveWeapons;

        public bool TestDriving => testDrive != null;

        public void StartTestDrive() => StartTestDrive(WarChest.Stack);

        public void StartTestDrive(SupplyStack stack)
        {
            testDrive = new int[SupplyRules.TrackCount];
            foreach (var item in stack.Items)
                testDrive[(int)item.Track] += item.Units;
            testDriveWeapons = stack.WeaponBits;
        }

        public void EndTestDrive() => testDrive = null;

        private int[] InEffect
        {
            get
            {
                if (testDrive == null)
                    return SupplyUnits;
                var units = (int[])SupplyUnits.Clone();
                for (var track = 0; track < units.Length; track++)
                    units[track] += testDrive[track];
                return units;
            }
        }

        private int UsedWeapons => testDrive == null ? state.usedWeapons : state.usedWeapons | testDriveWeapons;

        public int RentalLeft(Weapon weapon) => weapon == Weapon.Cannon ? 0 : SupplyMissionsLeft(SupplyRules.ForWeapon(weapon));

        private int[] Rentals
        {
            get
            {
                var left = new int[4];
                for (var weapon = Weapon.ArcShot; weapon <= Weapon.Seeker; weapon++)
                    left[(int)weapon] = RentalLeft(weapon);
                return left;
            }
        }

        private int[] SupplyUnits => state.supply != null && state.supply.Length == SupplyRules.TrackCount
            ? state.supply : (state.supply = new int[SupplyRules.TrackCount]);

        private int[] SupplyWins => state.supplyTrackWins != null && state.supplyTrackWins.Length == SupplyRules.TrackCount
            ? state.supplyTrackWins : (state.supplyTrackWins = new int[SupplyRules.TrackCount]);

        private static SupplyTrack SupplyOf(UpgradeTrack track) => (SupplyTrack)(int)track;

        public int Supply(SupplyTrack track) => InEffect[(int)track];

        public int SupplyMissionsLeft(SupplyTrack track) => SupplyRules.MissionsLeft(InEffect, SupplyWins, track);

        public void AddSupply(SupplyTrack track)
        {
            SupplyUnits[(int)track]++;
            Commit();
        }

        public void EquipWarChest()
        {
            state.warChestRunning = true;
            Equip(WarChest.Stack);
        }

        public void EquipStarterPack() => Equip(StarterPackPitch.Stack);

        private void Equip(SupplyStack stack)
        {
            foreach (var item in stack.Items)
            {
                for (var unit = 0; unit < item.Units; unit++)
                {
                    if (!wallet.TrySpend(SupplyRules.UnitGems))
                    {
                        Commit();
                        return;
                    }
                    SupplyUnits[(int)item.Track]++;
                }
                if (SupplyStack.IsWeapon(item.Track))
                    state.usedWeapons |= WeaponRental.Bit(SupplyStack.WeaponOf(item.Track));
            }
            Commit();
        }

        public void SupplyMissionWon()
        {
            if (TestDriving)
                return;
            SupplyRules.MissionWon(SupplyUnits, SupplyWins);
            if (state.warChestRunning && WarChest.HasRunOut(SupplyUnits))
                state.warChestRunning = false;
            Commit();
        }

        public IReadOnlyList<DrawerEntry> Drawer(Weapon native) => WeaponRental.Drawer(native, UsedWeapons, Rentals);

        public Weapon StartingWeapon(Weapon native) => WeaponRental.Starting(native, Rentals);

        public void StartRental(Weapon weapon)
        {
            if (!HasUsed(weapon))
                throw new InvalidOperationException(weapon + " has not been used, so it cannot be rented.");
            AddSupply(SupplyRules.ForWeapon(weapon));
        }

        public bool IsUnlocked(DifficultyTier tier)
        {
            return (int)tier <= state.highestUnlockedTier;
        }

        public bool IsCleared(DifficultyTier tier, int mission)
        {
            return (state.clearedMissions[(int)tier] & MissionBit(mission)) != 0;
        }

        public int ClearedCount(DifficultyTier tier)
        {
            var count = 0;
            for (var mission = 1; mission <= ProgressionRules.MissionCount; mission++)
            {
                if (IsCleared(tier, mission))
                    count++;
            }
            return count;
        }

        public MissionReward CompleteMission(DifficultyTier tier, int mission, bool won)
        {
            if (mission < 1 || mission > ProgressionRules.MissionCount)
                throw new ArgumentOutOfRangeException(nameof(mission), mission, "Unknown mission.");
            if (!IsUnlocked(tier))
                throw new InvalidOperationException(tier + " is not unlocked.");

            var coins = (won ? ProgressionRules.CoinsPerWin : ProgressionRules.CoinsPerLoss) * ProgressionRules.Modifiers(tier).Coins;
            state.coins += coins;

            var gems = 0;
            DifficultyTier? unlocked = null;
            if (won)
            {
                state.clearedMissions[(int)tier] |= MissionBit(mission);
                if (tier == DifficultyTier.Recruit && Array.IndexOf(ProgressionRules.MilestoneMissions, mission) >= 0
                    && Claim("mission-" + mission))
                    gems += ProgressionRules.MilestoneMissionGems;

                if (tier < DifficultyTier.Elite && (int)tier == state.highestUnlockedTier
                    && mission == ProgressionRules.MissionCount)
                {
                    var next = tier + 1;
                    state.highestUnlockedTier = (int)next;
                    unlocked = next;
                    if (Claim("tier-" + next))
                        gems += ProgressionRules.TierUnlockGems(next);
                }
            }

            Commit();
            if (gems > 0)
                wallet.CreditReward(gems);
            return new MissionReward(coins, gems, unlocked);
        }

        private bool Claim(string milestone)
        {
            if (state.claimedMilestones.Contains(milestone))
                return false;
            state.claimedMilestones.Add(milestone);
            return true;
        }

        private static long MissionBit(int mission)
        {
            return 1L << (mission - 1);
        }

        private void Commit()
        {
            store.Save(state);
            Changed?.Invoke();
        }
    }
}
