using System;

namespace TreadShred.Save
{
    public sealed class DeferredCloudSave : ICloudSave
    {
        private readonly Action<SaveSnapshot> send;
        private SaveSnapshot seen;
        private bool holding;

        public DeferredCloudSave(Action<SaveSnapshot> send)
        {
            this.send = send ?? throw new ArgumentNullException(nameof(send));
        }

        public bool Loaded { get; private set; }

        public SaveSnapshot Read() => seen;

        public void Write(SaveSnapshot snapshot)
        {
            if (!Loaded)
            {
                holding = true;
                return;
            }
            seen = snapshot;
            send(snapshot);
        }

        public void Arrived(SaveSnapshot fromCloud)
        {
            Loaded = true;
            seen = fromCloud;
        }

        public bool ReleaseHeld(bool cloudApplied)
        {
            var upload = holding && !cloudApplied;
            holding = false;
            return upload;
        }
    }
}
