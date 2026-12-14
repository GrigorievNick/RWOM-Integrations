using AchievementsExpanded;
using Verse;

namespace TorannMagic.Achievements
{
    public sealed class RWoMMilestoneTracker : TrackerBase
    {
        public string milestone;
        private bool committed;
        public override string Key { get => "RWoMMilestone"; set { } }
        protected override string[] DebugText => new[] { milestone ?? "Unassigned", committed ? "Committed" : "Pending" };
        // Only a persisted gameplay receipt can finish delivery on load.
        public override bool UnlockOnStartup => committed;
        public RWoMMilestoneTracker() { }
        public RWoMMilestoneTracker(RWoMMilestoneTracker reference) : base(reference)
        {
            milestone = reference.milestone;
        }
        public bool Observe(string key, bool outcomeCommitted)
        {
            if (!outcomeCommitted || string.IsNullOrEmpty(milestone) || milestone != key) return false;
            committed = true;
            return true;
        }
        public override bool Trigger() => committed;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref milestone, "milestone");
            Scribe_Values.Look(ref committed, "committed", false);
        }
    }
}
