using System;
using System.Collections.Generic;
using TreadShred.Economy;

namespace TreadShred.Progression
{
    public enum UpgradeCheckout
    {
        ApplyNow,
        ConfirmGems,
        BuyGems
    }

    public sealed class UpgradePurchase
    {
        public static UpgradeCheckout Checkout(UpgradeQuote quote, int gemBalance) =>
            quote.AffordableWithCoins ? UpgradeCheckout.ApplyNow
            : gemBalance >= quote.GemsNeeded ? UpgradeCheckout.ConfirmGems
            : UpgradeCheckout.BuyGems;

        private readonly PlayerProgression progression;
        private readonly GemWallet wallet;
        private readonly PurchaseFlow purchases;
        private readonly Action<UpgradeTrack, UpgradeQuote> onUpgraded;
        private readonly Action<string> onStatus;
        private readonly Stack<UpgradeReceipt> receipts = new Stack<UpgradeReceipt>();

        public UpgradePurchase(PlayerProgression progression, GemWallet wallet, PurchaseFlow purchases,
            Action<UpgradeTrack, UpgradeQuote> onUpgraded, Action<string> onStatus)
        {
            this.progression = progression ?? throw new ArgumentNullException(nameof(progression));
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            this.purchases = purchases ?? throw new ArgumentNullException(nameof(purchases));
            this.onUpgraded = onUpgraded ?? throw new ArgumentNullException(nameof(onUpgraded));
            this.onStatus = onStatus ?? throw new ArgumentNullException(nameof(onStatus));
        }

        public void Buy(UpgradeTrack track)
        {
            if (TryUpgrade(track) != UpgradeResult.NotEnoughGems)
                return;
            var pack = purchases.PackCovering(progression.Quote(track).GemsNeeded - wallet.Balance);
            purchases.Request(() => purchases.BuyPack(pack, () => AfterPack(track), onStatus), onStatus);
        }

        public bool CanUndo => receipts.Count > 0;

        public UpgradeReceipt? LastUpgrade => receipts.Count > 0 ? receipts.Peek() : (UpgradeReceipt?)null;

        public IReadOnlyList<UpgradeReceipt> Kept
        {
            get
            {
                if (receipts.Count == 0)
                    return Array.Empty<UpgradeReceipt>();
                var kept = receipts.ToArray();
                Array.Reverse(kept);
                return kept;
            }
        }

        public bool Undo()
        {
            if (receipts.Count == 0)
                return false;
            if (progression.Refund(receipts.Pop()))
                return true;
            receipts.Clear();
            return false;
        }

        public void Release()
        {
            receipts.Clear();
            purchases.Release(onStatus);
        }

        private void AfterPack(UpgradeTrack track)
        {
            if (TryUpgrade(track) == UpgradeResult.NotEnoughGems)
                onStatus(PurchaseMessages.NotEnoughGems);
        }

        private UpgradeResult TryUpgrade(UpgradeTrack track)
        {
            var result = progression.TryUpgrade(track, out var receipt);
            if (result == UpgradeResult.Upgraded)
            {
                receipts.Push(receipt);
                onUpgraded(track, receipt.Quote);
            }
            return result;
        }
    }
}
