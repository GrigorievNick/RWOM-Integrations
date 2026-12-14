using System.Reflection;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Integrations
{
    public static class GizmoFinderAdapter
    {
        internal const string PackageId = "b4ttl3m3ds.gizmofinder";
        internal static MethodInfo MatchMethod => AccessTools.Method(
            AccessTools.TypeByName("b4ttl3m3ds.gizmofinder.Core.GizmoFilter"), "Matches",
            new[] { typeof(Gizmo), typeof(QuickSearchFilter) });

        public static bool Available() => ModsConfig.IsActive(PackageId) && MatchMethod?.ReturnType == typeof(bool);

        private static TMAbilityDef Spell(Command command) =>
            (command as Command_PawnAbility)?.pawnAbility?.Def as TMAbilityDef;

        private static MethodInfo ResolveRWoMDelegate(Command command)
        {
            MethodInfo m = (command as Command_Action)?.action?.Method
                ?? (command as Command_Toggle)?.toggleAction?.Method
                ?? (command as Command_Target)?.action?.Method;
            return m?.DeclaringType?.Assembly == typeof(TMAbilityDef).Assembly ? m : null;
        }

        public static bool MatchesExtra(Command command, QuickSearchFilter filter, IntegrationSettings settings)
        {
            if (command == null || filter == null || settings == null) return false;
            if (command is Command_PawnAbility)
            {
                var spell = Spell(command);
                if (spell == null) return false;
                // Preserve the original caption as an alias when the user changes display mode.
                return (!string.IsNullOrEmpty(command.defaultLabel) && filter.Matches(command.defaultLabel))
                    || (settings.searchSpellNames && !string.IsNullOrEmpty(spell.label) && filter.Matches(spell.LabelCap))
                    || (settings.searchDefNames && !string.IsNullOrEmpty(spell.defName) && filter.Matches(spell.defName));
            }

            var rwomMethod = ResolveRWoMDelegate(command);
            if (rwomMethod == null) return false;
            string ownerName = rwomMethod.DeclaringType?.Name;
            return (!string.IsNullOrEmpty(command.defaultLabel) && filter.Matches(command.defaultLabel))
                || (settings.searchSpellNames && !string.IsNullOrEmpty(command.defaultDesc) && filter.Matches(command.defaultDesc))
                || (settings.searchDefNames && !string.IsNullOrEmpty(ownerName) && filter.Matches(ownerName));
        }

        public static string DisplayLabel(Command command, string original, IntegrationSettings settings)
        {
            var spell = Spell(command);
            if (spell == null || settings == null || string.IsNullOrEmpty(spell.label)) return original;
            switch (settings.labelMode)
            {
                case SpellLabelMode.SpellName: return spell.LabelCap;
                case SpellLabelMode.SpellNameAndId: return spell.LabelCap + " [" + spell.defName + "]";
                default: return original;
            }
        }
    }

    [HarmonyPatch]
    internal static class GizmoFinderSearchPatch
    {
        private static bool Prepare() => GizmoFinderAdapter.Available();
        private static MethodBase TargetMethod() => GizmoFinderAdapter.MatchMethod;
        private static void Postfix(Gizmo gizmo, QuickSearchFilter filter, ref bool __result)
        {
            if (!__result && gizmo is Command command)
                __result = GizmoFinderAdapter.MatchesExtra(command, filter, IntegrationSettings.Current);
        }
    }

    [HarmonyPatch(typeof(Command), nameof(Command.Label), MethodType.Getter)]
    internal static class GizmoFinderLabelPatch
    {
        private static bool Prepare() => GizmoFinderAdapter.Available();
        private static void Postfix(Command __instance, ref string __result)
            => __result = GizmoFinderAdapter.DisplayLabel(__instance, __result, IntegrationSettings.Current);
    }
}
