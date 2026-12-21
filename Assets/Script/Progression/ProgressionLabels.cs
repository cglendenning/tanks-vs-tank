using System;
using TreadShred.Economy;
using System.Collections.Generic;

namespace TreadShred.Progression
{
    public static class ProgressionLabels
    {
        public static string Reward(MissionReward reward)
        {
            var parts = new List<string> { "+" + CountText.Format(reward.Coins) + " COINS" };
            if (reward.Gems > 0)
                parts.Add("+" + CountText.Format(reward.Gems) + " GEMS MILESTONE REWARD");
            if (reward.UnlockedTier.HasValue)
                parts.Add(Tier(reward.UnlockedTier.Value) + " UNLOCKED");
            return string.Join("   ", parts);
        }

        public static string Tier(DifficultyTier tier)
        {
            return tier.ToString().ToUpperInvariant();
        }

        public static string Track(UpgradeTrack track)
        {
            return track.ToString().ToUpperInvariant();
        }

        public static string Effect(UpgradeTrack track, int level)
        {
            switch (track)
            {
                case UpgradeTrack.Armor:
                    return UpgradeEffects.ArmorHits(level) + " HITS";
                case UpgradeTrack.Firepower:
                    return "X" + UpgradeEffects.DamageMultiplier(level).ToString("0.0") + " DAMAGE";
                default:
                    return "X" + UpgradeEffects.SpeedMultiplier(level).ToString("0.00") + " SPEED";
            }
        }

        public static string SupplyUnit(UpgradeTrack track)
        {
            switch (track)
            {
                case UpgradeTrack.Armor:
                    return "+" + SupplyRules.ArmorHitsPerUnit + " HITS";
                case UpgradeTrack.Firepower:
                    return "+" + Math.Round(SupplyRules.DamagePerUnit * 100f) + "% DAMAGE";
                default:
                    return "+" + Math.Round(SupplyRules.SpeedPerUnit * 100f) + "% SPEED";
            }
        }

        public static string SupplyPreview(UpgradeTrack track, int level, int units)
        {
            string now;
            switch (track)
            {
                case UpgradeTrack.Armor:
                    now = UpgradeEffects.ArmorHits(level) + SupplyRules.ArmorHitsPerUnit * units + " HITS";
                    break;
                case UpgradeTrack.Firepower:
                    now = "X" + (UpgradeEffects.DamageMultiplier(level) + SupplyRules.DamagePerUnit * units).ToString("0.0") + " DAMAGE";
                    break;
                default:
                    now = "X" + (UpgradeEffects.SpeedMultiplier(level) + SupplyRules.SpeedPerUnit * units).ToString("0.00") + " SPEED";
                    break;
            }
            return now + "  >  " + SupplyUnit(track);
        }

        public static string SupplyLine(int units, int missionsLeft) =>
            units > 0 ? "SUPPLY " + units + ": " + missionsLeft + " MISSIONS LEFT" : "NO SUPPLY";

        public static IReadOnlyList<string> ActiveUpgrades(Func<UpgradeTrack, int> level)
        {
            var lines = new List<string>();
            foreach (UpgradeTrack track in Enum.GetValues(typeof(UpgradeTrack)))
            {
                if (level(track) > 0)
                    lines.Add(Track(track) + " LEVEL " + level(track));
            }
            return lines;
        }

        public static string ExtraArmor(int hitsLeft, int shieldsDrawn)
        {
            return hitsLeft > shieldsDrawn ? "+" + (hitsLeft - shieldsDrawn) : string.Empty;
        }

        public static string Preview(UpgradeTrack track, int level)
        {
            if (level >= ProgressionRules.LevelsPerTrack)
                return Effect(track, level);
            if (track != UpgradeTrack.Armor || UpgradeEffects.ArmorHits(level + 1) > UpgradeEffects.ArmorHits(level))
                return Effect(track, level) + "  >  " + Effect(track, level + 1);
            return Effect(track, level) + "  >  " + Effect(track, level + 2) + " AT LEVEL " + (level + 2);
        }

        public const string Undo = "UNDO UPGRADE";

        public const string UndoShort = "UNDO";
        public const string UpgradesButton = "UPGRADES";

        public const string CurrencyNoteTitle = "COINS AND GEMS";

        public static IReadOnlyList<string> CurrencyNote() => new[]
        {
            "COINS: YOU EARN THEM IN EVERY MISSION, WIN OR LOSE. THEY BUY FIREPOWER AND SPEED.",
            "GEMS: BUY THEM OR EARN THEM AT MILESTONES. THEY BUY ARMOR, OVERDRIVE, REVIVES AND WEAPONS.",
            "FIREPOWER AND SPEED USE YOUR COINS FIRST, THEN GEMS FOR THE REST: 1 GEM = " + ProgressionRules.CoinsPerGem + " COINS.",
            "A BUTTON SHOWING A PRICE BUYS IT AND APPLIES IT IN ONE TAP."
        };

        public static GemConfirmation UpgradeConfirmation(UpgradeTrack track, int nextLevel, UpgradeQuote quote, int gemBalance)
        {
            if (!quote.AffordableWithCoins && gemBalance < quote.GemsNeeded)
                throw new ArgumentException("Gems fall short: the store's purchase sheet is the only confirmation (D-036-AC-02).",
                    nameof(gemBalance));
            var coins = quote.CostCoins - quote.CoinShortfall;
            var cost = quote.AffordableWithCoins
                ? CountText.Format(quote.CostCoins) + " COINS"
                : (coins > 0 ? CountText.Format(coins) + " COINS + " : string.Empty) + CountText.Format(quote.GemsNeeded) + " GEMS";
            var what = nextLevel > 0 ? "LEVEL " + nextLevel : SupplyUnit(track) + " SUPPLY";
            return new GemConfirmation("UPGRADE " + Track(track) + "?", what + " FOR " + cost, "UPGRADE", "CANCEL");
        }

        public static string Undone(UpgradeReceipt receipt)
        {
            var returned = new System.Collections.Generic.List<string>();
            if (receipt.CoinsPaid > 0)
                returned.Add(CountText.Format(receipt.CoinsPaid) + " COINS");
            if (receipt.GemsSpent > 0)
                returned.Add(CountText.Format(receipt.GemsSpent) + " GEMS");
            var back = receipt.Supply ? Track(receipt.Track) + " SUPPLY UNDONE" : Track(receipt.Track) + " BACK TO LEVEL " + (receipt.Level - 1);
            return returned.Count == 0 ? back : back + ". " + string.Join(" AND ", returned) + " RETURNED";
        }

        public static string UpgradeButton(UpgradeQuote quote, bool maxed, int gemBalance = int.MaxValue,
            Func<GemPack, string> priceFor = null)
        {
            if (maxed)
                return "MAXED";
            if (quote.AffordableWithCoins)
                return "UPGRADE FOR " + CountText.Format(quote.CostCoins) + " COINS";
            if (gemBalance >= quote.GemsNeeded)
                return "UPGRADE FOR " + CountText.Format(quote.GemsNeeded) + " GEMS";
            var pack = GemCatalog.SmallestPackCovering(quote.GemsNeeded - gemBalance);
            var price = priceFor?.Invoke(pack);
            return "UPGRADE: " + (string.IsNullOrEmpty(price) ? "BUY " + CountText.Format(pack.Gems) + " GEMS" : price);
        }

        public static string Coins(int coins)
        {
            return "YOU HAVE " + CountText.Format(coins) + " COINS";
        }
    }
}
