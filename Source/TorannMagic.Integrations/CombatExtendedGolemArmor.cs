using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using TorannMagic.TMDefs;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedGolemArmor
    {
        internal const float SharpScale = 19f / 1.8f;
        internal const float BluntScale = 38f / 1.8f;
        private static readonly HashSet<StatModifier> ConvertedModifiers = new HashSet<StatModifier>();

        internal static void Install()
        {
            if (ModsConfig.IsActive("CETeam.CombatExtended"))
                LongEventHandler.ExecuteWhenFinished(ConvertUpgradeArmor);
        }

        internal static void ConvertUpgradeArmor()
        {
            ApplyColonyAtlasArmorScale(SharpScale, BluntScale);

            var golemHediffs = DefDatabase<TM_GolemUpgradeDef>.AllDefsListForReading
                .Where(upgrade => upgrade?.modContentPack != null && upgrade.hediff != null &&
                    upgrade.modContentPack == upgrade.hediff.modContentPack &&
                    IsRWoMPackage(upgrade.modContentPack.PackageId))
                .Select(upgrade => upgrade.hediff);

            var pawnAndSpellHediffs = DefDatabase<HediffDef>.AllDefsListForReading
                .Where(hediff => hediff?.modContentPack != null && IsRWoMPackage(hediff.modContentPack.PackageId));

            var offsets = golemHediffs.Concat(pawnAndSpellHediffs).Distinct()
                .SelectMany(hediff => hediff.stages ?? Enumerable.Empty<HediffStage>())
                .SelectMany(stage => stage.statOffsets ?? Enumerable.Empty<StatModifier>())
                .Where(offset => offset != null);

            foreach (var offset in offsets)
            {
                ConvertStatModifierOnce(offset);
            }
        }

        internal static bool ConvertStatModifierOnce(StatModifier offset)
        {
            if (offset?.stat == null)
                return false;
            bool isSharp = offset.stat == StatDefOf.ArmorRating_Sharp || offset.stat.defName == "ArmorRating_Sharp";
            bool isBlunt = !isSharp && (offset.stat == StatDefOf.ArmorRating_Blunt || offset.stat.defName == "ArmorRating_Blunt");
            if (!isSharp && !isBlunt)
                return false;
            if (!ConvertedModifiers.Add(offset))
                return false;
            // Use the slope of the same CE race armor curves as GolemCombat.xml for incremental protection.
            if (isSharp) offset.value *= SharpScale;
            else offset.value *= BluntScale;
            return true;
        }

        internal static void ApplyColonyAtlasArmorScale(float sharpScale, float bluntScale)
        {
            var atlasPart = typeof(TMAbilityDef).Assembly.GetType("TorannMagic.ColonyAtlas.StatPart_ColonyAtlas", false);
            if (atlasPart == null) return;
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            atlasPart.GetField("ArmorSharpScale", flags)?.SetValue(null, sharpScale);
            atlasPart.GetField("ArmorBluntScale", flags)?.SetValue(null, bluntScale);
        }

        private static bool IsRWoMPackage(string packageId)
            => !string.IsNullOrEmpty(packageId) &&
               (packageId.Equals("torann.arimworldofmagic", StringComparison.OrdinalIgnoreCase) ||
                packageId.StartsWith("torann.arimworldofmagic.", StringComparison.OrdinalIgnoreCase));
    }
}
