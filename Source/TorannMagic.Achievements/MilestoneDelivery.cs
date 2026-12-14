using System;
using AchievementsExpanded;
using Verse;

namespace TorannMagic.Achievements
{
    internal static class MilestoneDelivery
    {
        internal static void Committed(string milestone)
        {
            if (Current.Game == null || Scribe.mode != LoadSaveMode.Inactive) return;
            try
            {
                // The host supplies only locked cards and owns the saved unlock/points.
                foreach (var card in AchievementPointManager.GetCards<RWoMMilestoneTracker>())
                    if (card.tracker is RWoMMilestoneTracker tracker && tracker.Observe(milestone, true))
                        card.UnlockCard();
            }
            catch (Exception error)
            {
                // Optional UI/reward failures must not roll back a paid gameplay action.
                Log.Warning("[RWoM Integrations] Achievement delivery failed for " + milestone + ": " + error);
            }
        }
    }
}
