using System;
using System.Globalization;

namespace TreadShred.Progression
{
    public static class ReviewRules
    {
        public const int MinPlayDays = 1;
        public const int MinMissionsWon = 6;
        public const int MinActivePlayMinutes = 0;
        public const float ResultScreenDelaySeconds = 1.5f;
        public const int MaxRequestsPerAppVersion = 1;
        public const int MinDaysBetweenRequests = 120;
        public const string IosWriteReviewUrl = "https://apps.apple.com/app/id1403763343?action=write-review";
        public const string AndroidStoreUrl = "https://play.google.com/store/apps/details?id=com.tgts.tankkvstank";
        public const string RateButton = "RATE TREAD SHRED";
    }

    [Serializable]
    public sealed class ReviewPromptState
    {
        public string lastPlayDay = string.Empty;
        public int playDays;
        public int missionsWon;
        public double activeSeconds;
        public long lastRequestUtcTicks;
        public string lastRequestVersion = string.Empty;
        public int requestsThisVersion;
    }

    public interface IReviewPromptStore
    {
        ReviewPromptState Load();
        void Save(ReviewPromptState state);
    }

    public sealed class ReviewPrompt
    {
        private readonly IReviewPromptStore store;
        private readonly ReviewPromptState state;

        public ReviewPrompt(IReviewPromptStore store)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            state = store.Load() ?? new ReviewPromptState();
        }

        public int PlayDays => state.playDays;
        public int MissionsWon => state.missionsWon;
        public double ActiveMinutes => state.activeSeconds / 60.0;

        public bool PlayedEnough =>
            state.playDays >= ReviewRules.MinPlayDays &&
            state.missionsWon >= ReviewRules.MinMissionsWon &&
            state.activeSeconds >= ReviewRules.MinActivePlayMinutes * 60.0;

        public void MissionPlayed(DateTime localNow)
        {
            var day = localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (day == state.lastPlayDay)
                return;
            state.lastPlayDay = day;
            state.playDays++;
            store.Save(state);
        }

        public void AddActiveTime(double seconds)
        {
            if (seconds > 0)
                state.activeSeconds += seconds;
        }

        public void MissionEnded(bool won)
        {
            if (won)
                state.missionsWon++;
            store.Save(state);
        }

        public bool MayRequest(DateTime utcNow, string appVersion, bool purchaseInProgress)
        {
            if (purchaseInProgress || !PlayedEnough)
                return false;
            if (state.lastRequestVersion == appVersion && state.requestsThisVersion >= ReviewRules.MaxRequestsPerAppVersion)
                return false;
            return state.lastRequestUtcTicks == 0 ||
                   (utcNow - new DateTime(state.lastRequestUtcTicks, DateTimeKind.Utc)).TotalDays >= ReviewRules.MinDaysBetweenRequests;
        }

        public void RequestSent(DateTime utcNow, string appVersion)
        {
            state.requestsThisVersion = state.lastRequestVersion == appVersion ? state.requestsThisVersion + 1 : 1;
            state.lastRequestVersion = appVersion;
            state.lastRequestUtcTicks = utcNow.Ticks;
            store.Save(state);
        }
    }
}
