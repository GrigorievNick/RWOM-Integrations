using System.Reflection;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedProjectileSave
    {
        internal static void ExposeDestination(Thing projectile, FieldInfo destination, string key)
        {
            if (Scribe.mode != LoadSaveMode.Saving && Scribe.mode != LoadSaveMode.LoadingVars) return;
            // CE can reconstruct an omitted destination before its gravity fields are restored.
            var undefined = new Vector2(float.NaN, float.NaN);
            var saved = Scribe.mode == LoadSaveMode.Saving ? (Vector2)destination.GetValue(projectile) : undefined;
            Scribe_Values.Look(ref saved, key, undefined);
            if (Scribe.mode == LoadSaveMode.LoadingVars && !float.IsNaN(saved.x) && !float.IsNaN(saved.y) &&
                !float.IsInfinity(saved.x) && !float.IsInfinity(saved.y))
                destination.SetValue(projectile, saved);
        }
    }
}
