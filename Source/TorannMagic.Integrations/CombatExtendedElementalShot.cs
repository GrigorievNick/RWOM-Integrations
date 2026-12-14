using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TorannMagic;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedElementalShot
    {
        private delegate ThingDef Roll(Verb verb, out CompAbilityUserMagic magic, out int rank);
        private delegate void Blast(IntVec3 cell, Map map, Thing source, ThingDef round, ThingDef equipment, Thing target, int rank, float scale);

        private sealed class Charge
        {
            internal ThingDef Round;
            internal Pawn Owner;
            internal int Rank;
            internal float Scale = 1f;
        }

        private struct Landing
        {
            internal Charge Charge;
            internal Map Map;
            internal IntVec3 Cell;
            internal Thing Source;
            internal ThingDef Weapon;
            internal Thing IntendedTarget;
        }

        private static readonly ConditionalWeakTable<Thing, Charge> Charges = new();
        [ThreadStatic] private static Verb shotVerb;
        [ThreadStatic] private static bool attempted;

        private static Type bullet;
        private static Roll roll;
        private static Action<CompAbilityUserMagic, ThingDef, int> pay;
        private static Blast blast;
        private static FieldInfo launcher;
        private static FieldInfo equipment;
        private static FieldInfo target;
        private static FieldInfo destination;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;
            var fire = AccessTools.TypeByName("CombatExtended.Verb_LaunchProjectileCE");
            var projectile = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            bullet = AccessTools.TypeByName("CombatExtended.BulletCE");
            if (fire == null || projectile == null || bullet == null) return;
            var cast = AccessTools.DeclaredMethod(fire, "TryCastShot", Type.EmptyTypes);
            var spawn = AccessTools.DeclaredMethod(fire, "SpawnProjectile", Type.EmptyTypes);
            var impact = AccessTools.DeclaredMethod(bullet, "Impact", new[] { typeof(Thing) });
            var expose = AccessTools.DeclaredMethod(projectile, nameof(Thing.ExposeData), Type.EmptyTypes);
            launcher = AccessTools.Field(projectile, "launcher");
            equipment = AccessTools.Field(projectile, "equipmentDef");
            target = AccessTools.Field(projectile, "intendedTarget");
            destination = AccessTools.Field(projectile, "Destination");
            if (cast?.ReturnType != typeof(bool) || spawn?.ReturnType != projectile || impact == null || expose == null ||
                launcher?.FieldType != typeof(Thing) || equipment?.FieldType != typeof(ThingDef) ||
                target?.FieldType != typeof(LocalTargetInfo) || destination?.FieldType != typeof(Vector2))
                return;

            var assembly = typeof(CompAbilityUserMagic).Assembly;
            var rules = assembly.GetType("TorannMagic.ClassProgression.TechnomancerAmmunition");
            var flame = assembly.GetType("TorannMagic.Projectile_ES_Fire");
            var rollMethod = AccessTools.DeclaredMethod(rules, "RollElementalRound");
            var payMethod = AccessTools.DeclaredMethod(rules, "PayElementalRound");
            var blastMethod = AccessTools.DeclaredMethod(flame, "Explode");
            if (rollMethod == null || payMethod == null || blastMethod == null) return;
            roll = AccessTools.MethodDelegate<Roll>(rollMethod);
            pay = AccessTools.MethodDelegate<Action<CompAbilityUserMagic, ThingDef, int>>(payMethod);
            blast = AccessTools.MethodDelegate<Blast>(blastMethod);

            HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(CombatExtendedElementalShot), name);
            harmony.Patch(cast, prefix: Patch(nameof(BeginShot)), finalizer: Patch(nameof(EndShot)));
            harmony.Patch(spawn, postfix: Patch(nameof(ChargeRound)));
            harmony.Patch(impact, prefix: Patch(nameof(BeforeImpact)), postfix: Patch(nameof(AfterImpact)));
            harmony.Patch(expose, postfix: Patch(nameof(ExposeRound)));
        }

        private static void BeginShot(Verb __instance, out (Verb verb, bool rolled) __state)
        {
            __state = (shotVerb, attempted);
            shotVerb = __instance;
            attempted = false;
        }

        private static void EndShot((Verb verb, bool rolled) __state) =>
            (shotVerb, attempted) = __state;

        private static void ChargeRound(Verb __instance, Thing __result)
        {
            if (attempted || shotVerb != __instance || __result?.GetType() != bullet) return;
            // A CE shell can produce multiple native pellets. Roll and pay for the shot once.
            attempted = true;
            var round = roll(__instance, out var magic, out int rank);
            if (round == null) return;
            Charges.Add(__result, new Charge { Round = round, Owner = magic.Pawn, Rank = rank, Scale = magic.arcaneDmg });
            pay(magic, round, rank);
        }

        private static void BeforeImpact(Thing __instance, out Landing __state)
        {
            __state = default;
            if (!Charges.TryGetValue(__instance, out var charge) || __instance.Map == null) return;
            Charges.Remove(__instance);
            __state = new Landing
            {
                Charge = charge,
                Map = __instance.Map,
                Cell = __instance.Position,
                Source = (Thing)charge.Owner ?? (Thing)launcher.GetValue(__instance),
                Weapon = (ThingDef)equipment.GetValue(__instance),
                IntendedTarget = ((LocalTargetInfo)target.GetValue(__instance)).Thing
            };
        }

        private static void AfterImpact(Thing __0, bool __runOriginal, Landing __state)
        {
            var charge = __state.Charge;
            if (!__runOriginal || charge == null) return;
            if (charge.Round.defName == "Bullet_ES_Fire")
                blast(__state.Cell, __state.Map, __state.Source, charge.Round, __state.Weapon, __state.IntendedTarget, charge.Rank, charge.Scale);
            else if (__0?.Destroyed == false)
            {
                var effect = charge.Round.projectile;
                __0.TakeDamage(new DamageInfo(effect.damageDef, effect.GetDamageAmount(1f, null), effect.GetArmorPenetration(),
                    instigator: __state.Source, weapon: __state.Weapon, intendedTarget: __state.IntendedTarget));
            }
        }

        private static void ExposeRound(Thing __instance)
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                ThingDef round = null;
                Scribe_Defs.Look(ref round, "TM_ceElementalRound");
                if (round != null) Charges.Add(__instance, new Charge { Round = round });
            }
            if (!Charges.TryGetValue(__instance, out var charge)) return;
            if (Scribe.mode == LoadSaveMode.Saving) Scribe_Defs.Look(ref charge.Round, "TM_ceElementalRound");
            CombatExtendedProjectileSave.ExposeDestination(__instance, destination, "TM_ceElementalDestination");
            Scribe_References.Look(ref charge.Owner, "TM_ceElementalOwner");
            Scribe_Values.Look(ref charge.Rank, "TM_ceElementalRank");
            Scribe_Values.Look(ref charge.Scale, "TM_ceElementalScale", 1f);
        }
    }
}
