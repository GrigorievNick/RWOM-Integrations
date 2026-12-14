using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic.Integrations.CharacterEditorCompat
{
    public static class CharacterEditorTraitBridge
    {
        public static EditorClassChange.Snapshot Before(Pawn pawn) => EditorClassChange.Capture(pawn);
        public static void After(Pawn pawn, EditorClassChange.Snapshot before)
        {
            if (!EditorClassChange.Apply(pawn, before, out var reason))
            {
                Log.Warning("[RWoM Integrations] Character Editor class change refused: " + reason);
                if (Current.ProgramState == ProgramState.Playing)
                    Messages.Message("RWoM: " + reason, RimWorld.MessageTypeDefOf.RejectInput, false);
            }
        }
    }
}
