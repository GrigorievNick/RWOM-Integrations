using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using TorannMagic.SpellItems;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class SmithingAdapter
    {
        static FieldInfo outputDef;
        static MethodInfo nativeRecipe;
        static PropertyInfo allModels;
        static FieldInfo nativeSmithing, supportsRefinement, preserveOriginalBehaviour;
        static readonly HashSet<object> reviewedModels = new HashSet<object>();
        static int modelCount = -1;

        internal static void Install(Harmony harmony)
        {
            var imports = AccessTools.TypeByName("RICS.RuntimeEquipmentImports");
            if (imports == null) return;
            var model = AccessTools.TypeByName("RICS.RICSModelDef");
            if (model == null) return;
            var gate = AccessTools.Method(imports, "CraftGate", new[] { model, typeof(Pawn), typeof(string).MakeByRefType(), typeof(bool) });
            outputDef = AccessTools.Field(model, "outputDef");
            nativeRecipe = AccessTools.Method(imports, "NativeRecipe", new[] { typeof(ThingDef) });
            if (gate == null || outputDef == null || nativeRecipe == null)
            {
                Log.Warning("[RWoM Integrations] Unsupported Smithing Framework creation API; spell knowledge adapter not installed.");
                return;
            }
            harmony.Patch(gate, postfix: new HarmonyMethod(typeof(SmithingAdapter), nameof(CreationKnowledge)));
            var canImport = AccessTools.Method(imports, "CanImport", new[] { typeof(Thing) });
            var canSelect = AccessTools.Method("RICS.SmithingTargetAccess:CanSelect", new[] { typeof(Thing), typeof(Map) });
            if (canImport != null) harmony.Patch(canImport, postfix: new HarmonyMethod(typeof(SmithingAdapter), nameof(PersistentEquipmentOnly)));
            if (canSelect != null) harmony.Patch(canSelect, postfix: new HarmonyMethod(typeof(SmithingAdapter), nameof(PersistentEquipmentOnly)));
            allModels = AccessTools.Property(typeof(DefDatabase<>).MakeGenericType(model), "AllDefsListForReading");
            nativeSmithing = AccessTools.Field(model, "nativeSmithing");
            supportsRefinement = AccessTools.Field(model, "supportsRefinement");
            preserveOriginalBehaviour = AccessTools.Field(model, "preserveOriginalBehaviour");
            if (allModels != null && nativeSmithing != null && supportsRefinement != null && preserveOriginalBehaviour != null)
            {
                var initialize = AccessTools.Method(imports, "Initialize");
                if (initialize != null)
                {
                    harmony.Patch(initialize, postfix: new HarmonyMethod(typeof(SmithingAdapter), nameof(ReviewNativeModels)));
                }
                ReviewNativeModels();
            }
        }

        static void ReviewNativeModels()
        {
            var models = allModels.GetValue(null) as IList;
            if (models == null || models.Count == modelCount) return;
            modelCount = models.Count;
            foreach (var model in models)
            {
                if (!reviewedModels.Add(model) || !(bool)preserveOriginalBehaviour.GetValue(model)) continue;
                var source = outputDef.GetValue(model) as ThingDef;
                if (source == null || !string.Equals(source.modContentPack?.PackageIdPlayerFacing,
                    "Torann.ARimworldOfMagic", System.StringComparison.OrdinalIgnoreCase)
                    || source.HasComp(typeof(CompTechnoWeaponCopy))
                    || (!source.IsWeapon && !source.IsApparel)
                    || (source.recipeMaker == null && nativeRecipe.Invoke(null, new object[] { source }) == null)) continue;
                // The vendor's native equipment path applies rank effects without
                // replacing the original verbs, spell components or enchantments.
                nativeSmithing.SetValue(model, true);
                supportsRefinement.SetValue(model, true);
            }
        }

        static void PersistentEquipmentOnly(Thing __0, ref bool __result)
        {
            // A technomancer copy remains owned by its ability lifecycle. Never
            // offer it as a forge target, including copies imported in old saves.
            if (__result && __0?.TryGetComp<CompTechnoWeaponCopy>() != null) __result = false;
        }

        static void CreationKnowledge(object __0, Pawn __1, ref string __2, bool __3, ref bool __result)
        {
            // Null crafter is the queue preview. Validate the actual worker at CanWork;
            // refitting/refining an existing item is not creating a new spell item.
            if (!__result || __0 == null) return;
            var source = outputDef.GetValue(__0) as ThingDef;
            if (source?.HasComp(typeof(CompTechnoWeaponCopy)) == true)
            {
                // Recheck old pending orders too, without cancelling their escrow
                // or touching an already committed transaction's recovery path.
                __result = false;
                __2 = "RICS_ImportUnsupported".Translate();
                return;
            }
            if (!__3 || __1 == null) return;
            var recipe = nativeRecipe.Invoke(null, new object[] { source }) as RecipeDef;
            var requirement = recipe?.GetModExtension<SpellItemRecipeRequirement>();
            if (requirement == null || requirement.Allows(__1)) return;
            __result = false;
            __2 = "TM_SpellItem_RequiredKnowledge".Translate(requirement.requiredSpell?.label ?? "?", recipe.LabelCap);
        }
    }
}
