using System;
using System.Collections.Generic;
using System.Reflection;
using AbilityUser;
using HarmonyLib;
using Verse;

namespace TorannMagic.Compatibility
{
    // Kure's XML-only custom classes reuse generic JecsLite and RWoM carriers
    // with flyOverhead=true for local buffs, heals, stances, melee strikes and
    // short-range effects. Extend Content's local-impact policy for Kure's
    // indoor-safe carriers while keeping genuinely sky-only / orbital / aerial
    // bombardment abilities blocked under thick mountain roofs.
    [HarmonyPatch]
    internal static class KureChefRoofPatch
    {
        private static readonly HashSet<string> LegacyChefIndoorDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "Projectile_PlatedFood",
            "Projectile_Coffee",
            "Projectile_RedPepper"
        };

        private static readonly HashSet<string> SkyOnlyKureDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "Projectile_TargetMarker",
            "Projectile_Daybreak",
            "Projectile_Balefire",
            "Projectile_ThunderCall",
            "Projectile_Levinflight",
            "Projectile_SpiralDiveA",
            "Projectile_OrbitalEMP",
            "Projectile_LivingArtillery",
            "Projectile_Stardiver",
            "Projectile_WallDrop",
            "Projectile_WallDrop_I",
            "Projectile_WallDrop_II",
            "Projectile_WallDrop_III"
        };

        private static readonly HashSet<Type> SkyOnlyProjectileTypes = new HashSet<Type>
        {
            typeof(Projectile_OrbitalStrike),
            typeof(Projectile_HolyWrath),
            typeof(Projectile_Firestorm),
            typeof(Projectile_ThunderStrike)
        };

        private static MethodBase TargetMethod() => AccessTools.Method(
            typeof(TMAbilityDef).Assembly.GetType("TorannMagic.Compatibility.AbilityImpactRoofPolicy"),
            "IsIndoorEffect", new[] { typeof(Projectile_AbilityBase) });

        private static bool Prepare() => ModsConfig.IsActive("Kure.AROM") && TargetMethod() != null;

        internal static bool IsKureProjectile(Projectile_AbilityBase projectile)
        {
            string packageId = projectile?.def?.modContentPack?.PackageId;
            if (!string.IsNullOrEmpty(packageId) && packageId.Equals("kure.arom", StringComparison.OrdinalIgnoreCase))
                return true;
            string abPackageId = projectile?.localAbilityDef?.modContentPack?.PackageId;
            return !string.IsNullOrEmpty(abPackageId) && abPackageId.Equals("kure.arom", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsSkyOnlyKureProjectile(Projectile_AbilityBase projectile)
        {
            if (projectile == null) return false;
            if (SkyOnlyProjectileTypes.Contains(projectile.GetType())) return true;
            string defName = projectile.def?.defName;
            return !string.IsNullOrEmpty(defName) && SkyOnlyKureDefs.Contains(defName);
        }

        private static void Postfix(Projectile_AbilityBase projectile, ref bool __result)
        {
            if (!(projectile?.localAbilityDef is TMAbilityDef)) return;
            string defName = projectile.def?.defName;
            if (IsKureProjectile(projectile))
            {
                if (IsSkyOnlyKureProjectile(projectile))
                {
                    __result = false;
                    return;
                }
                __result = true;
                return;
            }
            if (!__result && !string.IsNullOrEmpty(defName) && LegacyChefIndoorDefs.Contains(defName))
                __result = true;
        }
    }
}
