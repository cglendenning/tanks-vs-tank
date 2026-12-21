using System;
using TreadShred.Economy;
using TreadShred.Progression;

namespace TreadShred.Save
{
    [Serializable]
    public sealed class SaveSnapshot
    {
        public long writtenAtTicks;
        public long resetAtTicks;
        public WalletState wallet = new WalletState();
        public ProgressionState progression = new ProgressionState();
    }

    public enum SaveSource
    {
        Local,
        Cloud
    }

    public static class SaveRules
    {
        public static SaveSource Choose(SaveSnapshot local, SaveSnapshot cloud)
        {
            return Choose(local, cloud, localSynced: true);
        }

        public static SaveSource Choose(SaveSnapshot local, SaveSnapshot cloud, bool localSynced)
        {
            if (cloud != null && cloud.resetAtTicks > (local?.writtenAtTicks ?? 0L))
                return SaveSource.Cloud;
            if (cloud != null && local != null && local.resetAtTicks > 0L && cloud.writtenAtTicks <= local.resetAtTicks)
                return SaveSource.Local;
            if (!localSynced && HasProgress(cloud))
                return SaveSource.Cloud;
            if (!HasProgress(cloud))
                return SaveSource.Local;
            if (!HasProgress(local))
                return SaveSource.Cloud;
            return cloud.writtenAtTicks > local.writtenAtTicks ? SaveSource.Cloud : SaveSource.Local;
        }

        public static bool HasProgress(SaveSnapshot snapshot)
        {
            if (snapshot == null)
                return false;
            var wallet = snapshot.wallet;
            if (wallet != null)
            {
                if (wallet.creditedTransactions != null && wallet.creditedTransactions.Count > 0)
                    return true;
                var untouched = wallet.starterGranted ? GemCatalog.StarterGrant : 0;
                if (wallet.balance != untouched)
                    return true;
            }
            var progression = snapshot.progression;
            if (progression == null)
                return false;
            if (progression.coins > 0 || progression.highestUnlockedTier > 0)
                return true;
            if (progression.claimedMilestones != null && progression.claimedMilestones.Count > 0)
                return true;
            foreach (var level in progression.upgradeLevels ?? new int[0])
            {
                if (level > 0)
                    return true;
            }
            foreach (var cleared in progression.clearedMissions ?? new long[0])
            {
                if (cleared != 0)
                    return true;
            }
            return false;
        }
    }
}
