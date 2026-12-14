using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic.Integrations
{
    public partial class IntegrationSettings
    {
        public Dictionary<string, SuperSoldierWeaponCategory> weaponCategories = new();

        private void ExposeWeaponCategories()
        {
            // Persist names, not Def references: missing weapon mods must survive a reload.
            // Read strings before parsing so null/unknown/corrupt category values are harmless.
            if (Scribe.mode == LoadSaveMode.Saving || Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Dictionary<string, string> saved = weaponCategories?
                    .Where(pair => !string.IsNullOrEmpty(pair.Key) && WeaponSpecializationSettings.IsExplicit(pair.Value))
                    .ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
                List<string> keys = null, values = null;
                Scribe_Collections.Look(ref saved, "weaponCategories", LookMode.Value, LookMode.Value,
                    ref keys, ref values, logNullErrors: false);
                if (Scribe.mode == LoadSaveMode.LoadingVars)
                {
                    weaponCategories = new Dictionary<string, SuperSoldierWeaponCategory>();
                    if (saved != null)
                        foreach (var pair in saved)
                            if (!string.IsNullOrEmpty(pair.Key) && Enum.TryParse(pair.Value, out SuperSoldierWeaponCategory category) &&
                                WeaponSpecializationSettings.IsExplicit(category))
                                weaponCategories[pair.Key] = category;
                }
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                weaponCategories = weaponCategories?
                    .Where(pair => !string.IsNullOrEmpty(pair.Key) && WeaponSpecializationSettings.IsExplicit(pair.Value))
                    .ToDictionary(pair => pair.Key, pair => pair.Value) ?? new Dictionary<string, SuperSoldierWeaponCategory>();
        }
    }

    public static class WeaponSpecializationSettings
    {
        internal static bool IsExplicit(SuperSoldierWeaponCategory category) =>
            category >= SuperSoldierWeaponCategory.Disabled && category <= SuperSoldierWeaponCategory.Shotgun;

        public static SuperSoldierWeaponCategory Get(string defName)
        {
            var categories = IntegrationSettings.Current?.weaponCategories;
            return !string.IsNullOrEmpty(defName) && categories != null && categories.TryGetValue(defName, out var category) && IsExplicit(category)
                ? category : SuperSoldierWeaponCategory.Auto;
        }

        public static bool Set(string defName, SuperSoldierWeaponCategory category)
        {
            if (string.IsNullOrEmpty(defName) || IntegrationSettings.Current == null) return false;
            if (category == SuperSoldierWeaponCategory.Auto) return Reset(defName);
            if (!IsExplicit(category) || Get(defName) == category) return false;
            IntegrationSettings.Current.weaponCategories ??= new Dictionary<string, SuperSoldierWeaponCategory>();
            IntegrationSettings.Current.weaponCategories[defName] = category;
            return true;
        }

        public static bool Reset(string defName) => !string.IsNullOrEmpty(defName) &&
            IntegrationSettings.Current?.weaponCategories?.Remove(defName) == true;

        public static bool ResetAll()
        {
            var categories = IntegrationSettings.Current?.weaponCategories;
            if (categories == null || categories.Count == 0) return false;
            categories.Clear();
            return true;
        }
    }

    [HarmonyPatch(typeof(SuperSoldierWeapons), nameof(SuperSoldierWeapons.CategoryOverride))]
    internal static class WeaponSpecializationOverridePatch
    {
        private static void Postfix(ThingDef __0, ref SuperSoldierWeaponCategory __result) =>
            __result = WeaponSpecializationSettings.Get(__0?.defName);
    }
}
