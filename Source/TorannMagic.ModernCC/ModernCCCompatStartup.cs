using System;
using System.Linq;
using HarmonyLib;
using MCE;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic.Integrations.ModernCCCompat
{
    public sealed class RWoMSnapshotExtension : ISnapshotExtension
    {
        public string Key => "TorannMagic.RWoM";

        public object Capture(Pawn p)
        {
            if (p?.story?.traits == null) return null;
            return EditorClassChange.Capture(p);
        }

        public void Apply(Pawn p, object data)
        {
            if (p?.story?.traits == null || !(data is EditorClassChange.Snapshot before)) return;
            try
            {
                EditorClassChange.Apply(p, before, out _);
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM Integrations] ModernCC snapshot sync failed: " + ex);
            }
        }
    }

    [StaticConstructorOnStartup]
    internal static class ModernCCCompatStartup
    {
        static ModernCCCompatStartup()
        {
            try
            {
                if (!SnapshotExtensions.All.Any(e => e is RWoMSnapshotExtension))
                {
                    SnapshotExtensions.All.Add(new RWoMSnapshotExtension());
                }

                var harmony = new Harmony("huginn.rwom.integrations.moderncc");
                var traitsType = typeof(Module_Traits);
                var draw = AccessTools.Method(traitsType, nameof(Module_Traits.Draw), new[] { typeof(UnityEngine.Rect), typeof(EditorSession) });
                var paste = AccessTools.Method(traitsType, nameof(Module_Traits.PasteFromClipboard), new[] { typeof(EditorSession) });
                var rand = AccessTools.Method(traitsType, nameof(Module_Traits.Randomize), new[] { typeof(EditorSession) });

                if (draw != null)
                {
                    harmony.Patch(draw,
                        prefix: new HarmonyMethod(typeof(ModernCCCompatStartup), nameof(BeforeDraw)),
                        finalizer: new HarmonyMethod(typeof(ModernCCCompatStartup), nameof(AfterDraw)));
                }
                foreach (var m in new[] { paste, rand })
                {
                    if (m == null) continue;
                    harmony.Patch(m,
                        prefix: new HarmonyMethod(typeof(ModernCCCompatStartup), nameof(BeforeSession)),
                        finalizer: new HarmonyMethod(typeof(ModernCCCompatStartup), nameof(AfterSession)));
                }

                Log.Message("[RWoM Integrations] Character Creator (ModernCC) native tab and trait synchronization active.");
            }
            catch (Exception error)
            {
                Log.Warning("[RWoM Integrations] Character Creator (ModernCC) bridge failed to initialize: " + error);
            }
        }

        private static void BeforeDraw(EditorSession __1, out EditorClassChange.Snapshot __state)
            => __state = __1?.pawn?.story?.traits != null ? EditorClassChange.Capture(__1.pawn) : null;

        private static Exception AfterDraw(EditorSession __1, EditorClassChange.Snapshot __state, Exception __exception)
        {
            Sync(__1?.pawn, __state);
            return __exception;
        }

        private static void BeforeSession(EditorSession __0, out EditorClassChange.Snapshot __state)
            => __state = __0?.pawn?.story?.traits != null ? EditorClassChange.Capture(__0.pawn) : null;

        private static Exception AfterSession(EditorSession __0, EditorClassChange.Snapshot __state, Exception __exception)
        {
            Sync(__0?.pawn, __state);
            return __exception;
        }

        internal static void Sync(Pawn pawn, EditorClassChange.Snapshot before)
        {
            if (pawn?.story?.traits == null || before == null) return;
            try
            {
                if (!EditorClassChange.Apply(pawn, before, out var reason))
                {
                    Log.Warning("[RWoM Integrations] Character Creator class change refused: " + reason);
                    if (Current.ProgramState == ProgramState.Playing)
                        Messages.Message("RWoM: " + reason, MessageTypeDefOf.RejectInput, false);
                }
            }
            catch (Exception ex)
            {
                Log.Error("[RWoM Integrations] Character Creator class synchronization failed: " + ex);
            }
        }
    }
}
