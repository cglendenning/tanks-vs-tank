using System;
using System.Collections.Generic;

namespace TreadShred.Economy
{
    public enum GemOffer
    {
        ArmoredRedeploy,
        Overdrive
    }

    public sealed class GemPack
    {
        public GemPack(string productId, int gems, int usdCents)
        {
            ProductId = productId;
            Gems = gems;
            UsdCents = usdCents;
        }

        public string ProductId { get; }
        public int Gems { get; }

        public int UsdCents { get; }
    }

    public readonly struct OfferPlan
    {
        public OfferPlan(int cost, GemPack packToBuy)
        {
            Cost = cost;
            PackToBuy = packToBuy;
        }

        public int Cost { get; }

        public GemPack PackToBuy { get; }

        public bool CanSpendNow => PackToBuy == null;
    }

    public static class GemCatalog
    {
        public const int StarterGrant = 100;

        public static readonly IReadOnlyList<GemPack> Packs = new[]
        {
            new GemPack("treadshred.gems100", 100, 99),
            new GemPack("treadshred.gems550", 550, 499),
            new GemPack("treadshred.gems1200", 1200, 999)
        };

        public static readonly GemPack StarterPack = new GemPack("treadshred.starter300", 600, 99);

        public static readonly GemPack WarChest = new GemPack("treadshred.warchest", 1500, 499);

        public static readonly TimeSpan StarterPackWindow = TimeSpan.FromMinutes(15);

        public static bool IsStarterPack(GemPack pack)
        {
            return pack != null && string.Equals(pack.ProductId, StarterPack.ProductId, StringComparison.Ordinal);
        }

        public static bool IsWarChest(GemPack pack)
        {
            return pack != null && string.Equals(pack.ProductId, WarChest.ProductId, StringComparison.Ordinal);
        }

        public static int Cost(GemOffer offer)
        {
            switch (offer)
            {
                case GemOffer.ArmoredRedeploy:
                    return 40;
                case GemOffer.Overdrive:
                    return 100;
                default:
                    throw new ArgumentOutOfRangeException(nameof(offer), offer, "Unknown gem offer.");
            }
        }

        public static GemPack FindPack(string productId)
        {
            for (var i = 0; i < Packs.Count; i++)
            {
                if (string.Equals(Packs[i].ProductId, productId, StringComparison.Ordinal))
                    return Packs[i];
            }
            if (string.Equals(StarterPack.ProductId, productId, StringComparison.Ordinal))
                return StarterPack;
            return string.Equals(WarChest.ProductId, productId, StringComparison.Ordinal) ? WarChest : null;
        }

        public static OfferPlan Plan(GemOffer offer, int balance)
        {
            return PlanFor(Cost(offer), balance);
        }

        public static OfferPlan PlanFor(int cost, int balance)
        {
            return balance >= cost
                ? new OfferPlan(cost, null)
                : new OfferPlan(cost, SmallestPackCovering(cost - balance));
        }

        public static GemPack StorePack(int slot, bool starterOnSale) => slot == 0 && starterOnSale ? StarterPack : Packs[slot];

        public static GemPack PackAlongside(bool coveredByHeldCurrency, bool starterOnSale)
        {
            if (!coveredByHeldCurrency)
                return null;
            return starterOnSale ? StarterPack : SmallestPackCovering(1);
        }

        public static GemPack SmallestPackCovering(int shortfall)
        {
            for (var i = 0; i < Packs.Count; i++)
            {
                if (Packs[i].Gems >= shortfall)
                    return Packs[i];
            }
            return Packs[Packs.Count - 1];
        }
    }
}
