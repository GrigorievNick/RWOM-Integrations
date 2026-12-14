using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedReflection
    {
        private static readonly ConditionalWeakTable<Thing, object> Returned = new();
        private static readonly object ReflectionMarker = new();
        [ThreadStatic] private static bool returningImpact;
        private static Type projectile, propsType;
        private static MethodInfo launch;
        private static ConstructorInfo collision;
        private static FieldInfo shotHeight;
        private static PropertyInfo minHeight, maxHeight, gravity;
        private static FieldInfo intendedTarget, destination;
        private static Func<float, float, float, bool, float, float> shotAngle;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;
            projectile = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            var bullet = AccessTools.TypeByName("CombatExtended.BulletCE");
            var vertical = AccessTools.TypeByName("CombatExtended.CollisionVertical");
            var utility = AccessTools.TypeByName("CombatExtended.CE_Utility");
            var props = AccessTools.TypeByName("CombatExtended.ProjectilePropertiesCE");
            propsType = props;
            if (projectile == null || bullet == null || vertical == null || utility == null || props == null) return;
            launch = AccessTools.DeclaredMethod(projectile, "Launch",
                new[] { typeof(Thing), typeof(Vector2), typeof(float), typeof(float), typeof(float), typeof(float), typeof(Thing), typeof(float) });
            collision = AccessTools.Constructor(vertical, new[] { typeof(Thing) });
            shotHeight = AccessTools.Field(vertical, "shotHeight");
            minHeight = AccessTools.Property(vertical, "Min");
            maxHeight = AccessTools.Property(vertical, "Max");
            gravity = AccessTools.Property(props, "Gravity");
            intendedTarget = AccessTools.Field(projectile, "intendedTarget");
            destination = AccessTools.Field(projectile, "Destination");
            var angle = AccessTools.Method(utility, "GetShotAngle", new[] { typeof(float), typeof(float), typeof(float), typeof(bool), typeof(float) });
            var impact = AccessTools.DeclaredMethod(bullet, "Impact", new[] { typeof(Thing) });
            var expose = AccessTools.DeclaredMethod(projectile, nameof(Thing.ExposeData), Type.EmptyTypes);
            if (launch == null || collision == null || shotHeight?.FieldType != typeof(float) || minHeight?.PropertyType != typeof(float) ||
                maxHeight?.PropertyType != typeof(float) || gravity == null || intendedTarget?.FieldType != typeof(LocalTargetInfo) ||
                destination?.FieldType != typeof(Vector2) || angle?.ReturnType != typeof(float) || impact == null || expose == null) return;
            shotAngle = AccessTools.MethodDelegate<Func<float, float, float, bool, float, float>>(angle);

            HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(CombatExtendedReflection), name);
            harmony.Patch(AccessTools.Method(typeof(TM_Action), nameof(TM_Action.DoReversal)), prefix: Patch(nameof(ReturnToAttacker)));
            harmony.Patch(AccessTools.Method(typeof(TM_Action), nameof(TM_Action.DoReversalRandomTarget)), prefix: Patch(nameof(ReturnToNearbyEnemy)));
            harmony.Patch(AccessTools.Method(typeof(TM_CopyAndLaunchProjectile), nameof(TM_CopyAndLaunchProjectile.CopyAndLaunchThing)),
                prefix: Patch(nameof(CopyNativeRound)));
            var reversal = typeof(TM_Action).Assembly.GetType("TorannMagic.Verb_Reversal");
            var incoming = reversal == null ? null : AccessTools.DeclaredMethod(reversal, "IncomingRound");
            if (incoming != null) harmony.Patch(incoming, postfix: Patch(nameof(ResolveIncomingRound)));
            harmony.Patch(impact, prefix: Patch(nameof(BeginImpact)), finalizer: Patch(nameof(EndImpact)));
            var baseImpact = AccessTools.DeclaredMethod(projectile, "Impact", new[] { typeof(Thing) });
            if (baseImpact != null) harmony.Patch(baseImpact, prefix: Patch(nameof(BeginImpact)), finalizer: Patch(nameof(EndImpact)));
            harmony.Patch(expose, postfix: Patch(nameof(Expose)));
        }

        private static bool IsNative(ThingDef round) => round?.thingClass != null && projectile.IsAssignableFrom(round.thingClass);

        private static bool ReturnToAttacker(DamageInfo dinfo, Pawn reflectingPawn)
        {
            if (!IsNative(dinfo.Weapon)) return true;
            if (dinfo.Instigator is Pawn or Building && dinfo.WeaponBodyPartGroup == null)
                Launch(dinfo.Weapon, reflectingPawn, dinfo.Instigator, null);
            return false;
        }

        private static bool ReturnToNearbyEnemy(DamageInfo dinfo, Pawn reflectingPawn, float maxRange)
        {
            if (!IsNative(dinfo.Weapon)) return true;
            if (returningImpact || reflectingPawn?.Spawned != true || dinfo.WeaponBodyPartGroup != null ||
                dinfo.Instigator is not (Pawn or Building)) return false;
            var attacker = dinfo.Instigator;
            Thing enemy = attacker is Building && attacker.Map == reflectingPawn.Map && attacker.Position.InHorDistOf(reflectingPawn.Position, maxRange)
                ? attacker : TM_Calc.FindNearbyEnemy(reflectingPawn, (int)maxRange);
            Launch(dinfo.Weapon, reflectingPawn, enemy, null);
            return false;
        }

        private static bool CopyNativeRound(ThingDef projectileToCopy, Thing launcher, LocalTargetInfo intendedTarget, Thing equipment)
        {
            if (!IsNative(projectileToCopy)) return true;
            Launch(projectileToCopy, launcher, intendedTarget.Thing, equipment);
            return false;
        }

        private static void ResolveIncomingRound(DamageInfo hit, ref ThingDef __result)
        {
            if (__result == null && !returningImpact && hit.Def?.isExplosive == false && hit.WeaponBodyPartGroup == null &&
                IsNative(hit.Weapon) && hit.Weapon.projectile?.damageDef == hit.Def && hit.Weapon.projectile.explosionRadius <= 0f)
                __result = hit.Weapon;
        }

        private static void Launch(ThingDef round, Thing source, Thing target, Thing equipment)
        {
            if (returningImpact || source?.Spawned != true || target?.Spawned != true || source.Map != target.Map ||
                source == target || round.projectile == null || round.projectile.speed <= 0) return;
            Vector3 origin = source.Position.ToVector3Shifted();
            Vector3 offset = target.Position.ToVector3Shifted() - origin;
            if (offset.sqrMagnitude < .001f) return;
            var from = collision.Invoke(new object[] { source });
            var to = collision.Invoke(new object[] { target });
            float start = Math.Max(.1f, (float)shotHeight.GetValue(from));
            float end = ((float)minHeight.GetValue(to) + (float)maxHeight.GetValue(to)) * .5f;
            float g = propsType != null && propsType.IsInstanceOfType(round.projectile)
                ? Convert.ToSingle(gravity.GetValue(round.projectile))
                : 0f;
            float range = offset.magnitude;
            float angle = g > 0f ? shotAngle(round.projectile.speed, range, end - start, round.projectile.flyOverhead, g)
                : Mathf.Atan2(end - start, range);
            float rotation = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            var shot = GenSpawn.Spawn(round, source.Position, source.Map);
            Returned.Add(shot, ReflectionMarker);
            intendedTarget.SetValue(shot, new LocalTargetInfo(target));
            launch.Invoke(shot, new object[] { source, new Vector2(origin.x, origin.z), angle, rotation, start, -1f, equipment, range });
        }

        private static void BeginImpact(Thing __instance, out bool __state)
        {
            __state = returningImpact;
            returningImpact |= Returned.TryGetValue(__instance, out _);
        }

        private static void EndImpact(bool __state) => returningImpact = __state;

        private static void Expose(Thing __instance)
        {
            bool marked = Returned.TryGetValue(__instance, out _);
            if (Scribe.mode == LoadSaveMode.Saving && !marked) return;
            Scribe_Values.Look(ref marked, "TM_ceReflectedRound");
            if (!marked) return;
            if (Scribe.mode == LoadSaveMode.LoadingVars) Returned.GetValue(__instance, _ => ReflectionMarker);
            CombatExtendedProjectileSave.ExposeDestination(__instance, destination, "TM_ceReflectionDestination");
        }
    }
}
