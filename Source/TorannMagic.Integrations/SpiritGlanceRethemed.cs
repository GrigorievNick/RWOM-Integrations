using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class SpiritGlanceRethemed
    {
        [ThreadStatic] private static SkillRecord glanceSkill;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("lazyfridaystudio.uirethemed.colonistcard")) return;
            var glance = AccessTools.Method("UIRethemed.ColonistCard.Glance:DrawSkill",
                new[] { typeof(Rect), typeof(SkillRecord), typeof(float) });
            var skillRowType = AccessTools.TypeByName("UIRethemed.Core.SkillRow");
            var skillRows = skillRowType == null
                ? new List<MethodInfo>()
                : AccessTools.GetDeclaredMethods(skillRowType)
                    .Where(m => m.Name == "Draw" && m.GetParameters().Any(p => p.ParameterType == typeof(SkillRecord)))
                    .ToList();
            var hover = AccessTools.Method("UIRethemed.Core.SkillCard:Region",
                new[] { typeof(Rect), typeof(int), typeof(SkillRecord), typeof(string) });
            if (glance == null || skillRows.Count == 0 || hover == null)
            {
                Log.Warning("[RWoM Integrations] The UI Rethemed Colonist Card skill rows have changed.");
                return;
            }

            harmony.Patch(glance, prefix: Hook(nameof(BeginRow)), finalizer: Hook(nameof(EndRow)));
            foreach (var skillRow in skillRows)
                harmony.Patch(skillRow, transpiler: Hook(nameof(Transpiler)));
            harmony.Patch(hover, prefix: Hook(nameof(AddHint)));
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(SpiritGlanceRethemed), name);

        private static void BeginRow(SkillRecord skill, out SkillRecord __state)
        {
            __state = glanceSkill;
            glanceSkill = skill;
        }

        private static void EndRow(SkillRecord __state) => glanceSkill = __state;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var getLevel = AccessTools.Method(typeof(SkillRecord), nameof(SkillRecord.GetLevel));
            var display = AccessTools.Method(typeof(SpiritGlanceRethemed), nameof(ReadLevel));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(getLevel))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = display;
                }
                yield return instruction;
            }
        }

        private static int ReadLevel(SkillRecord skill, bool includeAptitudes)
            => skill == glanceSkill ? SpiritPersonaSkills.DisplayedLevel(skill, includeAptitudes)
                : skill.GetLevel(includeAptitudes);

        private static void AddHint(Rect rect, SkillRecord skill, ref string hint)
        {
            if (skill != glanceSkill || Event.current?.type != EventType.Repaint || !Mouse.IsOver(rect)
                || !SpiritPersonaSkills.TryGet(skill, out var display)) return;

            string summary = display.IsHunting ? display.Annotation : $"{display.Annotation} → {display.WorkLevel}";
            hint = hint.NullOrEmpty() ? summary : summary + " · " + hint;
        }
    }
}
