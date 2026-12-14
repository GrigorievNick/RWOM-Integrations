using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TorannMagic.Compatibility;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedSoldierFire
    {
        private sealed class Training { internal int Rank; }
        private static readonly ConditionalWeakTable<Thing, Training> Rounds = new();
        [ThreadStatic] private static int launchedRank;
        [ThreadStatic] private static float volleyScale;
        private static FieldInfo pelletCount;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;
            var shoot = AccessTools.TypeByName("CombatExtended.Verb_ShootCE");
            var launch = AccessTools.TypeByName("CombatExtended.Verb_LaunchProjectileCE");
            var projectile = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            if (shoot == null || launch == null || projectile == null || !typeof(Verb).IsAssignableFrom(shoot)) return;
            var tryFire = AccessTools.DeclaredMethod(shoot, "TryCastShot", Type.EmptyTypes);
            var spawn = AccessTools.DeclaredMethod(launch, "SpawnProjectile", Type.EmptyTypes);
            var damage = AccessTools.DeclaredPropertyGetter(projectile, "DamageAmount");
            var expose = AccessTools.DeclaredMethod(projectile, nameof(Thing.ExposeData), Type.EmptyTypes);
            if (tryFire?.ReturnType != typeof(bool) || spawn == null || damage?.ReturnType != typeof(float) || expose == null) return;

            var projectileProperties = AccessTools.TypeByName("CombatExtended.ProjectilePropertiesCE");
            pelletCount = projectileProperties == null ? null : AccessTools.Field(projectileProperties, "pelletCount");
            var fireCore = AccessTools.DeclaredMethod(launch, "TryCastShot", Type.EmptyTypes);
            if (pelletCount?.FieldType == typeof(int) && fireCore != null)
                harmony.Patch(fireCore, transpiler: new HarmonyMethod(typeof(CombatExtendedSoldierFire), nameof(ScalePellets)));

            var ammo = AccessTools.TypeByName("CombatExtended.CompAmmoUser");
            var ammoReady = ammo == null ? null : AccessTools.Property(ammo, "CanBeFiredNow");

            var setTarget = AccessTools.FieldRefAccess<Verb, LocalTargetInfo>("currentTarget");
            var castShot = AccessTools.MethodDelegate<Func<Verb, bool>>(tryFire);
            var series = new ConditionalWeakTable<Verb, Verb>();
            harmony.Patch(spawn, postfix: new HarmonyMethod(typeof(CombatExtendedSoldierFire), nameof(RecordRound)));
            harmony.Patch(damage, postfix: new HarmonyMethod(typeof(CombatExtendedSoldierFire), nameof(ApplyRank)));
            harmony.Patch(expose, postfix: new HarmonyMethod(typeof(CombatExtendedSoldierFire), nameof(ExposeRound)));
            NativeSoldierFire.Register((ability, weapon, target, rank, scale) =>
            {
                var equipped = weapon?.TryGetComp<CompEquippable>()?.PrimaryVerb;
                if (equipped == null || !shoot.IsInstanceOfType(equipped)) return null;
                if (ability.CasterPawn?.Map is not Map map || !target.Cell.InBounds(map) || target.Cell == ability.CasterPawn.Position) return false;
                if (series.TryGetValue(ability, out var previous) &&
                    (previous.EquipmentSource != weapon || ReferenceEquals(previous.verbProps, equipped.verbProps) == false ||
                     Find.TickManager.TicksGame - previous.LastShotTick > 120)) series.Remove(ability);
                // Let CE own aiming, flight, pellet generation and ammo exactly as it does for the normal gun.
                // The transient verb retains recoil within this series independently of the equipped verb's current order.
                var round = series.GetValue(ability, _ => (Verb)Activator.CreateInstance(equipped.GetType()));
                round.verbProps = equipped.verbProps;
                round.verbTracker = equipped.verbTracker;
                round.caster = ability.Caster;
                round.preventFriendlyFire = ability.preventFriendlyFire;
                setTarget(round) = target;
                int previousRank = launchedRank;
                float previousScale = volleyScale;
                using var lineage = NativeProjectileLineage.BeginAbility(ability);
                try { launchedRank = rank; volleyScale = scale; return castShot(round); }
                finally { launchedRank = previousRank; volleyScale = previousScale; }
            }, weapon =>
            {
                if (ammoReady?.PropertyType != typeof(bool) || weapon == null || !shoot.IsInstanceOfType(weapon.TryGetComp<CompEquippable>()?.PrimaryVerb)) return null;
                var component = weapon.AllComps.Find(ammo.IsInstanceOfType);
                return component != null && ammoReady.GetValue(component) is false ? "CE_OutOfAmmo".Translate().ToString() : null;
            });
        }

        private static IEnumerable<CodeInstruction> ScalePellets(IEnumerable<CodeInstruction> instructions)
        {
            var scale = AccessTools.Method(typeof(CombatExtendedSoldierFire), nameof(PelletsForVolley));
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.LoadsField(pelletCount)) yield return new CodeInstruction(OpCodes.Call, scale);
            }
        }

        private static int PelletsForVolley(int native) => native > 1 && volleyScale > 0f && volleyScale != 1f
            ? Mathf.Max(1, Mathf.RoundToInt(native * volleyScale)) : native;

        private static void RecordRound(Thing __result)
        {
            if (__result != null && launchedRank > 0) Rounds.GetOrCreateValue(__result).Rank = launchedRank;
        }

        private static void ApplyRank(Thing __instance, ref float __result)
        {
            if (Rounds.TryGetValue(__instance, out var training)) __result = Mathf.Round(__result * (1f + .03f * training.Rank));
        }

        private static void ExposeRound(Thing __instance)
        {
            int rank = Rounds.TryGetValue(__instance, out var training) ? training.Rank : 0;
            Scribe_Values.Look(ref rank, "RWOM_ceFiniteSoldierShotRank");
            if (Scribe.mode == LoadSaveMode.LoadingVars && rank > 0) Rounds.GetOrCreateValue(__instance).Rank = Mathf.Min(3, rank);
        }
    }
}
