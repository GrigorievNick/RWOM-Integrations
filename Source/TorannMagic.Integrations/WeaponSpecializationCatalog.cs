using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.Integrations
{
    public sealed class WeaponSpecializationEntry
    {
        public readonly ThingDef Definition;
        public readonly string Label, DefName, ModName, ModId;

        public WeaponSpecializationEntry(ThingDef definition)
        {
            Definition = definition;
            DefName = definition?.defName ?? "";
            Label = definition?.LabelCap.ToString() ?? DefName;
            ModName = definition?.modContentPack?.Name ?? "";
            ModId = definition?.modContentPack?.PackageIdPlayerFacing ?? definition?.modContentPack?.PackageId ?? "";
        }
    }

    public static class WeaponSpecializationCatalog
    {
        internal static bool Eligible(ThingDef definition)
        {
            if (definition == null || string.IsNullOrEmpty(definition.defName) || definition.category != ThingCategory.Item ||
                definition.equipmentType != EquipmentType.Primary ||
                definition.defName.Contains("Spec_Base", StringComparison.Ordinal) ||
                definition.defName.StartsWith("TM_TechnoWeapon_Base", StringComparison.Ordinal) ||
                definition.comps?.Any(comp => comp?.compClass != null && typeof(CompTechnoWeaponCopy).IsAssignableFrom(comp.compClass)) == true ||
                (definition.thingClass != null && typeof(Thing_TechnoWeaponCopy).IsAssignableFrom(definition.thingClass))) return false;
            // IsRangedWeapon's native scan dereferences sparse entries; require a
            // safe ranged entry first, and avoid that scan only for malformed lists.
            var verbs = definition.Verbs;
            return verbs != null && verbs.Any(verb => verb?.verbClass != null && !verb.IsMeleeAttack) &&
                (verbs.Any(verb => verb == null) || definition.IsRangedWeapon);
        }

        public static List<WeaponSpecializationEntry> Entries() => DefDatabase<ThingDef>.AllDefsListForReading
            .Where(Eligible).Select(definition => new WeaponSpecializationEntry(definition))
            .OrderBy(entry => entry.Label, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(entry => entry.DefName, StringComparer.Ordinal).ToList();

        public static List<WeaponSpecializationEntry> Filter(IEnumerable<WeaponSpecializationEntry> entries, string search, string modId)
        {
            search = search?.Trim() ?? "";
            return (entries ?? Enumerable.Empty<WeaponSpecializationEntry>()).Where(entry => entry != null &&
                (string.IsNullOrEmpty(modId) || string.Equals(entry.ModId, modId, StringComparison.OrdinalIgnoreCase)) &&
                (search.Length == 0 || Contains(entry.Label, search) || Contains(entry.DefName, search) ||
                 Contains(entry.ModName, search) || Contains(entry.ModId, search))).ToList();
        }

        private static bool Contains(string value, string search) => value?.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
