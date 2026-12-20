using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Optional compatibility integration for Alpha Books (sarg.alphabooks).
    ///
    /// Note: RWoM's true Verse.Book items (TM_Grimoire, TM_CombatManual) inherit BookBase
    /// and belong to ThingCategoryDef Books, so Alpha Books already places them inside
    /// ruined bookcases and plinths automatically.
    ///
    /// RWoM's class and skill books (TM_SkillBooks) and spell/skill scrolls (TM_Scrolls)
    /// are ThingWithComps items rather than Verse.Book subclasses, so adding them to the
    /// Books category would crash BookUtility.MakeBook inside ThingOwner&lt;Book&gt;.
    /// Instead, this adapter hooks AlphaBooks.Building_RuinedBookcase.RandomizeBooks and
    /// spawns an eligible RWoM book or scroll beside the ruined bookcase/plinth with a
    /// balanced chance scaled by Alpha Books' ABooks_UsefulBookMultiplier setting.
    /// </summary>
    public static class AlphaBooksAdapter
    {
        public const string AlphaBooksPackageId = "sarg.alphabooks";
        public const float BookcaseBaseChance = 0.08f;
        public const float BookPlinthBaseChance = 0.18f;
        public const float ClassBookShare = 0.60f;

        private const string RuinedBookcaseTypeName = "AlphaBooks.Building_RuinedBookcase";
        private const string BookPlinthTypeName = "AlphaBooks.Building_BookPlinth_Autofill";
        private const string ModTypeName = "AlphaBooks.AlphaBooks_Mod";

        private static Type cachedPlinthType;
        private static FieldInfo cachedSettingsField;
        private static FieldInfo cachedUsefulMultiplierField;
        private static bool cachedPoolBuilt;
        private static List<ThingDef> cachedClassBooks = new List<ThingDef>();
        private static List<ThingDef> cachedScrolls = new List<ThingDef>();

        public static bool IsActive()
        {
            return ModsConfig.IsActive(AlphaBooksPackageId)
                && AccessTools.TypeByName(RuinedBookcaseTypeName) != null;
        }

        public static void Install(Harmony harmony)
        {
            if (harmony == null || !IsActive())
                return;

            Type bookcaseType = AccessTools.TypeByName(RuinedBookcaseTypeName);
            MethodInfo randomizeBooks = AccessTools.Method(bookcaseType, "RandomizeBooks", Type.EmptyTypes);
            if (randomizeBooks == null)
                return;

            cachedPlinthType = AccessTools.TypeByName(BookPlinthTypeName);
            Type modType = AccessTools.TypeByName(ModTypeName);
            if (modType != null)
            {
                cachedSettingsField = AccessTools.Field(modType, "settings");
                if (cachedSettingsField != null)
                    cachedUsefulMultiplierField = AccessTools.Field(cachedSettingsField.FieldType, "ABooks_UsefulBookMultiplier");
            }

            MethodInfo postfix = AccessTools.Method(typeof(AlphaBooksAdapter), nameof(OnRandomizeBooksPostfix));
            harmony.Patch(randomizeBooks, postfix: new HarmonyMethod(postfix));
        }

        public static float ComputeSpawnChance(bool isBookPlinth, float usefulBookMultiplier)
        {
            float mult = float.IsNaN(usefulBookMultiplier) || float.IsInfinity(usefulBookMultiplier)
                ? 1f
                : Mathf.Max(0f, usefulBookMultiplier);
            float baseChance = isBookPlinth ? BookPlinthBaseChance : BookcaseBaseChance;
            return Mathf.Clamp01(baseChance * mult);
        }

        public static bool IsEligibleClassOrSkillBook(ThingDef def)
        {
            if (!IsEligibleBaseItem(def))
                return false;

            return HasCategory(def, "TM_SkillBooks") || HasTradeTag(def, "ArcaneSkillBooks");
        }

        public static bool IsEligibleSpellOrSkillScroll(ThingDef def)
        {
            if (!IsEligibleBaseItem(def))
                return false;

            return HasCategory(def, "TM_Scrolls") || HasTradeTag(def, "ArcaneSrolls") || HasTradeTag(def, "ArcaneScrolls");
        }

        public static ThingDef SelectRandomRWoMBook(
            IReadOnlyList<ThingDef> classBooks,
            IReadOnlyList<ThingDef> scrolls,
            float categoryRoll01)
        {
            bool hasBooks = classBooks != null && classBooks.Count > 0;
            bool hasScrolls = scrolls != null && scrolls.Count > 0;
            if (!hasBooks && !hasScrolls)
                return null;
            if (hasBooks && (!hasScrolls || categoryRoll01 < ClassBookShare))
                return classBooks[Rand.Range(0, classBooks.Count)];
            return scrolls[Rand.Range(0, scrolls.Count)];
        }

        public static void ResetCacheForTests()
        {
            cachedPoolBuilt = false;
            cachedClassBooks.Clear();
            cachedScrolls.Clear();
        }

        private static bool IsEligibleBaseItem(ThingDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.defName))
                return false;
            if (def.category != ThingCategory.Item)
                return false;
            if (def.tradeability == Tradeability.None)
                return false;
            if (def.thingClass != null && typeof(Book).IsAssignableFrom(def.thingClass))
                return false;

            string name = def.defName;
            if (name.StartsWith("Unfinished", StringComparison.OrdinalIgnoreCase))
                return false;
            if (name.StartsWith("TM_MasterTome", StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.Equals(name, "TM_SelfWritingTome", StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.Equals(name, "BookOfSuperSoldier", StringComparison.OrdinalIgnoreCase))
                return false;

            if (def.comps != null)
            {
                for (int i = 0; i < def.comps.Count; i++)
                {
                    Type compType = def.comps[i]?.compClass;
                    if (compType != null && compType.Name.StartsWith("CompUseEffect_Write", StringComparison.Ordinal))
                        return false;
                }
            }

            return true;
        }

        private static bool HasCategory(ThingDef def, string categoryDefName)
        {
            if (def?.thingCategories == null)
                return false;
            for (int i = 0; i < def.thingCategories.Count; i++)
            {
                ThingCategoryDef cat = def.thingCategories[i];
                if (cat != null && string.Equals(cat.defName, categoryDefName, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static bool HasTradeTag(ThingDef def, string tag)
        {
            if (def?.tradeTags == null)
                return false;
            for (int i = 0; i < def.tradeTags.Count; i++)
            {
                if (string.Equals(def.tradeTags[i], tag, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static float GetUsefulBookMultiplier()
        {
            try
            {
                if (cachedSettingsField == null || cachedUsefulMultiplierField == null)
                    return 1f;
                object settings = cachedSettingsField.GetValue(null);
                if (settings == null)
                    return 1f;
                object raw = cachedUsefulMultiplierField.GetValue(settings);
                if (raw is float f)
                    return f;
            }
            catch
            {
                // Fall back to default multiplier if Alpha Books changes its settings type.
            }
            return 1f;
        }

        private static void EnsurePoolBuilt()
        {
            if (cachedPoolBuilt)
                return;
            cachedPoolBuilt = true;
            cachedClassBooks = new List<ThingDef>();
            cachedScrolls = new List<ThingDef>();

            List<ThingDef> allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            if (allDefs == null)
                return;

            for (int i = 0; i < allDefs.Count; i++)
            {
                ThingDef def = allDefs[i];
                if (IsEligibleClassOrSkillBook(def))
                    cachedClassBooks.Add(def);
                else if (IsEligibleSpellOrSkillScroll(def))
                    cachedScrolls.Add(def);
            }
        }

        private static void OnRandomizeBooksPostfix(Building __instance)
        {
            try
            {
                if (__instance == null || !__instance.Spawned || __instance.Map == null)
                    return;

                bool isPlinth = cachedPlinthType != null && cachedPlinthType.IsInstanceOfType(__instance);
                float chance = ComputeSpawnChance(isPlinth, GetUsefulBookMultiplier());
                if (chance <= 0f || !Rand.Chance(chance))
                    return;

                EnsurePoolBuilt();
                ThingDef chosen = SelectRandomRWoMBook(cachedClassBooks, cachedScrolls, Rand.Value);
                if (chosen == null)
                    return;

                Thing item = ThingMaker.MakeThing(chosen);
                if (item == null)
                    return;

                Map map = __instance.Map;
                IntVec3 dropCell = __instance.Position;
                if (CellFinder.TryFindRandomCellNear(__instance.Position, map, 1,
                        c => c.InBounds(map) && c.Standable(map) && c.GetFirstItem(map) == null, out IntVec3 nearby))
                {
                    dropCell = nearby;
                }

                if (!GenDrop.TryDropSpawn(item, dropCell, map, ThingPlaceMode.Near, out _))
                    item.Destroy(DestroyMode.Vanish);
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM Integrations] AlphaBooksAdapter failed to place arcane book: " + ex.Message);
            }
        }
    }
}
