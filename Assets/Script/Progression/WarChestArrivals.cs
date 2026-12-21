using System;

namespace TreadShred.Progression
{
    public sealed class WarChestArrivals
    {
        private readonly Func<int, int, int> draw;
        internal int seen;
        internal int target;

        public WarChestArrivals(Func<int, int, int> draw)
        {
            this.draw = draw ?? throw new ArgumentNullException(nameof(draw));
            target = Draw();
        }

        public bool ScreenShown()
        {
            if (++seen < target)
                return false;
            seen = 0;
            target = Draw();
            return true;
        }

        private int Draw() => Math.Max(1, draw(WarChest.ArrivalMinScreens, WarChest.ArrivalMaxScreens));
    }
}
