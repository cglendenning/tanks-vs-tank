using System;

namespace TreadShred.Progression
{
    public enum ReviveOutcome
    {
        Pending,
        Revived,
        Declined
    }

    public sealed class ReviveOffer
    {
        public ReviveOffer(int revivesUsed)
        {
            if (!ReviveRules.CanOffer(revivesUsed))
                throw new InvalidOperationException("No revive left in this mission.");
            Cost = ReviveRules.CostGems(revivesUsed);
            Remaining = ProgressionRules.ReviveOfferSeconds;
        }

        public int Cost { get; }
        public float Remaining { get; private set; }
        public ReviveOutcome Outcome { get; private set; } = ReviveOutcome.Pending;

        public int SecondsShown => (int)Math.Ceiling(Math.Max(0f, Remaining));

        public bool Tick(float seconds, bool purchaseOpen)
        {
            if (Outcome != ReviveOutcome.Pending)
                return false;
            if (!purchaseOpen)
                Remaining -= seconds;
            if (Remaining > 0f)
                return false;
            Outcome = ReviveOutcome.Declined;
            return true;
        }

        public bool Accept() => Close(ReviveOutcome.Revived);

        public bool Decline() => Close(ReviveOutcome.Declined);

        private bool Close(ReviveOutcome outcome)
        {
            if (Outcome != ReviveOutcome.Pending)
                return false;
            Outcome = outcome;
            return true;
        }
    }
}
