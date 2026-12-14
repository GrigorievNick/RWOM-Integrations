using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Integrations
{
    public sealed class JewelryRecipeExtension : DefModExtension { }

    [HarmonyPatch(typeof(Bill), nameof(Bill.ExposeData))]
    internal static class JewelryBillMigration
    {
        private sealed class State { public bool current; }
        private static readonly ConditionalWeakTable<Bill, State> states = new ConditionalWeakTable<Bill, State>();
        private static bool Prepare() => ModsConfig.IsActive("kikohi.jewelry");
        private static bool Applies(Bill bill) => bill?.recipe?.GetModExtension<JewelryRecipeExtension>() != null;

        private static void Postfix(Bill __instance)
        {
            if (!Applies(__instance)) return;
            var state = states.GetOrCreateValue(__instance);
            if (Scribe.mode == LoadSaveMode.Saving) state.current = true;
            Scribe_Values.Look(ref state.current, "rwomJewelryFilterVersion1", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                Migrate(__instance, state.current);
                state.current = true;
            }
        }

        internal static void Migrate(Bill bill, bool current)
        {
            // Old bills never needed an allowance for the formerly fixed jade slot.
            // Restore only jade; gems remain an explicit player choice on those bills.
            if (!current && Applies(bill) && bill.ingredientFilter != null)
            {
                var jade = DefDatabase<ThingDef>.GetNamedSilentFail("Jade");
                if (jade != null) bill.ingredientFilter.SetAllow(jade, true);
            }
        }
    }
}
