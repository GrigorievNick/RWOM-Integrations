using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using TorannMagic.Golems;
using TorannMagic.Golems.Extended;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations.Golems.Numbers
{
    // A golem table for the Numbers window. Golem work columns are not in the DefDatabase (Numbers would offer them for colonists too),
    // so their menu entries, their refresh and the saved layout of this table are handled here.
    internal static class NumbersGolemTable
    {
        private const string SaveKey = "RWoM_golemTableColumns";
        private const int ListFrames = 30;

        private static PawnTableDef table;
        private static PawnTableDef rwomTable;
        private static Type windowType;
        private static AccessTools.FieldRef<object, PawnTableDef> tableOfWindow;
        private static FieldInfo windowOfMenu;
        private static FieldInfo sessionTable;
        private static MethodInfo makeOptions;
        private static readonly ConditionalWeakTable<object, List<FloatMenuOption>> Options = new ConditionalWeakTable<object, List<FloatMenuOption>>();
        private static readonly List<Pawn> Golems = new List<Pawn>();
        private static Map listMap;
        private static int listFrame = -ListFrames;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("Mehni.Numbers") && !ModsConfig.IsActive("Zerolamo.Numbers")) return;
            table = DefDatabase<PawnTableDef>.GetNamedSilentFail("Numbers_TM_Golems");
            rwomTable = DefDatabase<PawnTableDef>.GetNamedSilentFail("TM_Golems");
            Type window = windowType = AccessTools.TypeByName("Numbers.MainTabWindow_Numbers");
            Type menu = AccessTools.TypeByName("Numbers.OptionsMaker");
            Type component = AccessTools.TypeByName("Numbers.WorldComponent_Numbers");
            Type settings = AccessTools.TypeByName("Numbers.Numbers_Settings");
            if (table == null || rwomTable == null || window == null || menu == null || component == null || settings == null)
            {
                Unsupported();
                return;
            }

            MethodInfo pawns = AccessTools.PropertyGetter(window, "Pawns");
            FieldInfo windowTable = AccessTools.Field(window, "pawnTableDef");
            MethodInfo otherOptions = AccessTools.Method(menu, "OtherOptionsMaker", Type.EmptyTypes);
            MethodInfo exposeData = AccessTools.DeclaredMethod(component, "ExposeData", Type.EmptyTypes);
            MethodInfo storeLayout = AccessTools.Method(settings, "StoreNewPawnTableDef", new[] { typeof(string) });
            makeOptions = AccessTools.Method(menu, "FloatMenuOptionsFor", new[] { typeof(IEnumerable<PawnColumnDef>), typeof(Func<PawnColumnDef, string>) });
            windowOfMenu = AccessTools.Field(menu, "numbers");
            sessionTable = AccessTools.Field(component, "sessionTable");
            var filters = AccessTools.Field(component, "PrimaryFilter")?.GetValue(null) as Dictionary<PawnTableDef, Func<Pawn, bool>>;
            if (pawns?.ReturnType != typeof(IEnumerable<Pawn>) || windowTable?.FieldType != typeof(PawnTableDef) || exposeData == null || storeLayout == null
                || otherOptions?.ReturnType != typeof(List<FloatMenuOption>) || makeOptions?.ReturnType != typeof(List<FloatMenuOption>)
                || windowOfMenu == null || sessionTable?.FieldType != typeof(Dictionary<PawnTableDef, List<PawnColumnDef>>) || filters == null)
            {
                Unsupported();
                return;
            }

            tableOfWindow = AccessTools.FieldRefAccess<object, PawnTableDef>(windowTable);
            harmony.Patch(pawns, postfix: new HarmonyMethod(typeof(NumbersGolemTable), nameof(Pawns_Postfix)));
            harmony.Patch(otherOptions, postfix: new HarmonyMethod(typeof(NumbersGolemTable), nameof(OtherOptions_Postfix)));
            harmony.Patch(exposeData, prefix: new HarmonyMethod(typeof(NumbersGolemTable), nameof(ExposeData_Prefix)),
                postfix: new HarmonyMethod(typeof(NumbersGolemTable), nameof(ExposeData_Postfix)));
            harmony.Patch(storeLayout, prefix: new HarmonyMethod(typeof(NumbersGolemTable), nameof(StoreLayout_Prefix)));
            // Both make a new vanilla table, which reads the visible columns first. Numbers calls them when it opens, changes table or adds a column.
            var refresh = new HarmonyMethod(typeof(NumbersGolemTable), nameof(NewTable_Prefix));
            harmony.Patch(AccessTools.Method(typeof(MainTabWindow_PawnTable), nameof(MainTabWindow_PawnTable.PostOpen)), prefix: refresh);
            harmony.Patch(AccessTools.Method(typeof(MainTabWindow_PawnTable), nameof(MainTabWindow_PawnTable.Notify_ResolutionChanged)), prefix: refresh);
            // Last, so that the table is offered only when everything above is in place
            filters[table] = IsPlayerGolem;
        }

        private static void Unsupported()
        {
            GolemLog.WarnOnce("numbers-api", "This version of Numbers is not supported; it gets no golem table.");
        }

        private static bool IsPlayerGolem(Pawn pawn)
        {
            return pawn is TMPawnGolem && !pawn.Dead && pawn.Faction != null && pawn.Faction.IsPlayer;
        }

        // Numbers lists only spawned pawns. Golems at rest are inside their workstations; the map's list by faction has both.
        private static List<Pawn> ListGolems()
        {
            Golems.Clear();
            listMap = Find.CurrentMap;
            listFrame = Time.frameCount;
            if (listMap == null) return Golems;
            foreach (Pawn pawn in listMap.mapPawns.PawnsInFaction(Faction.OfPlayer))
            {
                if (IsPlayerGolem(pawn)) Golems.Add(pawn);
            }
            return Golems;
        }

        // Numbers asks for this list every frame, for its row count
        private static void Pawns_Postfix(object __instance, ref IEnumerable<Pawn> __result)
        {
            if (tableOfWindow(__instance) != table) return;
            int age = Time.frameCount - listFrame;
            __result = listMap != Find.CurrentMap || age < 0 || age >= ListFrames ? ListGolems() : Golems;
        }

        private static void NewTable_Prefix(MainTabWindow_PawnTable __instance)
        {
            if (!windowType.IsInstanceOfType(__instance) || tableOfWindow(__instance) != table) return;
            List<Pawn> golems = ListGolems();
            foreach (Pawn golem in golems)
            {
                try
                {
                    ((TMPawnGolem)golem).RefreshWork();
                }
                catch (Exception e)
                {
                    GolemLog.ErrorOnce("numbers-work", "Could not read the work of " + golem.LabelShort + " for the Numbers window.", e);
                }
            }
            PawnColumnWorker_GolemWork.Refresh(rwomTable.columns, golems);
            PawnColumnWorker_GolemWork.Refresh(table.columns, golems);
        }

        // The "Misc" button. Numbers builds this list every frame, so the golem entries are made once per window.
        private static void OtherOptions_Postfix(object __instance, List<FloatMenuOption> __result)
        {
            object window = windowOfMenu.GetValue(__instance);
            if (window == null || tableOfWindow(window) != table) return;
            __result.InsertRange(0, Options.GetValue(__instance, MakeOptions));
        }

        private static List<FloatMenuOption> MakeOptions(object menu)
        {
            List<PawnColumnDef> columns = rwomTable.columns.Where(IsOffered).ToList();
            return (List<FloatMenuOption>)makeOptions.Invoke(menu, new object[] { columns, (Func<PawnColumnDef, string>)ColumnName });
        }

        private static bool IsOffered(PawnColumnDef column)
        {
            // Numbers has its own age column; a saved golem one still loads
            if (column.defName == "TM_GolemAge" && DefDatabase<PawnColumnDef>.GetNamedSilentFail("Numbers_Age") != null) return false;
            return !(column.Worker is PawnColumnWorker_Gap) && !(column.Worker is PawnColumnWorker_Label) && !(column.Worker is PawnColumnWorker_RemainingSpace);
        }

        private static string ColumnName(PawnColumnDef column)
        {
            string name = FullName(column)?.TrimEnd(' ', ':', '\uff1a');
            return name.NullOrEmpty() ? column.defName : name;
        }

        private static string FullName(PawnColumnDef column)
        {
            if (column.workType != null) return column.workType.labelShort.CapitalizeFirst();
            if (column.defName == "TM_GolemGrimoire") return "TM_GolemGrimoire_Title".Translate();
            // these have an icon and a long tooltip, but no name; the words are those on their sliders
            if (column.defName == "TM_GolemThreatRange") return "TM_GolemThreatRange".Translate();
            if (column.defName == "TM_GolemRestPercent") return "TM_GolemAwakenMinimum".Translate();
            if (column.defName == "TM_GolemAwakenPercent") return "TM_GolemRestMinimum".Translate();
            if (!column.label.NullOrEmpty()) return column.LabelCap;
            return column.headerTip.NullOrEmpty() ? column.defName : column.headerTip;
        }

        // Numbers saves columns as defs, and golem work columns would come back empty. This table is saved by column name instead,
        // in an entry that Numbers ignores when this mod is gone.
        private static void ExposeData_Prefix(object __instance, out List<PawnColumnDef> __state)
        {
            __state = null;
            if (Scribe.mode != LoadSaveMode.Saving) return;
            var session = (Dictionary<PawnTableDef, List<PawnColumnDef>>)sessionTable.GetValue(__instance);
            if (session.TryGetValue(table, out __state)) session.Remove(table);
        }

        private static void ExposeData_Postfix(object __instance, List<PawnColumnDef> __state)
        {
            var session = (Dictionary<PawnTableDef, List<PawnColumnDef>>)sessionTable.GetValue(__instance);
            if (Scribe.mode == LoadSaveMode.Saving && __state != null)
            {
                session[table] = __state;
                List<string> names = __state.Where(c => c != null).Select(c => c.defName).ToList();
                Scribe_Collections.Look(ref names, SaveKey, LookMode.Value);
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                List<string> names = null;
                Scribe_Collections.Look(ref names, SaveKey, LookMode.Value);
                List<PawnColumnDef> columns = names?.Select(FindColumn).Where(c => c != null).ToList();
                if (!columns.NullOrEmpty()) session[table] = columns;
            }
        }

        private static PawnColumnDef FindColumn(string name)
        {
            return rwomTable.columns.Find(c => c.defName == name) ?? DefDatabase<PawnColumnDef>.GetNamedSilentFail(name);
        }

        // Named and default layouts are kept in Numbers' settings for all games. There they would lose the golem work columns,
        // and a default for a table that is gone can fail when a game starts.
        private static bool StoreLayout_Prefix(string __0)
        {
            if (__0 == null || !__0.StartsWith(table.defName + ",", StringComparison.Ordinal)) return true;
            Messages.Message("RWOMI_NumbersNoLayouts".Translate(), MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }
}
