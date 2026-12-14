using System;
using System.Reflection;
using AbilityUser;
using HarmonyLib;
using Verse;

namespace TorannMagic.Compatibility
{
    // Compatibility with Markun's Spellbook (MRK.spellbook):
    // 1. Keeps RWoM's resource status bar (Gizmo_EnergyStatus: Mana, Stamina, Herbs, Chi, etc.)
    //    always on the main bar instead of being hidden when autoOtherGizmos is enabled.
    // 2. Classifies JecsLite Command_PawnAbility gizmos (all RWoM & Kure spells/martial abilities)
    //    as MagicBookGizmoKind.Ability rather than generic Target commands.
    // 3. Normalizes RWoM ability signatures to AbilityBarProfile.CanonicalKey(TMAbilityDef) so
    //    Spellbook custom groups and include/exclude rules survive spell rank upgrades (Base -> I -> II -> III).
    // 4. Resolves the exact owning Pawn for Command_PawnAbility during multi-pawn selection.
    internal static class SpellbookCompatHelper
    {
        internal const string PackageId = "MRK.spellbook";
        private static readonly Type SignatureType = AccessTools.TypeByName("MRK.Spellbook.MagicBookSignature");
        private static readonly Type KindEnumType = AccessTools.TypeByName("MRK.Spellbook.MagicBookGizmoKind");
        private static readonly object AbilityKindValue = KindEnumType != null ? Enum.ToObject(KindEnumType, 0) : null;

        internal static bool Active => ModsConfig.IsActive(PackageId) && SignatureType != null;
        internal static Type Signature => SignatureType;
        internal static object AbilityKind => AbilityKindValue;

        internal static bool TryExtractRWoMAbility(object source, out TMAbilityDef ability, out Pawn owner)
        {
            ability = null;
            owner = null;
            if (source is Command_PawnAbility cmd)
            {
                ability = (cmd.pawnAbility?.Def ?? cmd.verb?.Ability?.Def) as TMAbilityDef;
                owner = cmd.compAbilityUser?.Pawn ?? cmd.verb?.CasterPawn;
                return ability != null;
            }
            if (source is PawnAbility pa)
            {
                ability = pa.Def as TMAbilityDef;
                owner = pa.Pawn;
                return ability != null;
            }
            if (source is Verb_UseAbility verb)
            {
                ability = verb.Ability?.Def as TMAbilityDef;
                owner = verb.CasterPawn;
                return ability != null;
            }
            return false;
        }
    }

    [HarmonyPatch]
    internal static class SpellbookIsConfigurablePatch
    {
        private static bool Prepare() => SpellbookCompatHelper.Active && TargetMethod() != null;
        private static MethodBase TargetMethod() => AccessTools.Method(
            SpellbookCompatHelper.Signature, "IsConfigurable", new[] { typeof(Gizmo) });

        private static void Postfix(Gizmo gizmo, ref bool __result)
        {
            if (!__result || gizmo == null) return;
            if (gizmo.GetType().FullName == "TorannMagic.Gizmo_EnergyStatus")
                __result = false;
        }
    }

    [HarmonyPatch]
    internal static class SpellbookKindForPatch
    {
        private static bool Prepare() => SpellbookCompatHelper.Active && SpellbookCompatHelper.AbilityKind != null && TargetMethod() != null;
        private static MethodBase TargetMethod() => AccessTools.Method(
            SpellbookCompatHelper.Signature, "KindFor", new[] { typeof(Gizmo), typeof(string) });

        private static void Postfix(Gizmo gizmo, ref object __result)
        {
            if (SpellbookCompatHelper.TryExtractRWoMAbility(gizmo, out _, out _))
                __result = SpellbookCompatHelper.AbilityKind;
        }
    }

    [HarmonyPatch]
    internal static class SpellbookAbilityDefNamePatch
    {
        private static bool Prepare() => SpellbookCompatHelper.Active && TargetMethod() != null;
        private static MethodBase TargetMethod() => AccessTools.Method(
            SpellbookCompatHelper.Signature, "TryGetAbilityLikeDefName", new[] { typeof(object), typeof(string).MakeByRefType() });

        private static bool Prefix(object source, ref string defName, ref bool __result)
        {
            if (!SpellbookCompatHelper.TryExtractRWoMAbility(source, out var ability, out _)) return true;
            string canonical = AbilityBarProfile.CanonicalKey(ability);
            if (string.IsNullOrEmpty(canonical)) return true;
            defName = canonical;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class SpellbookAbilityOwnerPatch
    {
        private static bool Prepare() => SpellbookCompatHelper.Active && TargetMethod() != null;
        private static MethodBase TargetMethod() => AccessTools.Method(
            SpellbookCompatHelper.Signature, "TryGetAbilityLikeOwner", new[] { typeof(Gizmo), typeof(object).MakeByRefType() });

        private static bool Prefix(Gizmo gizmo, ref object owner, ref bool __result)
        {
            if (!SpellbookCompatHelper.TryExtractRWoMAbility(gizmo, out _, out var pawn) || pawn == null) return true;
            owner = pawn;
            __result = true;
            return false;
        }
    }
}
