using System;
using System.Collections.Generic;

namespace TreadShred.Progression
{
    public enum LeaderboardOpenResult
    {
        Ready,
        SignInShown,
        SignInFromSettings
    }

    public interface IGameCenter
    {
        bool SignedIn { get; }

        bool OfferSignIn();

        void Submit(long score, Action<bool> accepted);

        void LoadPlayerEntry(Action<int, long> entry);

        void LoadTop(int count, Action<LeaderboardPage> page);
    }

    public sealed class LeaderboardSync
    {
        private readonly IGameCenter gameCenter;
        private readonly Func<int> highScore;
        private readonly Action<float, Action> after;
        private readonly Action<int> restoreHighScore;
        private readonly List<Action> afterSubmission = new List<Action>();
        private long? onGameCenter;
        private int acceptedThisSession;
        private bool submitting;

        public LeaderboardSync(IGameCenter gameCenter, Func<int> highScore, Action<float, Action> after,
            Action<int> restoreHighScore = null)
        {
            this.gameCenter = gameCenter ?? throw new ArgumentNullException(nameof(gameCenter));
            this.highScore = highScore ?? throw new ArgumentNullException(nameof(highScore));
            this.after = after ?? throw new ArgumentNullException(nameof(after));
            this.restoreHighScore = restoreHighScore;
        }

        public void SignedIn()
        {
            gameCenter.LoadPlayerEntry((rank, score) =>
            {
                onGameCenter = score;
                if (score > highScore() && score <= int.MaxValue)
                    restoreHighScore?.Invoke((int)score);
                SubmitIfRaised();
            });
        }

        public void SubmitIfRaised()
        {
            if (!gameCenter.SignedIn || submitting)
                return;
            var baseline = LeaderboardRules.Baseline(onGameCenter, acceptedThisSession);
            var best = highScore();
            if (!baseline.HasValue || !LeaderboardRules.ShouldSubmit(best, baseline.Value))
                return;
            submitting = true;
            gameCenter.Submit(best, accepted =>
            {
                submitting = false;
                if (accepted)
                {
                    acceptedThisSession = Math.Max(acceptedThisSession, best);
                    SubmitIfRaised();
                    if (submitting)
                        return;
                }
                var waiting = afterSubmission.ToArray();
                afterSubmission.Clear();
                foreach (var read in waiting)
                    read();
            });
        }

        public void RequestRank(Action<int> onRank)
        {
            if (!gameCenter.SignedIn)
                return;
            WhenSubmitted(() => CatchUpRank(onRank, 0));
        }

        public void RequestTop(Action<LeaderboardPage> onPage)
        {
            if (!gameCenter.SignedIn)
            {
                onPage(null);
                return;
            }
            WhenSubmitted(() => CatchUpTop(onPage, 0));
        }

        public LeaderboardOpenResult Open()
        {
            if (gameCenter.SignedIn)
                return LeaderboardOpenResult.Ready;
            return gameCenter.OfferSignIn() ? LeaderboardOpenResult.SignInShown : LeaderboardOpenResult.SignInFromSettings;
        }

        private void WhenSubmitted(Action read)
        {
            if (submitting)
                afterSubmission.Add(read);
            else
                read();
        }

        private void CatchUpTop(Action<LeaderboardPage> onPage, int reads)
        {
            gameCenter.LoadTop(LeaderboardPage.TopCount, page =>
            {
                var onBoard = page != null && page.Player.HasValue ? page.Player.Value.Score : 0;
                if (page != null && LeaderboardRules.BoardBehind(onBoard, acceptedThisSession, reads + 1))
                    after(LeaderboardRules.CatchUpSeconds, () => CatchUpTop(onPage, reads + 1));
                else
                    onPage(page);
            });
        }

        private void CatchUpRank(Action<int> onRank, int reads)
        {
            gameCenter.LoadPlayerEntry((rank, score) =>
            {
                onGameCenter = Math.Max(onGameCenter ?? 0, score);
                if (LeaderboardRules.BoardBehind(score, acceptedThisSession, reads + 1))
                    after(LeaderboardRules.CatchUpSeconds, () => CatchUpRank(onRank, reads + 1));
                else if (rank > 0)
                    onRank(rank);
            });
        }
    }
}
