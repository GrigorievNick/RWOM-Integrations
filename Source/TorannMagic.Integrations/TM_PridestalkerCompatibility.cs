using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Compatibility
{
    internal static class TM_PridestalkerCompatibility
    {
        // Kure's 59 class traits historically duplicated degree 4's label and stats
        // under an unregistered degree 0. Retain the same Trait and all saved owners;
        // only repair degree 0 when the canonical degree 4 definition exists.
        private static readonly HashSet<string> KureDegree4Traits = new HashSet<string>(StringComparer.Ordinal)
        {
            "TM_Ambusher",
            "TM_Arbormancer",
            "TM_Architect",
            "TM_Aspirant",
            "TM_Atronach",
            "TM_Berserker",
            "TM_BlackMage",
            "TM_BlossomBlader",
            "TM_Bombardier",
            "TM_Chainwarden",
            "TM_Chef",
            "TM_Chempunk",
            "TM_ChromaMage",
            "TM_Cleric",
            "TM_Deadeye",
            "TM_Dragoon",
            "TM_Duskbringer",
            "TM_ElementalGunner",
            "TM_Explorer",
            "TM_Gadgeteer",
            "TM_Gambler",
            "TM_Guardian",
            "TM_Gunbreaker",
            "TM_Gunner",
            "TM_Gunslinger",
            "TM_Harbinger",
            "TM_Hawkeye",
            "TM_Holosmith",
            "TM_Keeper",
            "TM_MechHunter",
            "TM_Medic",
            "TM_Miner",
            "TM_Mystic",
            "TM_Ninja",
            "TM_Nomad",
            "TM_Oracle",
            "TM_Plaguedoctor",
            "TM_Pridestalker",
            "TM_Railbreaker",
            "TM_Ravenous",
            "TM_Reaper",
            "TM_RedMage",
            "TM_RuneKnight",
            "TM_Saboteur",
            "TM_Samurai",
            "TM_Scholar",
            "TM_Scion",
            "TM_Scrapper",
            "TM_Shadowbringer",
            "TM_Spellbreaker",
            "TM_Spellthief",
            "TM_Starseeker",
            "TM_Striker",
            "TM_SupportSpecialist",
            "TM_Thunderblessed",
            "TM_Troubadour",
            "TM_Warden",
            "TM_Warrior",
            "TM_WindMage",
        };

        internal static void Normalize(TraitDef def, ref int degree)
        {
            if (degree == 0 && def?.defName != null && KureDegree4Traits.Contains(def.defName)
                && def.degreeDatas?.Any(data => data.degree == 4) == true)
                degree = 4;
        }
    }

    [HarmonyPatch(typeof(Trait), MethodType.Constructor, new Type[] { typeof(TraitDef), typeof(int), typeof(bool) })]
    internal static class PridestalkerTraitConstructorPatch
    {
        private static void Prefix(TraitDef def, ref int degree) => TM_PridestalkerCompatibility.Normalize(def, ref degree);
    }

    [HarmonyPatch(typeof(Trait), nameof(Trait.ExposeData))]
    internal static class PridestalkerTraitLoadPatch
    {
        private static void Postfix(Trait __instance, ref int ___degree)
        {
            // Scribe_Defs resolves the def in this pass. Finish before the pawn's
            // PostLoadInit queries class identity; never reset progression data.
            if (Scribe.mode == LoadSaveMode.ResolvingCrossRefs)
                TM_PridestalkerCompatibility.Normalize(__instance.def, ref ___degree);
        }
    }

    [HarmonyPatch(typeof(ClassDefinitionCompatibility), nameof(ClassDefinitionCompatibility.CanonicalTraitDegree))]
    internal static class PridestalkerRosterDegreePatch
    {
        private static void Postfix(TraitDef trait, ref int __result) => TM_PridestalkerCompatibility.Normalize(trait, ref __result);
    }
}
