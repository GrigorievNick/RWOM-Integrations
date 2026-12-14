using System;
using HarmonyLib;
using RimWorld;
using TorannMagic;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), new[] { typeof(Thing), typeof(bool), typeof(int) })]
    internal static class CombatExtendedMarkIV
    {
        private static StatDef spread;
        private static StatDef sway;
        private static Type ceVerb;
        private static Func<Building_TechnoTurret, int> power;

        private static bool Prepare()
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return false;
            ceVerb = AccessTools.TypeByName("CombatExtended.Verb_ShootCE");
            spread = DefDatabase<StatDef>.GetNamedSilentFail("ShotSpread");
            sway = DefDatabase<StatDef>.GetNamedSilentFail("SwayFactor");
            var getter = AccessTools.PropertyGetter(typeof(Building_TechnoTurret), "SkillPower");
            if (ceVerb == null || spread == null || sway == null || getter == null) return false;
            power = AccessTools.MethodDelegate<Func<Building_TechnoTurret, int>>(getter);
            return true;
        }

        private static void Postfix(Thing thing, StatDef ___stat, ref float __result)
        {
            if (___stat != spread && ___stat != sway) return;
            var verb = thing.TryGetComp<CompEquippable>()?.PrimaryVerb;
            if (verb?.caster is Building_TechnoTurret turret && ceVerb.IsInstanceOfType(verb))
                __result *= 1f - .03f * Mathf.Clamp(power(turret), 0, 5);
        }
    }
}
