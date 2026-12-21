using System;
using System.Collections.Generic;

namespace TreadShred.Economy
{
    [Serializable]
    public sealed class WalletState
    {
        public int balance;
        public bool starterGranted;
        public List<string> creditedTransactions = new List<string>();

        public bool starterPackBought;
        public long starterPackWindowStartTicks;
        public bool starterPackShown;
        public int starterPackTestDrives;
        public bool warChestBought;
        public bool warChestSeen;
    }

    public interface IWalletStore
    {
        WalletState Load();
        void Save(WalletState state);
    }

    public enum CreditResult
    {
        Credited,
        Duplicate,
        UnknownProduct
    }

    public sealed class GemWallet
    {
        public const int RememberedTransactionLimit = 64;

        private readonly IWalletStore store;
        internal readonly WalletState state;

        public GemWallet(IWalletStore store)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            state = store.Load() ?? new WalletState();
            if (state.creditedTransactions == null)
                state.creditedTransactions = new List<string>();
        }

        public event Action<int> BalanceChanged;

        public int Balance => state.balance;

        public bool StarterPackBought => state.starterPackBought;

        public bool StarterPackShown => state.starterPackShown;

        public void MarkStarterPackShown()
        {
            if (state.starterPackShown)
                return;
            state.starterPackShown = true;
            store.Save(state);
        }

        public int StarterPackTestDrives => state.starterPackTestDrives;

        public void CountStarterPackTestDrive()
        {
            state.starterPackTestDrives++;
            store.Save(state);
        }
        public bool WarChestBought => state.warChestBought;
        public bool WarChestSeen => state.warChestSeen;

        public void MarkWarChestSeen()
        {
            if (state.warChestSeen)
                return;
            state.warChestSeen = true;
            store.Save(state);
        }

        public void OpenStarterPackWindow(DateTime utcNow)
        {
            if (state.starterPackWindowStartTicks != 0)
                return;
            state.starterPackWindowStartTicks = utcNow.Ticks;
            store.Save(state);
        }

        public TimeSpan StarterPackTimeLeft(DateTime utcNow)
        {
            if (state.starterPackBought || state.starterPackWindowStartTicks == 0)
                return TimeSpan.Zero;
            var left = new DateTime(state.starterPackWindowStartTicks, DateTimeKind.Utc) + GemCatalog.StarterPackWindow - utcNow;
            if (left <= TimeSpan.Zero)
                return TimeSpan.Zero;
            return left > GemCatalog.StarterPackWindow ? GemCatalog.StarterPackWindow : left;
        }

        public bool GrantStarterIfNeeded()
        {
            if (state.starterGranted)
                return false;

            state.starterGranted = true;
            state.balance += GemCatalog.StarterGrant;
            Commit();
            return true;
        }

        public CreditResult CreditPurchase(string productId, string transactionId)
        {
            var pack = GemCatalog.FindPack(productId);
            if (pack == null)
                return CreditResult.UnknownProduct;

            if (!string.IsNullOrEmpty(transactionId))
            {
                if (state.creditedTransactions.Contains(transactionId))
                    return CreditResult.Duplicate;

                state.creditedTransactions.Add(transactionId);
                if (state.creditedTransactions.Count > RememberedTransactionLimit)
                    state.creditedTransactions.RemoveAt(0);
            }

            if (GemCatalog.IsStarterPack(pack))
                state.starterPackBought = true;
            if (GemCatalog.IsWarChest(pack))
                state.warChestBought = true;
            state.balance += pack.Gems;
            Commit();
            return CreditResult.Credited;
        }

        public void CreditReward(int gems) => Credit(gems);

        public void Refund(int gems) => Credit(gems);

        private void Credit(int gems)
        {
            if (gems <= 0)
                throw new ArgumentOutOfRangeException(nameof(gems), gems, "Gems credited must be positive.");

            state.balance += gems;
            Commit();
        }

        public bool TrySpend(int amount)
        {
            if (amount <= 0)
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Spend amount must be positive.");
            if (state.balance < amount)
                return false;

            state.balance -= amount;
            Commit();
            return true;
        }

        public void Replace(WalletState restored)
        {
            if (restored == null)
                throw new ArgumentNullException(nameof(restored));
            state.balance = restored.balance;
            state.starterGranted = restored.starterGranted;
            state.creditedTransactions = new List<string>(restored.creditedTransactions ?? new List<string>());
            state.starterPackBought = restored.starterPackBought;
            state.starterPackShown = restored.starterPackShown;
            state.starterPackTestDrives = restored.starterPackTestDrives;
            state.warChestBought = restored.warChestBought;
            state.warChestSeen = restored.warChestSeen;
            if (restored.starterPackWindowStartTicks != 0)
                state.starterPackWindowStartTicks = restored.starterPackWindowStartTicks;
            Commit();
        }

        private void Commit()
        {
            store.Save(state);
            BalanceChanged?.Invoke(state.balance);
        }
    }
}
