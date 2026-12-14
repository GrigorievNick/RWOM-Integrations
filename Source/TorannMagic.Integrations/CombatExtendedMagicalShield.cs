using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using TorannMagic.Odyssey;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedMagicalShield
    {
        private static readonly ConditionalWeakTable<Thing, BeamInterception> interceptedBeams = new();
        private static PropertyInfo beamDamage;
        private static Map cachedShieldMap;
        private static MapComponent_MagicalCombat cachedShieldField;

        private static MapComponent_MagicalCombat GetField(Map map)
        {
            if (map == null) return null;
            if (ReferenceEquals(map, cachedShieldMap) && cachedShieldField != null && ReferenceEquals(cachedShieldField.map, map))
                return cachedShieldField;
            var field = map.GetComponent<MapComponent_MagicalCombat>();
            cachedShieldMap = map;
            cachedShieldField = field;
            return field;
        }

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended") || !ModsConfig.OdysseyActive) return;
            var projectile = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            var registry = AccessTools.TypeByName("CombatExtended.Compatibility.BlockerRegistry");
            if (projectile == null || registry == null) return;
            var register = AccessTools.DeclaredMethod(registry, "RegisterCheckForCollisionBetweenCallback");
            var check = AccessTools.DeclaredMethod(projectile, "CheckIntercept", new[] { typeof(Thing), typeof(CompProjectileInterceptor), typeof(bool) });
            var intercept = AccessTools.Method(projectile, "InterceptProjectile", new[] { typeof(object), typeof(Vector3), typeof(bool) });
            var origin = AccessTools.Field(projectile, "origin");
            var launcher = AccessTools.Field(projectile, "launcher");
            var damage = AccessTools.Property(projectile, "DamageAmount");
            if (register == null || check?.ReturnType != typeof(bool) || intercept == null || origin?.FieldType != typeof(Vector2) ||
                launcher?.FieldType != typeof(Thing) || damage?.PropertyType != typeof(float)) return;

            bool Block(Thing shot, Vector3 from, Vector3 to)
            {
                var field = GetField(shot?.Map);
                if (field?.HasShieldReceipts != true || shot.Destroyed) return false;
                var source = (Thing)launcher.GetValue(shot);
                var start = (Vector2)origin.GetValue(shot);
                if (!field.TryInterceptIncomingSegment(source, new Vector3(start.x, from.y, start.y), from, to,
                    (float)damage.GetValue(shot), shot, out var crossing, out var shield)) return false;
                intercept.Invoke(shot, new object[] { shield, crossing, true });
                return true;
            }

            var callback = new Func<Thing, Vector3, Vector3, bool>(Block);
            if (!register.GetParameters()[0].ParameterType.IsInstanceOfType(callback)) return;
            register.Invoke(null, new object[] { callback });
            harmony.Patch(check, prefix: new HarmonyMethod(typeof(CombatExtendedMagicalShield), nameof(SkipNativeEmitter)));
            InstallLaser(harmony, projectile, damage);
        }

        private static void InstallLaser(Harmony harmony, Type projectile, PropertyInfo damage)
        {
            var laser = AccessTools.TypeByName("CombatExtended.Lasers.LaserBeamCE");
            if (laser == null) return;
            var draw = AccessTools.DeclaredMethod(laser, "SpawnBeam", new[] { typeof(Vector3), typeof(Vector3) });
            var impact = AccessTools.DeclaredMethod(laser, "Impact", new[] { typeof(Thing), typeof(Vector3) });
            var suppression = AccessTools.DeclaredMethod(projectile, "RayCastSuppression", new[] { typeof(IntVec3), typeof(IntVec3), typeof(Map) });
            if (draw?.ReturnType != typeof(void) || impact?.ReturnType != typeof(void) || suppression?.ReturnType != typeof(void)) return;

            beamDamage = damage;
            harmony.Patch(draw, prefix: new HarmonyMethod(typeof(CombatExtendedMagicalShield), nameof(ClipBeam)));
            harmony.Patch(suppression, prefix: new HarmonyMethod(typeof(CombatExtendedMagicalShield), nameof(ClipBeamSuppression)));
            harmony.Patch(impact, prefix: new HarmonyMethod(typeof(CombatExtendedMagicalShield), nameof(SkipBeamImpact)));
        }

        private static void ClipBeam(Thing __instance, Vector3 __0, ref Vector3 __1, Thing ___launcher, Vector2 ___origin)
        {
            if (interceptedBeams.TryGetValue(__instance, out var intercepted))
            {
                __1 = intercepted.Crossing;
                return;
            }

            var field = GetField(__instance.Map);
            if (field?.HasShieldReceipts != true || ___launcher == null) return;
            var start = new Vector3(___origin.x, __0.y, ___origin.y);
            // CE has already resolved terrain and cover before drawing the beam to its actual endpoint.
            if (!field.TryInterceptIncomingSegment(___launcher, start, __0, __1,
                (float)beamDamage.GetValue(__instance), __instance, out var crossing, out _)) return;

            interceptedBeams.Add(__instance, new BeamInterception(crossing));
            __1 = crossing;
        }

        private static void ClipBeamSuppression(Thing __instance, ref IntVec3 __1)
        {
            if (interceptedBeams.TryGetValue(__instance, out var intercepted))
                __1 = intercepted.Crossing.ToIntVec3();
        }

        private static bool SkipBeamImpact(Thing __instance)
        {
            if (!interceptedBeams.TryGetValue(__instance, out _)) return true;
            __instance.Destroy(DestroyMode.Vanish);
            return false;
        }

        private static bool SkipNativeEmitter(CompProjectileInterceptor __1, ref bool __result)
        {
            // RWoM emitters advertise geometry through RimWorld. Their HP lives on the paid network, not the native comp.
            if (__1 is not CompMagicalCombatInterceptor) return true;
            __result = false;
            return false;
        }

        private sealed class BeamInterception
        {
            internal readonly Vector3 Crossing;

            internal BeamInterception(Vector3 crossing) => Crossing = crossing;
        }
    }
}
