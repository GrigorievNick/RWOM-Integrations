using System;
using HarmonyLib;
using TorannMagic.Compatibility;
using Verse;

namespace TorannMagic.Integrations
{
    [HarmonyPatch(typeof(OptionalCompatibility), nameof(OptionalCompatibility.SharesUnfinishedWork))]
    internal static class NoJobAuthorsAdapter
    {
        static Func<RecipeDef, bool> sharedAuthoring;

        static bool Prepare()
        {
            if (!ModsConfig.IsActive("doug.nojobauthors")) return false;
            var method = AccessTools.Method("NoJobAuthors.NJA_Features:ShouldUseSharedAuthoring", new[] { typeof(RecipeDef) });
            if (method != null)
                sharedAuthoring = (Func<RecipeDef, bool>)Delegate.CreateDelegate(typeof(Func<RecipeDef, bool>), method);
            // Older versions predate per-recipe settings and share all recipes.
            return AccessTools.TypeByName("NoJobAuthors.Mod_NoJobAuthors") != null;
        }

        static void Postfix(RecipeDef recipe, ref bool __result)
        {
            if (recipe != null) __result |= sharedAuthoring == null || sharedAuthoring(recipe);
        }
    }
}
