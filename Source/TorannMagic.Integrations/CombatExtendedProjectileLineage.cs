using System;
using System.Linq;
using HarmonyLib;
using TorannMagic.Compatibility;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedProjectileLineage
    {
        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;
            var projectile = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            var bullet = AccessTools.TypeByName("CombatExtended.BulletCE");
            if (projectile == null || bullet == null || !typeof(Thing).IsAssignableFrom(projectile)) return;

            var expose = AccessTools.DeclaredMethod(projectile, nameof(Thing.ExposeData), Type.EmptyTypes);
            var shellImpact = AccessTools.DeclaredMethod(projectile, "Impact", new[] { typeof(Thing) });
            var bulletImpact = AccessTools.DeclaredMethod(bullet, "Impact", new[] { typeof(Thing) });
            if (expose == null || shellImpact == null || bulletImpact == null) return;

            HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(CombatExtendedProjectileLineage), name);
            foreach (var launch in AccessTools.GetDeclaredMethods(projectile).Where(method =>
                (method.Name == "Launch" || method.Name == "RayCast") && method.ReturnType == typeof(void) &&
                method.GetParameters().FirstOrDefault()?.ParameterType == typeof(Thing)))
                harmony.Patch(launch, prefix: Patch(nameof(CaptureShot)));

            harmony.Patch(expose, postfix: Patch(nameof(Expose)));
            foreach (var impact in new[] { shellImpact, bulletImpact })
                harmony.Patch(impact, prefix: Patch(nameof(EnterImpact)), finalizer: Patch(nameof(LeaveImpact)));

            var explosion = AccessTools.TypeByName("CombatExtended.ExplosionCE");
            if (explosion == null || !typeof(Explosion).IsAssignableFrom(explosion)) return;
            var start = AccessTools.DeclaredMethod(explosion, "StartExplosionCE");
            var tick = AccessTools.DeclaredMethod(explosion, "Tick", Type.EmptyTypes);
            var merge = AccessTools.DeclaredMethod(explosion, "MergeWith", new[]
                { explosion, explosion.MakeByRefType(), explosion.MakeByRefType() });
            if (start != null && tick != null && merge?.ReturnType == typeof(bool))
            {
                harmony.Patch(start, prefix: Patch(nameof(CaptureExplosion)));
                harmony.Patch(tick, prefix: Patch(nameof(EnterImpact)), finalizer: Patch(nameof(LeaveImpact)));
                harmony.Patch(merge, prefix: Patch(nameof(AllowExplosionMerge)));
            }
        }

        private static void CaptureShot(Thing __instance, Thing __0) => NativeProjectileLineage.Capture(__instance, __0);

        private static void CaptureExplosion(Thing __instance, Thing ___instigator) =>
            NativeProjectileLineage.Capture(__instance, ___instigator);

        private static bool AllowExplosionMerge(Thing __instance, Thing __0, object[] __args, ref bool __result)
        {
            if (NativeProjectileLineage.CanMerge(__instance, __0)) return true;
            __args[1] = null;
            __args[2] = null;
            __result = false;
            return false;
        }

        private static void Expose(Thing __instance) => NativeProjectileLineage.Expose(__instance);

        private static void EnterImpact(Thing __instance, out NativeProjectileLineage.Scope __state) =>
            __state = NativeProjectileLineage.BeginImpact(__instance);

        private static void LeaveImpact(NativeProjectileLineage.Scope __state) => __state.Dispose();
    }
}
