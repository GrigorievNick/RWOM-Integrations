using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class SpiritPersonaRethemed
    {
        private static FieldInfo skillRowChange;
        [ThreadStatic] private static SpiritPersonaSkill? current;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("lazyfridaystudio.uirethemed.inspectortabs")) return;
            var bio = AccessTools.TypeByName("UIRethemed.InspectorTabs.BioTab");
            var draw = AccessTools.Method(bio, "DrawSkill");
            var parts = AccessTools.Method(bio, "RowParts");
            var tip = AccessTools.Method(bio, "SkillTip", new[] { typeof(SkillRecord) });
            var compareRow = AccessTools.Method("UIRethemed.InspectorTabs.SkillRowPatches:CheckRow");
            skillRowChange = AccessTools.Field(bio, "skillRowChange");
            if (draw == null || parts == null || tip == null || compareRow == null || skillRowChange == null)
            {
                Log.Warning("[RWoM Integrations] The UI Rethemed skill rows have changed. Spirit work levels are available in the grimoire.");
                return;
            }

            harmony.Patch(draw, prefix: Hook(nameof(BeginRow)), finalizer: Hook(nameof(EndRow)),
                transpiler: new HarmonyMethod(typeof(SpiritPersonaSkills), nameof(SpiritPersonaSkills.UseDisplayedLevel)));
            harmony.Patch(parts, postfix: Hook(nameof(ReserveAnnotation)));
            harmony.Patch(tip, postfix: Hook(nameof(AddExplanation)));
            harmony.Patch(compareRow, prefix: Hook(nameof(BeginComparison)), finalizer: Hook(nameof(EndComparison)));
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(SpiritPersonaRethemed), name);

        private static void BeginRow(SkillRecord skill, out SpiritPersonaSkill? __state)
        {
            __state = current;
            current = null;
            if (SpiritPersonaSkills.TryGet(skill, out var display) && skillRowChange.GetValue(null)?.ToString() != "More")
                current = display;
        }

        private static void EndRow(SpiritPersonaSkill? __state) => current = __state;

        private static void BeginComparison(out bool __state)
        {
            __state = SpiritPersonaSkills.SuppressPresentation;
            SpiritPersonaSkills.SuppressPresentation = true;
        }

        private static void EndComparison(bool __state) => SpiritPersonaSkills.SuppressPresentation = __state;

        private static void ReserveAnnotation(ref Rect bar, Rect level)
        {
            if (current is not SpiritPersonaSkill display) return;
            float width = SpiritPersonaSkills.AnnotationWidth(display, bar.width - 16f, out var annotation);
            if (width <= 0f) return;
            bar.width -= width;
            SpiritPersonaSkills.DrawAnnotation(new Rect(bar.xMax, level.y, width, level.height), annotation);
        }

        private static void AddExplanation(SkillRecord skill, ref string __result)
        {
            if (SpiritPersonaSkills.TryGet(skill, out var display))
                __result += "\n\n" + display.Explanation;
        }
    }
}
