using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace TorannMagic.Integrations
{
    public static class SidearmsAdapter
    {
        private static bool warnedAboutUnsupportedApi;
        private static bool? availableCached;
        public static bool IsMemoryType(Type type) => type?.FullName == "SimpleSidearms.rimworld.CompSidearmMemory" || type?.FullName == "Dreadarm.SimpleSidearms.Rimworld.CompSidearmMemory";
        public static bool Available => availableCached ??= (AccessTools.TypeByName("SimpleSidearms.rimworld.CompSidearmMemory") != null || AccessTools.TypeByName("Dreadarm.SimpleSidearms.Rimworld.CompSidearmMemory") != null);

        public static void ClearWeaponMemory(Pawn pawn)
        {
            if (pawn?.equipment == null)
                return;

            // Sidearms is optional. Inspect the component supplied by the running mod,
            // rather than linking the obsolete Sidearms assembly shipped with old builds.
            var memory = pawn.AllComps?.FirstOrDefault(comp =>
                IsMemoryType(comp.GetType()));
            if (memory == null)
                return;

            var type = memory.GetType();
            var remembered = AccessTools.Property(type, "RememberedWeapons");
            var forget = AccessTools.GetDeclaredMethods(type).FirstOrDefault(method =>
                method.Name == "ForgetSidearmMemory" && method.GetParameters().Length == 1);
            var pairType = forget?.GetParameters()[0].ParameterType;
            var thingField = pairType == null ? null : AccessTools.Field(pairType, "thing");
            var pairConstructor = pairType?.GetConstructor(new[] { typeof(ThingDef), typeof(ThingDef) });
            if (remembered == null || forget == null || thingField == null || pairConstructor == null)
            {
                WarnAboutUnsupportedApi();
                return;
            }

            try
            {
                var list = remembered.GetValue(memory) as IList;
                var weapons = list?.Cast<object>().ToArray();
                if (weapons == null)
                    return;

                var argumentType = forget.GetParameters()[0].ParameterType;
                if (weapons.Any(weapon => weapon != null && !argumentType.IsInstanceOfType(weapon)))
                {
                    WarnAboutUnsupportedApi();
                    return;
                }

                bool Proxy(object pair) => thingField.GetValue(pair) is ThingDef def &&
                    (def.defName.StartsWith("TM_PistolSpec_Base", StringComparison.Ordinal) ||
                     def.defName.StartsWith("TM_RifleSpec_Base", StringComparison.Ordinal) ||
                     def.defName.StartsWith("TM_ShotgunSpec_Base", StringComparison.Ordinal));
                object Pair(ThingWithComps weapon) => pairConstructor.Invoke(new object[] { weapon.def, weapon.Stuff });
                var carried = pawn.equipment.AllEquipmentListForReading.Concat(
                    pawn.inventory?.innerContainer?.OfType<ThingWithComps>() ?? Enumerable.Empty<ThingWithComps>()).Select(Pair).ToArray();
                var obsolete = weapons.Where(w => w != null && Proxy(w) && !carried.Contains(w)).ToArray();
                var preferences = new[] { "ForcedWeapon", "ForcedWeaponWhileDrafted", "PreferredMeleeWeapon", "DefaultRangedWeapon" }
                    .Select(name => AccessTools.Property(type, name)).Where(p => p?.CanRead == true && p.CanWrite && obsolete.Contains(p.GetValue(memory))).ToArray();
                // Forget only vanished RWoM proxies. Missing ordinary weapons are a deliberate
                // retrieval loadout, not stale data; rebuilding the entire list discards it.
                foreach (var weapon in obsolete)
                    forget.Invoke(memory, new[] { weapon });
                if (pawn.equipment.Primary is ThingWithComps primary)
                {
                    var replacement = Pair(primary);
                    if (!list.Contains(replacement)) list.Add(replacement);
                    foreach (var preference in preferences) preference.SetValue(memory, replacement);
                }
            }
            catch (TargetInvocationException exception)
            {
                Log.Warning("[A RimWorld of Magic] Simple Sidearms weapon memory update failed: " + exception.InnerException);
            }
        }

        private static void WarnAboutUnsupportedApi()
        {
            if (warnedAboutUnsupportedApi)
                return;
            warnedAboutUnsupportedApi = true;
            Log.Warning("[A RimWorld of Magic] The loaded Simple Sidearms weapon memory API is unsupported; skipping memory updates.");
        }
    }
}
