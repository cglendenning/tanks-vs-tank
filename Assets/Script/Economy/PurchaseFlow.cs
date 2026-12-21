using System;

namespace TreadShred.Economy
{
    public interface IPurchaseGateway
    {
        bool TryStartPurchase(string productId);
    }

    public enum OrderOutcome
    {
        Confirm,
        LeaveUnconfirmed
    }

    public static class PurchaseMessages
    {
        public static bool Ends(string status) => status != InProgress && status != Opening;

        public const string InProgress = "PURCHASE IN PROGRESS";
        public const string NotEnoughGems = "NOT ENOUGH GEMS";
        public const string Unavailable = "STORE UNAVAILABLE. TRY AGAIN SOON";
        public const string Cancelled = "PURCHASE CANCELLED";
        public const string Failed = "PURCHASE FAILED. TRY AGAIN";
        public const string AwaitingApproval = "WAITING FOR APPROVAL. GEMS ARRIVE WHEN APPROVED";
        public const string Opening = "OPENING THE STORE";
    }

    public sealed class PurchaseFlow
    {
        private sealed class Pending
        {
            public string ProductId;
            public int SpendCost;
            public Action OnApplied;
            public Action<string> OnStatus;
        }

        private readonly GemWallet wallet;
        private readonly IPurchaseGateway gateway;
        private readonly Func<bool> starterPackAvailable;
        private readonly Func<bool> warChestAvailable;
        private readonly Func<DateTime> utcNow;
        private Pending pending;

        public PurchaseFlow(GemWallet wallet, IPurchaseGateway gateway, Func<bool> starterPackAvailable = null,
            Func<DateTime> utcNow = null, Func<bool> warChestAvailable = null)
        {
            this.warChestAvailable = warChestAvailable ?? (() => false);
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            this.gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            this.starterPackAvailable = starterPackAvailable ?? (() => false);
            this.utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public bool InProgress => pending != null;

        public bool StarterPackOnSale => StarterPackTimeLeft > TimeSpan.Zero;

        public bool WarChestOnSale => warChestAvailable() && !StarterPackOnSale;

        public TimeSpan StarterPackTimeLeft => starterPackAvailable() ? wallet.StarterPackTimeLeft(utcNow()) : TimeSpan.Zero;

        public OfferPlan PlanFor(int cost) => GemCatalog.PlanFor(cost, wallet.Balance);

        public GemPack PackCovering(int shortfall) => GemCatalog.SmallestPackCovering(shortfall);

        public void SpendOrBuy(int cost, Action onApplied, Action<string> onStatus)
        {
            if (pending != null)
            {
                onStatus(PurchaseMessages.InProgress);
                return;
            }

            var plan = PlanFor(cost);
            if (plan.CanSpendNow)
            {
                if (wallet.TrySpend(plan.Cost))
                    onApplied();
                else
                    onStatus(PurchaseMessages.NotEnoughGems);
                return;
            }

            Start(plan.PackToBuy, new Pending { SpendCost = cost, OnApplied = onApplied, OnStatus = onStatus });
        }

        public void BuyPack(GemPack pack, Action onCredited, Action<string> onStatus)
        {
            if (pending != null)
            {
                onStatus(PurchaseMessages.InProgress);
                return;
            }

            Start(pack, new Pending { OnApplied = onCredited, OnStatus = onStatus });
        }

        public OrderOutcome OrderDelivered(string productId, string transactionId, out CreditResult result)
        {
            result = wallet.CreditPurchase(productId, transactionId);
            if (result == CreditResult.UnknownProduct)
                return OrderOutcome.LeaveUnconfirmed;

            if (pending != null && result == CreditResult.Credited && productId == pending.ProductId)
            {
                var purchase = pending;
                pending = null;
                if (purchase.SpendCost == 0 || wallet.TrySpend(purchase.SpendCost))
                    purchase.OnApplied();
                else
                    purchase.OnStatus(PurchaseMessages.NotEnoughGems);
            }
            return OrderOutcome.Confirm;
        }

        public void PurchaseFailed(bool cancelledByPlayer)
        {
            Finish(cancelledByPlayer ? PurchaseMessages.Cancelled : PurchaseMessages.Failed);
        }

        public void PurchaseDeferred()
        {
            Finish(PurchaseMessages.AwaitingApproval);
        }

        public void Request(Action request, Action<string> onStatus)
        {
            var busy = InProgress;
            request();
            if (!busy && InProgress)
                onStatus(PurchaseMessages.Opening);
        }

        public bool Release(Action<string> onStatus)
        {
            if (pending == null || pending.OnStatus != onStatus)
                return false;
            pending = null;
            return true;
        }

        public void Abandon()
        {
            pending = null;
        }

        private void Start(GemPack pack, Pending purchase)
        {
            purchase.ProductId = pack.ProductId;
            pending = purchase;
            if (!gateway.TryStartPurchase(pack.ProductId))
            {
                pending = null;
                purchase.OnStatus(PurchaseMessages.Unavailable);
            }
        }

        private void Finish(string status)
        {
            if (pending == null)
                return;

            var onStatus = pending.OnStatus;
            pending = null;
            onStatus(status);
        }
    }
}
