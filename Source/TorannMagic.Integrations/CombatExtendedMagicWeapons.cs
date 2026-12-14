using System.Collections.Generic;
using HarmonyLib;
using TorannMagic.Weapon;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedMagicWeapons
    {
        private static readonly Dictionary<ThingDef, ThingDef> WandProjectiles = new();
        private static ThingDef defenderStaff;
        private static ThingDef blazingPowerStaff;
        private static ThingDef blazingPowerProjectile;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;
            var shoot = AccessTools.TypeByName("CombatExtended.Verb_ShootCE");
            if (shoot == null || !typeof(Verb).IsAssignableFrom(shoot)) return;
            var target = AccessTools.DeclaredMethod(shoot, nameof(Verb.CanHitTargetFrom), new[] { typeof(IntVec3), typeof(LocalTargetInfo) });
            var cast = AccessTools.DeclaredMethod(shoot, "TryCastShot");
            if (target?.ReturnType != typeof(bool) || cast?.ReturnType != typeof(bool)) return;
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                defenderStaff = DefDatabase<ThingDef>.GetNamedSilentFail("TM_DefenderStaff");
                blazingPowerStaff = DefDatabase<ThingDef>.GetNamedSilentFail("TM_BlazingPowerStaff");
                var guard = new HarmonyMethod(typeof(CombatExtendedMagicWeapons), nameof(AllowProjection));
                harmony.Patch(target, prefix: guard);
                harmony.Patch(cast, prefix: guard);
                InstallArcaneDamage(harmony);
            });
        }

        private static void InstallArcaneDamage(Harmony harmony)
        {
            var projectile = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            if (projectile == null) return;
            var damage = AccessTools.DeclaredPropertyGetter(projectile, "DamageAmount");
            if (damage?.ReturnType != typeof(float) || AccessTools.Field(projectile, "launcher")?.FieldType != typeof(Thing) ||
                AccessTools.Field(projectile, "equipmentDef")?.FieldType != typeof(ThingDef)) return;

            blazingPowerProjectile = DefDatabase<ThingDef>.GetNamedSilentFail("Projectile_CE_BlazingPower");
            foreach (string element in new[] { "Ice", "Fire", "Lightning" })
            {
                var weapon = DefDatabase<ThingDef>.GetNamedSilentFail("TM_" + element + "Wand");
                var round = DefDatabase<ThingDef>.GetNamedSilentFail("Projectile_CE_" + element + "Wand");
                if (weapon != null && round != null) WandProjectiles[weapon] = round;
            }
            if (blazingPowerProjectile != null || WandProjectiles.Count != 0)
                harmony.Patch(damage, postfix: new HarmonyMethod(typeof(CombatExtendedMagicWeapons), nameof(ScaleArcaneDamage)));
        }

        private static void ScaleArcaneDamage(Thing __instance, Thing ___launcher, ThingDef ___equipmentDef, ref float __result)
        {
            var projectile = __instance.def;
            // Seer rings share CE's wand bolts and do not use the caster's arcane damage.
            if (projectile != blazingPowerProjectile && (___equipmentDef == null ||
                !WandProjectiles.TryGetValue(___equipmentDef, out var wandRound) || projectile != wandRound)) return;
            if (___launcher is Pawn pawn && pawn.GetCompAbilityUserMagic() is { IsMagicUser: true } magic)
                __result *= magic.arcaneDmg;
        }

        private static bool AllowProjection(Verb __instance, ref bool __result)
        {
            var weapon = __instance.EquipmentSource?.def;
            if (weapon == null || (weapon != defenderStaff && weapon != blazingPowerStaff) ||
                Verb_BlazingPower.CanProject(__instance.CasterPawn)) return true;
            __result = false;
            return false;
        }
    }
}
