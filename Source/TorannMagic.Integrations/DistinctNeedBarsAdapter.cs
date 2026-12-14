using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    [HarmonyPatch]
    internal static class DistinctNeedBarsAdapter
    {
        private delegate void LayoutBar(Need need, Rect row, ref Rect bar);
        private static LayoutBar layout;
        private static Func<Rect, float, Need, Rect> draw;
        internal static bool Prepare()
        {
            if (!ModsConfig.IsActive("Evyatar108.DistinctNeedBars")) return false;
            var owner = AccessTools.TypeByName("DistinctNeedBars.Drawing.NeedBarDrawer");
            if (owner == null) return false;
            var fill = AccessTools.Method(owner, "DrawFill", new[] { typeof(Rect), typeof(float), typeof(Need) });
            var place = AccessTools.Method(owner, "LayOutBar", new[] { typeof(Need), typeof(Rect), typeof(Rect).MakeByRefType() });
            if (fill == null || place == null) return false;
            draw = (Func<Rect, float, Need, Rect>)Delegate.CreateDelegate(typeof(Func<Rect, float, Need, Rect>), fill);
            layout = (LayoutBar)Delegate.CreateDelegate(typeof(LayoutBar), place);
            return true;
        }
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var type in new[] { typeof(Need_Mana), typeof(Need_Stamina), typeof(Need_Spirit) })
                yield return AccessTools.DeclaredMethod(type, "DrawOnGUI");
        }
        private static void Prefix(out Color __state) => __state = GUI.color;
        private static void Finalizer(Color __state) => GUI.color = __state;
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => Rewrite(instructions);
        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList();
            var fill = AccessTools.Method(typeof(Widgets), "FillableBar", new[] { typeof(Rect), typeof(float) });
            var matches = Enumerable.Range(0, codes.Count).Where(i => codes[i].Calls(fill)).ToList();
            if (matches.Count != 1)
            {
                Log.Warning("[RWoM Integrations] RWoM need bar: expected one native fill; skipping DistinctNeedBars transpiler.");
                return codes;
            }
            int at = matches[0], bar = at - 3;
            if (bar < 0 || !codes[bar].IsLdloc() || codes[bar + 1].opcode != OpCodes.Ldarg_0 ||
                !(codes[bar + 2].operand is MethodInfo getter) || getter.Name != "get_CurLevelPercentage")
            {
                Log.Warning("[RWoM Integrations] RWoM need bar: unsupported native fill layout; skipping DistinctNeedBars transpiler.");
                return codes;
            }
            // Adjust the very same local used by threshold/instant-marker drawing.
            var start = new CodeInstruction(OpCodes.Ldarg_0);
            codes[bar].MoveLabelsTo(start); codes[bar].MoveBlocksTo(start);
            var address = new CodeInstruction(OpCodes.Ldloca, codes[bar].operand is LocalBuilder local ? (object)local : codes[bar].LocalIndex());
            codes.InsertRange(bar, new[] { start, new CodeInstruction(OpCodes.Ldarg_1), address,
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DistinctNeedBarsAdapter), nameof(Layout))) });
            at += 4;
            var need = new CodeInstruction(OpCodes.Ldarg_0);
            codes[at].MoveLabelsTo(need); codes[at].MoveBlocksTo(need);
            codes[at] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DistinctNeedBarsAdapter), nameof(Draw)));
            codes.Insert(at, need);
            return codes;
        }
        private static void Layout(Need need, Rect row, ref Rect bar)
        {
            var old = GUI.color;
            try { GUI.color = Color.white; layout(need, row, ref bar); }
            finally { GUI.color = old; }
        }
        private static Rect Draw(Rect bar, float level, Need need)
        {
            var old = GUI.color;
            try { GUI.color = Color.white; return draw(bar, level, need); }
            finally { GUI.color = old; }
        }
    }
}
