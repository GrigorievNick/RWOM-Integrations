using System.Linq;
using HarmonyLib;
using Verse;

namespace TorannMagic.Integrations
{
    // XML PatchOperationFindMod runs before StaticConstructorOnStartup. Install
    // from the Mod constructor so old exact-name gates see the continued package.
    internal static class LegacyNameAlias
    {
        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(ModLister), nameof(ModLister.HasActiveModWithName)),
                postfix: new HarmonyMethod(typeof(LegacyNameAlias), nameof(Postfix)));
        }

        private static void Postfix(string name, ref bool __result)
        {
            if (__result || name != "A RimWorld of Magic") return;
            __result = ModLister.AllInstalledMods.Any(mod => mod.Active
                && mod.PackageIdPlayerFacing.Equals("Torann.ARimworldOfMagic", System.StringComparison.OrdinalIgnoreCase)
                && (mod.Name == "A RimWorld of Magic: Aetheric" || mod.Name == "A RimWorld of Magic (Continued)"));
        }
    }
}
