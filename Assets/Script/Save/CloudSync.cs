using System;

namespace TreadShred.Save
{
    public interface ILocalSave
    {
        SaveSnapshot Load();

        void Write(SaveSnapshot snapshot);

        void Stamp(long writtenAtTicks);

        bool Synced { get; }

        void MarkSynced();
    }

    public interface ICloudSave
    {
        SaveSnapshot Read();

        void Write(SaveSnapshot snapshot);
    }

    public sealed class CloudSync
    {
        private readonly ILocalSave local;
        private readonly ICloudSave cloud;
        private readonly Func<long> utcTicks;
        private bool applying;

        public CloudSync(ILocalSave local, ICloudSave cloud, Func<long> utcTicks)
        {
            this.local = local ?? throw new ArgumentNullException(nameof(local));
            this.cloud = cloud ?? throw new ArgumentNullException(nameof(cloud));
            this.utcTicks = utcTicks ?? throw new ArgumentNullException(nameof(utcTicks));
        }

        public bool RestoreAtLaunch()
        {
            var fromCloud = cloud.Read();
            var restore = SaveRules.Choose(local.Load(), fromCloud, local.Synced) == SaveSource.Cloud;
            if (restore)
                local.Write(fromCloud);
            if (fromCloud != null)
                local.MarkSynced();
            return restore;
        }

        public void LocalSaved()
        {
            if (applying)
                return;
            local.Stamp(utcTicks());
            var snapshot = local.Load();
            if (!SaveRules.HasProgress(snapshot))
                return;
            cloud.Write(snapshot);
            if (!local.Synced && cloud.Read() != null)
                local.MarkSynced();
        }

        public void Reset()
        {
            var now = utcTicks();
            var fresh = new SaveSnapshot { writtenAtTicks = now, resetAtTicks = now };
            applying = true;
            try
            {
                local.Write(fresh);
            }
            finally
            {
                applying = false;
            }
            cloud.Write(fresh);
        }

        public bool CloudChanged(Action<SaveSnapshot> applyInPlay)
        {
            var fromCloud = cloud.Read();
            var apply = SaveRules.Choose(local.Load(), fromCloud, local.Synced) == SaveSource.Cloud;
            if (fromCloud != null)
                local.MarkSynced();
            if (!apply)
                return false;
            applying = true;
            try
            {
                applyInPlay?.Invoke(fromCloud);
                local.Write(fromCloud);
            }
            finally
            {
                applying = false;
            }
            return true;
        }
    }
}
