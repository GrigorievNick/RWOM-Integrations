using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Compatibility;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedBallisticTechniques
    {
        private sealed class Technique
        {
            internal float DamageScale = 1f;
            internal Pawn Owner;
            internal int Fracture;
        }

        private sealed class ArmorImpact
        {
            internal Technique Technique;
            internal Thing Shooter;
            internal Pawn Victim;
            internal DamageDef Damage;
            internal ThingDef Weapon;
            internal bool Observed;
            internal bool ReachedArmor;
        }

        private delegate float ArmorPenetration(ref DamageInfo damage, Pawn victim);
        private static readonly ConditionalWeakTable<Thing, Technique> Techniques = new();
        [ThreadStatic] private static Technique firing;
        [ThreadStatic] private static Verb firingVerb;
        [ThreadStatic] private static ArmorImpact impact;
        private static Type bullet;
        private static FieldInfo launcher;
        private static FieldInfo target;
        private static FieldInfo destination;
        private static PropertyInfo damage;
        private static ArmorPenetration penetration;
        private static Action<Pawn, Pawn, int> reachArmor;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;
            var gun = AccessTools.TypeByName("CombatExtended.Verb_ShootCE");
            var firingType = AccessTools.TypeByName("CombatExtended.Verb_LaunchProjectileCE");
            var projectileType = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            var ammoType = AccessTools.TypeByName("CombatExtended.CompAmmoUser");
            var propertiesType = AccessTools.TypeByName("CombatExtended.ProjectilePropertiesCE");
            bullet = AccessTools.TypeByName("CombatExtended.BulletCE");
            if (gun == null || firingType == null || projectileType == null || ammoType == null || propertiesType == null || bullet == null) return;
            var nativeFire = AccessTools.DeclaredMethod(gun, "TryCastShot", Type.EmptyTypes);
            var spawn = AccessTools.DeclaredMethod(firingType, "SpawnProjectile", Type.EmptyTypes);
            var expose = AccessTools.DeclaredMethod(projectileType, nameof(Thing.ExposeData), Type.EmptyTypes);
            var damageGetter = AccessTools.DeclaredPropertyGetter(projectileType, "DamageAmount");
            var onImpact = AccessTools.DeclaredMethod(bullet, "Impact", new[] { typeof(Thing) });
            var round = AccessTools.Property(gun, "Projectile");
            var canFire = AccessTools.Property(ammoType, "CanBeFiredNow");
            var pellets = AccessTools.Field(propertiesType, "pelletCount");
            var instant = AccessTools.Field(propertiesType, "isInstant");
            launcher = AccessTools.Field(projectileType, "launcher");
            target = AccessTools.Field(projectileType, "intendedTarget");
            destination = AccessTools.Field(projectileType, "Destination");
            damage = AccessTools.Property(projectileType, "DamageDef");
            if (nativeFire?.ReturnType != typeof(bool) || spawn?.ReturnType != projectileType || expose == null ||
                damageGetter?.ReturnType != typeof(float) || onImpact == null || round?.PropertyType != typeof(ThingDef) ||
                canFire?.PropertyType != typeof(bool) || pellets?.FieldType != typeof(int) || instant?.FieldType != typeof(bool) ||
                launcher?.FieldType != typeof(Thing) ||
                target?.FieldType != typeof(LocalTargetInfo) || destination?.FieldType != typeof(Vector2) ||
                damage?.PropertyType != typeof(DamageDef)) return;

            var scale = AccessTools.MethodDelegate<Func<string, Pawn, float>>(
                AccessTools.DeclaredMethod(typeof(NativeBallisticTechniques), "DamageScale"));
            var rank = AccessTools.MethodDelegate<Func<Pawn, int>>(
                AccessTools.DeclaredMethod(typeof(NativeBallisticTechniques), "FractureRank"));
            reachArmor = AccessTools.MethodDelegate<Action<Pawn, Pawn, int>>(
                AccessTools.DeclaredMethod(typeof(NativeBallisticTechniques), "ReachArmor"));
            penetration = AccessTools.MethodDelegate<ArmorPenetration>(AccessTools.DeclaredMethod(typeof(SniperArmorBreach), "Penetration"));
            var cast = AccessTools.MethodDelegate<Func<Verb, bool>>(nativeFire);
            var setTarget = AccessTools.FieldRefAccess<Verb, LocalTargetInfo>("currentTarget");
            var sessions = new ConditionalWeakTable<Verb, Verb>();

            NativeBallisticWeapon? Identify(Verb verb)
            {
                if (!gun.IsInstanceOfType(verb)) return null;
                var weapon = verb.EquipmentSource;
                var ammo = weapon?.AllComps.Find(ammoType.IsInstanceOfType);
                var projectile = (ThingDef)round.GetValue(verb);
                var properties = projectile?.projectile;
                if (ammo == null || projectile?.thingClass != bullet || !propertiesType.IsInstanceOfType(properties) ||
                    properties.explosionRadius > 0f || (int)pellets.GetValue(properties) != 1 || (bool)instant.GetValue(properties))
                    return new NativeBallisticWeapon(false, false, false);
                bool bow = properties.damageDef?.defName == "Arrow" || properties.damageDef?.defName == "ArrowHighVelocity" ||
                    DefDatabase<WeaponCategoryList>.GetNamedSilentFail("TM_Category_Bows")?.weaponDefNames?.Contains(weapon.def.defName) == true;
                return new NativeBallisticWeapon(true, bow, (bool)canFire.GetValue(ammo));
            }

            NativeBallisticTechniques.Register(Identify, (ability, verb, selected, name, owner) =>
            {
                if (Identify(verb)?.Ready != true) return false;
                if (sessions.TryGetValue(ability, out var previous) &&
                    (previous.EquipmentSource != verb.EquipmentSource || previous.verbProps != verb.verbProps ||
                     previous.caster != ability.caster || Find.TickManager.TicksGame - previous.LastShotTick > 120))
                    sessions.Remove(ability);
                var shot = sessions.GetValue(ability, _ => (Verb)Activator.CreateInstance(verb.GetType()));
                shot.verbTracker = verb.verbTracker;
                shot.verbProps = verb.verbProps;
                shot.caster = ability.caster;
                shot.preventFriendlyFire = ability.preventFriendlyFire;
                setTarget(shot) = selected;

                var previousTechnique = firing;
                var previousVerb = firingVerb;
                using var lineage = NativeProjectileLineage.BeginAbility(ability);
                firing = new Technique { DamageScale = scale(name, owner), Owner = owner,
                    Fracture = name == "TM_SniperFractureRound" ? rank(owner) : 0 };
                firingVerb = shot;
                try { return cast(shot); }
                finally { firing = previousTechnique; firingVerb = previousVerb; }
            });

            HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(CombatExtendedBallisticTechniques), name);
            harmony.Patch(spawn, postfix: Patch(nameof(Capture)));
            harmony.Patch(damageGetter, postfix: Patch(nameof(ScaleDamage)));
            harmony.Patch(expose, postfix: Patch(nameof(Expose)));
            harmony.Patch(onImpact, prefix: Patch(nameof(BeginImpact)), finalizer: Patch(nameof(CompleteImpact)));
            harmony.Patch(AccessTools.Method(typeof(Pawn), nameof(Pawn.PreApplyDamage)),
                postfix: new HarmonyMethod(typeof(CombatExtendedBallisticTechniques), nameof(ObserveArmor)) { priority = Priority.Last });

            var armor = AccessTools.TypeByName("CombatExtended.ArmorUtilityCE");
            var armorRoll = armor == null ? null : AccessTools.DeclaredMethod(armor, "GetAfterArmorDamage");
            if (armorRoll != null) harmony.Patch(armorRoll, transpiler: Patch(nameof(ArmorRoll)));
        }

        private static void Capture(Verb __instance, Thing __result)
        {
            if (firing != null && firingVerb == __instance && __result?.GetType() == bullet)
                Techniques.Add(__result, firing);
        }

        private static void ScaleDamage(Thing __instance, ref float __result)
        {
            if (Techniques.TryGetValue(__instance, out var technique)) __result *= technique.DamageScale;
        }

        private static void Expose(Thing __instance)
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                bool saved = false;
                Scribe_Values.Look(ref saved, "TM_ceBallisticTechnique");
                if (saved) Techniques.Add(__instance, new Technique());
            }
            if (!Techniques.TryGetValue(__instance, out var technique)) return;
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                bool saved = true;
                Scribe_Values.Look(ref saved, "TM_ceBallisticTechnique");
            }
            CombatExtendedProjectileSave.ExposeDestination(__instance, destination, "TM_ceTechniqueDestination");
            Scribe_Values.Look(ref technique.DamageScale, "TM_ceTechniqueDamage", 1f);
            Scribe_Values.Look(ref technique.Fracture, "TM_ceTechniqueFracture");
            Scribe_References.Look(ref technique.Owner, "TM_ceTechniqueOwner");
        }

        private static void BeginImpact(Thing __instance, Thing __0, out (ArmorImpact previous, bool begun) __state)
        {
            __state = (impact, true);
            impact = null;
            if (!Techniques.TryGetValue(__instance, out var technique) || technique.Fracture <= 0 || technique.Owner == null ||
                __0 is not Pawn victim || victim.Dead || victim.Downed || victim.IsPrisoner ||
                ((LocalTargetInfo)target.GetValue(__instance)).Thing != victim ||
                launcher.GetValue(__instance) is not Pawn shooter || !victim.HostileTo(shooter)) return;
            impact = new ArmorImpact { Technique = technique, Shooter = shooter, Victim = victim,
                Weapon = __instance.def, Damage = (DamageDef)damage.GetValue(__instance) };
        }

        private static void ObserveArmor(Pawn __instance, DamageInfo dinfo, bool absorbed)
        {
            if (impact == null || impact.Observed || __instance != impact.Victim || dinfo.IntendedTarget != __instance ||
                dinfo.Instigator != impact.Shooter || dinfo.Weapon != impact.Weapon || dinfo.Def != impact.Damage) return;
            impact.Observed = true;
            impact.ReachedArmor = !absorbed;
        }

        private static void CompleteImpact((ArmorImpact previous, bool begun) __state, Exception __exception)
        {
            if (!__state.begun) return;
            var landed = impact;
            impact = __state.previous;
            if (__exception == null && landed?.ReachedArmor == true)
                reachArmor(landed.Technique.Owner, landed.Victim, landed.Technique.Fracture);
        }

        private static IEnumerable<CodeInstruction> ArmorRoll(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(DamageInfo), nameof(DamageInfo.ArmorPenetrationInt));
            var indexes = Enumerable.Range(0, code.Count).Where(i => code[i].Calls(getter)).ToList();
            if (indexes.Count != 1) return code;
            int index = indexes[0];
            var loadVictim = new CodeInstruction(OpCodes.Ldarg_1).MoveLabelsFrom(code[index]);
            code[index].opcode = OpCodes.Call;
            code[index].operand = AccessTools.DeclaredMethod(typeof(CombatExtendedBallisticTechniques), nameof(EffectivePenetration));
            code.Insert(index, loadVictim);
            return code;
        }

        private static float EffectivePenetration(ref DamageInfo info, Pawn victim)
        {
            float original = info.ArmorPenetrationInt;
            // In CE the original value has physical units. The opening scales that value.
            return original * (1f + (penetration(ref info, victim) - original));
        }
    }
}
