using System;

namespace TreadShred.Progression
{
    public static class MissionList
    {
        public static int NextToPlay(int missionCount, Func<int, bool> unlocked, Func<int, bool> cleared)
        {
            for (var mission = 1; mission <= missionCount; mission++)
            {
                if (unlocked(mission) && !cleared(mission))
                    return mission;
            }
            return 1;
        }

        public static float ScrollPosition(int rowIndex, float rowPitch, float contentHeight, float viewHeight)
        {
            var travel = contentHeight - viewHeight;
            if (travel <= 0f || rowPitch <= 0f)
                return 1f;
            var rowsAbove = (int)(viewHeight / rowPitch) / 2;
            var lastStep = (int)(travel / rowPitch);
            var step = Math.Min(lastStep, Math.Max(0, rowIndex - rowsAbove));
            return 1f - step * rowPitch / travel;
        }
    }
}
