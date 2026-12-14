using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Integrations.CharacterEditorCompat
{
    [StaticConstructorOnStartup]
    internal static class CharacterEditorCompatStartup
    {
        static CharacterEditorCompatStartup()
        {
            try
            {
                var type = AccessTools.TypeByName("CharacterEditor.TraitTool");
                var add = type == null ? null : AccessTools.Method(type, "AddTrait",
                    new[] { typeof(Pawn), typeof(TraitDef), typeof(TraitDegreeData), typeof(bool), typeof(bool), typeof(Trait) });
                var remove = type == null ? null : AccessTools.Method(type, "RemoveTrait", new[] { typeof(Pawn), typeof(Trait) });
                if (add == null || remove == null)
                {
                    Log.Warning("[RWoM Integrations] Character Editor trait methods not found; trait bridge disabled.");
                    return;
                }
                var harmony = new Harmony("huginn.rwom.integrations.charactereditor");
                foreach (var method in new[] { add, remove })
                    harmony.Patch(method,
                        prefix: new HarmonyMethod(typeof(CharacterEditorCompatStartup), nameof(Before)),
                        finalizer: new HarmonyMethod(typeof(CharacterEditorCompatStartup), nameof(After)));
                Log.Message("[RWoM Integrations] Character Editor trait synchronization active.");
                CharacterEditorSummaryPanel.Install(harmony);
            }
            catch (Exception error)
            {
                Log.Warning("[RWoM Integrations] Character Editor bridge failed to initialize: " + error);
            }
        }
        private static void Before(Pawn __0, out TorannMagic.ClassProgression.EditorClassChange.Snapshot __state) => __state = CharacterEditorTraitBridge.Before(__0);
        // Balance snapshots even if CE fails after mutating traits. Preserve its exception.
        private static Exception After(Pawn __0, TorannMagic.ClassProgression.EditorClassChange.Snapshot __state, Exception __exception)
        {
            try { CharacterEditorTraitBridge.After(__0, __state); }
            catch (Exception error) { Log.Error("[RWoM Integrations] Character Editor class synchronization failed: " + error); }
            return __exception;
        }
    }
}
