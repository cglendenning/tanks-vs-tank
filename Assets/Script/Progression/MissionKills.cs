using System.Collections.Generic;

namespace TreadShred.Progression
{
    public sealed class MissionKills
    {
        private readonly HashSet<int> killed = new HashSet<int>();

        public int Count => killed.Count;

        public bool Claim(int enemyId) => killed.Add(enemyId);
    }
}
