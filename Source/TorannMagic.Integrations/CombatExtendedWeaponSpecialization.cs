using System;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new[] { typeof(Thing), typeof(bool), typeof(int) })]
    internal static class CombatExtendedWeaponSpecialization
    {
        private delegate bool WeaponProfile(ThingWithComps weapon, out string school, out int rank);

        private static readonly WeaponProfile TryGetProfile = AccessTools.MethodDelegate<WeaponProfile>(
            AccessTools.Method(typeof(SuperSoldierWeapons).Assembly.GetType("TorannMagic.ClassProgression.SuperSoldierWeaponProfile"), "TryGet"));
        private static Type ceVerb;
        private static StatDef burstCount;
        private static StatDef burstInterval;
        private static AccessTools.FieldRef<object, float> shotDistance;
        private static AccessTools.FieldRef<object, float> aimingSway;

        private static bool Prepare()
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return false;
            ceVerb = AccessTools.TypeByName("CombatExtended.Verb_LaunchProjectileCE");
            if (ceVerb == null || !typeof(Verb).IsAssignableFrom(ceVerb)) return false;
            burstCount = DefDatabase<StatDef>.GetNamedSilentFail("BurstShotCount");
            burstInterval = DefDatabase<StatDef>.GetNamedSilentFail("TicksBetweenBurstShots");
            return burstCount != null || burstInterval != null;
        }

        private static void Postfix(Thing thing, StatDef ___stat, ref float __result)
        {
            if (___stat == null || (___stat != burstCount && ___stat != burstInterval) ||
                thing is not ThingWithComps weapon ||
                !ceVerb.IsAssignableFrom(weapon.def?.Verbs?.Find(verb => verb?.isPrimary == true)?.verbClass)) return;

            // Keep CE's cached baseline independent of the current owner's rank.
            // Zero falls back to the verb's fields, which Content already enhances.
            __result = ___stat == burstCount ? AdjustBurstCount(weapon, __result) : AdjustBurstInterval(weapon, __result);
        }

        internal static void InstallAccuracy(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;
            var launcher = AccessTools.TypeByName("CombatExtended.Verb_LaunchProjectileCE");
            var report = launcher == null ? null : AccessTools.DeclaredMethod(launcher, "ShiftVecReportFor", new[] { typeof(LocalTargetInfo), typeof(IntVec3) });
            if (report?.ReturnType.IsClass != true) return;
            var distance = AccessTools.Field(report.ReturnType, "shotDist");
            var sway = AccessTools.Field(report.ReturnType, "swayDegrees");
            if (distance?.FieldType != typeof(float) || sway?.FieldType != typeof(float)) return;
            shotDistance = AccessTools.FieldRefAccess<object, float>(distance);
            aimingSway = AccessTools.FieldRefAccess<object, float>(sway);
            harmony.Patch(report, postfix: new HarmonyMethod(typeof(CombatExtendedWeaponSpecialization), nameof(ApplyAccuracy)));
        }

        private static void ApplyAccuracy(Verb __instance, object __result)
        {
            if (__result == null || !TryGetProfile(__instance.EquipmentSource, out string school, out int rank) || rank <= 0) return;
            // Training steadies the shooter. CE still owns the cartridge's intrinsic spread and recoil.
            aimingSway(__result) /= AccuracyFactor(school, rank, shotDistance(__result));
        }

        private static float AccuracyFactor(string school, int rank, float distance)
        {
            // Use the same distance breakpoints as VerbProperties.GetHitChanceFactor.
            float touch = SuperSoldierWeapons.StatFactor(school, rank, StatDefOf.AccuracyTouch);
            float close = SuperSoldierWeapons.StatFactor(school, rank, StatDefOf.AccuracyShort);
            if (distance <= 12f) return Mathf.Lerp(touch, close, (distance - 3f) / 9f);
            float medium = SuperSoldierWeapons.StatFactor(school, rank, StatDefOf.AccuracyMedium);
            if (distance <= 25f) return Mathf.Lerp(close, medium, (distance - 12f) / 13f);
            float far = SuperSoldierWeapons.StatFactor(school, rank, StatDefOf.AccuracyLong);
            return Mathf.Lerp(medium, far, (distance - 25f) / 15f);
        }

        internal static float AdjustBurstCount(ThingWithComps weapon, float value)
        {
            if (value < 2f || !TryGetProfile(weapon, out string school, out int rank)) return value;
            float factor = SuperSoldierWeapons.BurstCountFactor(school, rank);
            return factor == 1f ? value : Mathf.RoundToInt(value * factor);
        }

        internal static float AdjustBurstInterval(ThingWithComps weapon, float value) =>
            value > 0f && TryGetProfile(weapon, out string school, out int rank) && rank > 0
                ? Mathf.Max(1, Mathf.RoundToInt(value * SuperSoldierWeapons.BurstIntervalFactor(school, rank))) : value;
    }
}
