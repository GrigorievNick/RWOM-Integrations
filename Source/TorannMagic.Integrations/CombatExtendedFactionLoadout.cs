using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Integrations
{
    [HarmonyPatch(typeof(PawnWeaponGenerator), "TryGenerateWeaponFor")]
    [HarmonyAfter("CombatExtended.HarmonyCE")]
    internal static class CombatExtendedFactionLoadout
    {
        private static Type extensionType;
        private static Type ammoType;
        private static MethodInfo generateLoadout;
        private static PropertyInfo magazineCount;

        private static bool Prepare()
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return false;
            extensionType = AccessTools.TypeByName("CombatExtended.LoadoutPropertiesExtension");
            ammoType = AccessTools.TypeByName("CombatExtended.CompAmmoUser");
            if (extensionType == null || ammoType == null) return false;
            generateLoadout = AccessTools.Method(extensionType, "GenerateLoadoutFor", new[] { typeof(Pawn), typeof(float) });
            magazineCount = AccessTools.Property(ammoType, "CurMagCount");
            return generateLoadout != null && magazineCount?.PropertyType == typeof(int);
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Pawn pawn, PawnGenerationRequest request)
        {
            if (pawn?.kindDef?.defName != "TM_GuildStalker") return;
            var extension = pawn.kindDef.modExtensions?.Find(extensionType.IsInstanceOfType);
            var ammunition = pawn.equipment?.Primary?.AllComps?.Find(ammoType.IsInstanceOfType);
            if (extension == null || ammunition == null || (int)magazineCount.GetValue(ammunition) > 0) return;

            // Some CE builds do not run their loadout hook on this generation path.
            float biocodeChance = request.BiocodeWeaponChance > 0f ? request.BiocodeWeaponChance : pawn.kindDef.biocodeWeaponChance;
            generateLoadout.Invoke(extension, new object[] { pawn, biocodeChance });
        }
    }
}
