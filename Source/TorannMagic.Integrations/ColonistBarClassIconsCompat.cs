using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TorannMagic.Utils;
using Verse;

namespace TorannMagic.Integrations
{
    // Zero-dependency adapters that extend RWoM's left-of-name ColonistBar class icons
    // to third-party colonist bar mods:
    // - CM Color Coded Mood Bar (1.7)
    // - LTO Colony Groups
    // - Smart Colony Groups (gurkasalladkrafta.wonderfulgroups)
    // - [LFS] UI Rethemed / Vanilla UI+ (if any module overrides DrawColonist)
    public static class ColonistBarClassIconsCompat
    {
        private static bool installed;

        public static void Install(Harmony harmony)
        {
            if (installed || harmony == null) return;
            installed = true;

            int hooked = 0;
            // 1. CM Color Coded Mood Bar (1.7 assembly keeps ColoredMoodBar13 namespace)
            hooked += TryHookDrawColonist(harmony, "ColoredMoodBar13.MoodPatch", "DrawColonist");
            hooked += TryHookDrawColonist(harmony, "ColoredMoodBar13.MoodPatch", "CGColonistBarColonistDrawerPrefix");
            hooked += TryHookDrawColonist(harmony, "ColoredMoodBar13.MoodPatch", "VanillaDrawColonist");
            hooked += TryHookDrawColonist(harmony, "ColoredMoodBar17.MoodPatch", "DrawColonist");
            hooked += TryHookCmMoodBarLabel(harmony);

            // 2. LTO Colony Groups
            hooked += TryHookDrawColonist(harmony, "TacticalGroups.ColonistBarColonistDrawer", "DrawColonist");
            hooked += TryHookDrawColonist(harmony, "LTOColonyGroups.CGColonistBarColonistDrawer", "DrawColonist");
            hooked += TryHookDrawColonist(harmony, "ColonyGroups.CGColonistBarColonistDrawer", "DrawColonist");

            // 3. Smart Colony Groups (replaces ColonistBarOnGUI with Ribbon.Portrait/DrawCaption)
            hooked += TryHookSmartColonyGroups(harmony);

            // 4. Fallback scan for any active UI mod defining CGColonistBarColonistDrawer.DrawColonist
            if (hooked == 0)
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string asmName = asm.GetName().Name ?? "";
                    if (!asmName.Contains("ColoredMoodBar") && !asmName.Contains("ColonyGroup") && !asmName.Contains("UIRethemed") && !asmName.Contains("VanillaUIPlus"))
                        continue;
                    try
                    {
                        foreach (var type in asm.GetTypes())
                        {
                            if (!type.Name.Contains("ColonistDrawer") && !type.Name.Contains("MoodPatch") && !type.Name.Contains("ColonistBar"))
                                continue;
                            hooked += TryHookDrawColonist(harmony, type, "DrawColonist");
                        }
                    }
                    catch { }
                }
            }

