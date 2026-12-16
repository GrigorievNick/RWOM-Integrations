using System;
using System.Collections.Generic;
using System.Reflection;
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
        internal static readonly string[] GemDefNames =
        {
            "Diamond",
            "Ruby",
            "Sapphire"
        };

        /// <summary>
        /// Explicit implied recipeMaker defs generated from Items_MagicalImplants.xml that consume Jade.
        /// Patched post-DefGenerator when kikohi.jewelry is active so Diamond, Ruby, and Sapphire substitute 1:1.
        /// </summary>
        internal static readonly string[] ImpliedArcaneProstheticRecipeNames =
        {
            "Make_TM_ArcaneImplanter_Lesser",
            "Make_TM_RunicMageArm",
            "Make_TM_AetherMageArm",
            "Make_TM_RunicStriderLeg",
            "Make_TM_AetherStriderLeg",
            "Make_TM_ArcaneOculus",
            "Make_TM_SovereignOculus",
            "Make_TM_RunicSpine",
            "Make_TM_RunicHeart",
            "Make_TM_AetherLung",
            "Make_TM_AlchemicalLiver",
            "Make_TM_PurifierKidney"
        };

        private static readonly FieldInfo PremultipliedSmallIngredientsField =
            AccessTools.Field(typeof(RecipeDef), "premultipliedSmallIngredients");

        private sealed class State { public bool current; }
        private static readonly ConditionalWeakTable<Bill, State> states = new ConditionalWeakTable<Bill, State>();
        private static bool Prepare() => ModsConfig.IsActive("kikohi.jewelry");
        private static bool Applies(Bill bill) => bill?.recipe?.GetModExtension<JewelryRecipeExtension>() != null;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("kikohi.jewelry"))
                return;

            ApplyImpliedArcaneProstheticRecipes();

            MethodInfo resetDifficultyMethod = AccessTools.Method(
                typeof(RecipeDefGenerator),
                nameof(RecipeDefGenerator.ResetRecipeIngredientsForDifficulty));
            if (harmony != null && resetDifficultyMethod != null)
            {
                harmony.Patch(
                    resetDifficultyMethod,
                    postfix: new HarmonyMethod(typeof(JewelryBillMigration), nameof(OnResetRecipeIngredientsForDifficultyPostfix)));
            }
        }

        private static void OnResetRecipeIngredientsForDifficultyPostfix()
        {
            if (ModsConfig.IsActive("kikohi.jewelry"))
                ApplyImpliedArcaneProstheticRecipes();
        }

        internal static int ApplyImpliedArcaneProstheticRecipes()
        {
            ThingDef jade = DefDatabase<ThingDef>.GetNamedSilentFail("Jade");
            if (jade == null)
                return 0;

            var gems = new List<ThingDef>(GemDefNames.Length);
            for (int i = 0; i < GemDefNames.Length; i++)
            {
                ThingDef gem = DefDatabase<ThingDef>.GetNamedSilentFail(GemDefNames[i]);
                if (gem != null)
                    gems.Add(gem);
            }
            if (gems.Count == 0)
                return 0;

            ThingDef[] gemArr = gems.ToArray();
            int patched = 0;
            for (int i = 0; i < ImpliedArcaneProstheticRecipeNames.Length; i++)
            {
                RecipeDef recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(ImpliedArcaneProstheticRecipeNames[i]);
                if (recipe != null && ApplyGemAlternativesToRecipe(recipe, jade, gemArr))
                    patched++;
            }
            return patched;
        }

        internal static bool ApplyGemAlternativesToRecipe(RecipeDef recipe, ThingDef jade, ThingDef[] gems)
        {
            if (recipe?.ingredients == null || jade == null || gems == null || gems.Length == 0)
                return false;

            bool matchedJadeSlot = false;
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                IngredientCount ic = recipe.ingredients[i];
                if (ic?.filter == null || !ic.filter.Allows(jade))
                    continue;

                matchedJadeSlot = true;
                for (int g = 0; g < gems.Length; g++)
                {
                    if (gems[g] != null)
                        ic.filter.SetAllow(gems[g], allow: true);
                }
                TryRefreshFilterMetadata(ic.filter);
            }

            if (!matchedJadeSlot)
                return false;

            recipe.fixedIngredientFilter ??= new ThingFilter();
            recipe.defaultIngredientFilter ??= new ThingFilter();

            recipe.fixedIngredientFilter.SetAllow(jade, allow: true);
            recipe.defaultIngredientFilter.SetAllow(jade, allow: true);
            for (int g = 0; g < gems.Length; g++)
            {
                ThingDef gem = gems[g];
                if (gem == null) continue;
                recipe.fixedIngredientFilter.SetAllow(gem, allow: true);
                recipe.defaultIngredientFilter.SetAllow(gem, allow: true);
            }
            TryRefreshFilterMetadata(recipe.fixedIngredientFilter);
            TryRefreshFilterMetadata(recipe.defaultIngredientFilter);

            PremultipliedSmallIngredientsField?.SetValue(recipe, null);

            recipe.modExtensions ??= new List<DefModExtension>();
            if (!recipe.HasModExtension<JewelryRecipeExtension>())
                recipe.modExtensions.Add(new JewelryRecipeExtension());

            return true;
        }

        private static void TryRefreshFilterMetadata(ThingFilter filter)
        {
            if (filter == null) return;
            try
            {
                if (ThingCategoryNodeDatabase.initialized)
                    filter.RecalculateDisplayRootCategory();
            }
            catch
            {
            }
        }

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
