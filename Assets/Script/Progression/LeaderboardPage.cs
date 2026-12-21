using System;
using TreadShred.Economy;
using System.Collections.Generic;

namespace TreadShred.Progression
{
    public readonly struct LeaderboardEntry
    {
        public LeaderboardEntry(int rank, string name, long score, bool isPlayer)
        {
            Rank = rank;
            Name = name;
            Score = score;
            IsPlayer = isPlayer;
        }

        public int Rank { get; }
        public string Name { get; }
        public long Score { get; }
        public bool IsPlayer { get; }
    }

    public sealed class LeaderboardPage
    {
        public const int TopCount = 25;
        public const int MaxNameLength = 18;

        public LeaderboardPage(IReadOnlyList<LeaderboardEntry> top, LeaderboardEntry? player)
        {
            Top = top ?? new LeaderboardEntry[0];
            Player = player;
        }

        public IReadOnlyList<LeaderboardEntry> Top { get; }
        public LeaderboardEntry? Player { get; }

        public bool PlayerBelowTop
        {
            get
            {
                if (!Player.HasValue || Player.Value.Rank <= 0)
                    return false;
                foreach (var entry in Top)
                {
                    if (entry.IsPlayer)
                        return false;
                }
                return true;
            }
        }

        public bool PlayerHidden
        {
            get
            {
                if (!Player.HasValue || Player.Value.Score <= 0 || Player.Value.Rank > 0 || PlayerListed)
                    return false;
                if (Top.Count < TopCount)
                    return true;
                var lowest = long.MaxValue;
                foreach (var entry in Top)
                    lowest = Math.Min(lowest, entry.Score);
                return Player.Value.Score > lowest;
            }
        }

        public bool ShowsPlayerRow => PlayerBelowTop || (Player.HasValue && Player.Value.Score > 0 && !PlayerListed);

        private bool PlayerListed
        {
            get
            {
                foreach (var entry in Top)
                {
                    if (entry.IsPlayer)
                        return true;
                }
                return false;
            }
        }

        public static string RankText(LeaderboardEntry entry)
        {
            return entry.Rank > 0 ? "#" + CountText.Format(entry.Rank) : "YOU";
        }

        public static string ScoreText(LeaderboardEntry entry)
        {
            return CountText.Format(entry.Score);
        }

        public static string NameText(LeaderboardEntry entry)
        {
            var name = (entry.Name ?? string.Empty).Trim().ToUpperInvariant();
            if (name.Length == 0)
                return "UNKNOWN";
            return name.Length <= MaxNameLength ? name : name.Substring(0, MaxNameLength);
        }
    }
}