            if (hooked > 0)
                Log.Message($"[RWoM Integrations] ColonistBar class icon adapter hooked {hooked} third-party drawer method(s).");
        }

        private static int TryHookDrawColonist(Harmony harmony, string typeName, string methodName)
        {
            Type type = AccessTools.TypeByName(typeName);
            if (type == null) return 0;
            return TryHookDrawColonist(harmony, type, methodName);
        }

        private static int TryHookDrawColonist(Harmony harmony, Type type, string methodName)
        {
            int count = 0;
            try
            {
                Type pawnType = typeof(Pawn);
                Type pawnRefType = typeof(Pawn).MakeByRefType();
                var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
                    .Where(m => m.Name == methodName && m.GetParameters().Any(p => p.ParameterType == pawnType || p.ParameterType == pawnRefType));
                var prefix = AccessTools.Method(typeof(ColonistBarClassIconsCompat), nameof(ScopePrefix));
                var finalizer = AccessTools.Method(typeof(ColonistBarClassIconsCompat), nameof(ScopeFinalizer));
                foreach (var m in methods)
                {
                    harmony.Patch(m, prefix: new HarmonyMethod(prefix), finalizer: new HarmonyMethod(finalizer));
                    count++;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[RWoM Integrations] Failed hooking {type?.FullName}.{methodName}: {ex.Message}");
            }
            return count;
        }

        private static void ScopePrefix(object[] __args)
        {
            if (__args == null) return;
            for (int i = 0; i < __args.Length; i++)
            {
                if (__args[i] is Pawn pawn)
                {
                    ColonistBarClassIcons.BeginColonist(pawn);
                    return;
                }
            }
        }

        private static FieldInfo cmLabelRectField;
        private static FieldInfo cmAlphaField;

        private static int TryHookCmMoodBarLabel(Harmony harmony)
        {
            try
            {
                Type genMapUi2 = AccessTools.TypeByName("ColoredMoodBar13.GenMapUI2");
                MethodInfo drawLabel = genMapUi2?.GetMethod("DrawPawnLabel", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (drawLabel == null) return 0;
                var ps = drawLabel.GetParameters();
                if (ps.Length != 1) return 0;
                Type cacheType = ps[0].ParameterType;
                cmLabelRectField = cacheType.GetField("LabelRect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                cmAlphaField = cacheType.GetField("EntryRectAlpha", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cmLabelRectField == null) return 0;

                var postfix = AccessTools.Method(typeof(ColonistBarClassIconsCompat), nameof(CmMoodBarLabelPostfix));
                harmony.Patch(drawLabel, postfix: new HarmonyMethod(postfix));
                return 1;
            }
            catch (Exception ex)
            {
                Log.Warning($"[RWoM Integrations] Failed hooking ColoredMoodBar13.GenMapUI2.DrawPawnLabel: {ex.Message}");
                return 0;
            }
        }

        private static void CmMoodBarLabelPostfix(object __0)
        {
            if (__0 == null || cmLabelRectField == null) return;
            Pawn pawn = ColonistBarClassIcons.PeekColonist();
            if (pawn == null) return;
            var resolved = ColonistBarClassIcons.Resolve(pawn);
            if (resolved?.Texture == null) return;

            object rectObj = cmLabelRectField.GetValue(__0);
            if (!(rectObj is UnityEngine.Rect labelRect)) return;
            float alpha = cmAlphaField != null && cmAlphaField.GetValue(__0) is float a ? a : 1f;

            float scale = Verse.Find.ColonistBar != null ? Verse.Find.ColonistBar.Scale : 1f;
            float sizeSetting = UnityEngine.Mathf.Clamp(TorannMagic.ModOptions.Settings.Instance.classIconSize, 0.5f, 2.0f);
            float iconSize = UnityEngine.Mathf.Clamp(14f * scale * sizeSetting, 10f, 22f);

            float iconX = labelRect.x - iconSize - 2f;
            float iconY = labelRect.y + (labelRect.height - iconSize) * 0.5f;

            var bgRect = new UnityEngine.Rect(iconX - 2f, labelRect.y, iconSize + 4f, labelRect.height);
            var prev = UnityEngine.GUI.color;
            UnityEngine.GUI.color = new UnityEngine.Color(0.08f, 0.08f, 0.08f, 0.72f * alpha);
            UnityEngine.GUI.DrawTexture(bgRect, BaseContent.WhiteTex);

            var iconRect = new UnityEngine.Rect(iconX, iconY, iconSize, iconSize);
            UnityEngine.GUI.color = new UnityEngine.Color(1f, 1f, 1f, alpha);
            UnityEngine.GUI.DrawTexture(iconRect, resolved.Texture);
            UnityEngine.GUI.color = prev;

            if (!string.IsNullOrEmpty(resolved.Tooltip))
                TooltipHandler.TipRegion(iconRect, resolved.Tooltip);
        }

        private static FieldInfo scgSlotCardField;
        private static PropertyInfo scgSlotCardProp;
        private static FieldInfo scgSlotEntryField;
        private static PropertyInfo scgSlotEntryProp;

        private static int TryHookSmartColonyGroups(Harmony harmony)
        {
            try
            {
                Type ribbonType = AccessTools.TypeByName("GurkaSalladKrafta.WonderfulGroups.Ribbon");
                if (ribbonType == null) return 0;
                MethodInfo drawCaption = ribbonType.GetMethod("DrawCaption", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (drawCaption == null) return 0;
                var ps = drawCaption.GetParameters();
                if (ps.Length != 2 || ps[1].ParameterType != typeof(Pawn)) return 0;

                Type slotType = ps[0].ParameterType;
                const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                scgSlotCardProp = slotType.GetProperty("card", flags);
                scgSlotCardField = scgSlotCardProp == null ? (slotType.GetField("card", flags) ?? slotType.GetField("<card>k__BackingField", flags)) : null;
                if (scgSlotCardProp == null && scgSlotCardField == null) return 0;

                scgSlotEntryProp = slotType.GetProperty("entry", flags);
                scgSlotEntryField = scgSlotEntryProp == null ? (slotType.GetField("entry", flags) ?? slotType.GetField("<entry>k__BackingField", flags)) : null;

                var postfix = AccessTools.Method(typeof(ColonistBarClassIconsCompat), nameof(ScgDrawCaptionPostfix));
                harmony.Patch(drawCaption, postfix: new HarmonyMethod(postfix));
                return 1;
            }
            catch (Exception ex)
            {
                Log.Warning($"[RWoM Integrations] Failed hooking Smart Colony Groups Ribbon.DrawCaption: {ex.Message}");
                return 0;
            }
        }

        private static void ScgDrawCaptionPostfix(object __0, Pawn __1)
        {
            if (__0 == null || __1 == null || __1.Dead) return;
            var resolved = ColonistBarClassIcons.Resolve(__1);
            if (resolved?.Texture == null) return;

            object cardObj = scgSlotCardProp != null ? scgSlotCardProp.GetValue(__0) : scgSlotCardField?.GetValue(__0);
            if (cardObj is not UnityEngine.Rect cardRect || cardRect.width < 18f || cardRect.height < 18f) return;

            object entryObj = scgSlotEntryProp != null ? scgSlotEntryProp.GetValue(__0) : scgSlotEntryField?.GetValue(__0);
            bool isAway = entryObj is int idx && idx < 0;
            float alpha = isAway ? 0.56f : 1f;

            float sizeSetting = UnityEngine.Mathf.Clamp(TorannMagic.ModOptions.Settings.Instance?.classIconSize ?? 1f, 0.5f, 2.0f);
            float iconSize = UnityEngine.Mathf.Clamp(14f * sizeSetting, 10f, UnityEngine.Mathf.Min(20f, cardRect.width * 0.42f));
            float iconX = cardRect.xMax - iconSize - 2f;
            float iconY = cardRect.yMax - iconSize - 2f;

            var bgRect = new UnityEngine.Rect(iconX - 1f, iconY - 1f, iconSize + 2f, iconSize + 2f);
            var prev = UnityEngine.GUI.color;
            UnityEngine.GUI.color = new UnityEngine.Color(0.08f, 0.08f, 0.08f, 0.72f * alpha);
            UnityEngine.GUI.DrawTexture(bgRect, BaseContent.WhiteTex);

            var iconRect = new UnityEngine.Rect(iconX, iconY, iconSize, iconSize);
            UnityEngine.GUI.color = new UnityEngine.Color(1f, 1f, 1f, alpha);
            UnityEngine.GUI.DrawTexture(iconRect, resolved.Texture);
            UnityEngine.GUI.color = prev;

            if (!string.IsNullOrEmpty(resolved.Tooltip))
                TooltipHandler.TipRegion(iconRect, resolved.Tooltip);
        }

        private static void ScopeFinalizer()
        {
            ColonistBarClassIcons.EndColonist();
        }
    }
}
