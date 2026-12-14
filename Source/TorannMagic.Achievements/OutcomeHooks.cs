using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using TorannMagic.ClassProgression;
using TorannMagic.Odyssey;
using Verse;

namespace TorannMagic.Achievements
{
    public static class OutcomeAdmission
    {
        public static bool Rebirth(bool wasCompleted, bool completed, bool paid, bool player, string result)
            => !wasCompleted && completed && paid && player && result == "ConvertedHeld";
        public static bool Ship(bool wasSpawned, bool spawned, bool magical, bool player, bool odyssey)
            => !wasSpawned && spawned && magical && player && odyssey;
    }

    [HarmonyPatch]
    internal static class SpiritOutcomeHook
    {
        private static readonly Type owner = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.SpiritRebirthRitualTransaction", false);
        private static readonly PropertyInfo completed = owner != null ? AccessTools.Property(owner,"Completed") : null;
        private static readonly PropertyInfo paid = owner != null ? AccessTools.Property(owner,"Paid") : null;
        private static readonly PropertyInfo original = owner != null ? AccessTools.Property(owner,"Original") : null;
        private static bool Prepare() => owner != null && completed != null && paid != null && original != null && TargetMethod() != null;
        private static MethodBase TargetMethod() => owner != null ? AccessTools.Method(owner,"Resume") : null;
        private static void Prefix(object __instance, out bool __state)
        {
            __state = true;
            try { __state = (bool)completed.GetValue(__instance); }
            catch(Exception error) { Log.Warning("[RWoM Integrations] Rebirth achievement snapshot failed: " + error); }
        }
        private static void Postfix(object __instance, object __result, bool __state)
        {
            if (Current.Game == null || Scribe.mode != LoadSaveMode.Inactive) return;
            try
            {
                var pawn = original.GetValue(__instance) as Pawn;
                if (OutcomeAdmission.Rebirth(__state, (bool)completed.GetValue(__instance), (bool)paid.GetValue(__instance),
                    pawn?.Faction == Faction.OfPlayer, __result?.ToString())) MilestoneDelivery.Committed("rebirth");
            }
            catch(Exception error) { Log.Warning("[RWoM Integrations] Rebirth achievement failed: " + error); }
        }
    }

    [HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.TravelTo))]
    internal static class ShipOutcomeHook
    {
        private static void Prefix(Gravship gravship, out bool __state) => __state = gravship?.Spawned != false;
        private static void Postfix(Gravship gravship, bool __state)
        {
            if (Current.Game == null || Scribe.mode != LoadSaveMode.Inactive) return;
            try
            {
                if (OutcomeAdmission.Ship(__state, gravship?.Spawned == true, gravship?.Engine is Building_MagicalGravEngine,
                    gravship?.Faction == Faction.OfPlayer, ModsConfig.OdysseyActive)) MilestoneDelivery.Committed("ship");
            }
            catch(Exception error) { Log.Warning("[RWoM Integrations] Ship achievement failed: " + error); }
        }
    }

    [StaticConstructorOnStartup]
    internal static class AchievementStartup
    {
        static AchievementStartup()
        {
            try
            {
                new Harmony("huginn.rwom.integrations.achievements").PatchAll(typeof(AchievementStartup).Assembly);
            }
            catch (Exception ex)
            {
                Log.Error("[RWoM Integrations] Achievements hooks failed to initialize: " + ex);
            }
        }
    }
}
