using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.Compatibility;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    internal sealed class CombatExtendedTechnoWeapon : INativeTechnoWeaponCopy
    {
        private readonly Type shootVerb;
        private readonly Type ammoComponent;
        private readonly PropertyInfo magazineCount;

        private CombatExtendedTechnoWeapon(Type shootVerb, Type ammoComponent, PropertyInfo magazineCount)
        {
            this.shootVerb = shootVerb;
            this.ammoComponent = ammoComponent;
            this.magazineCount = magazineCount;
        }

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;
            var shoot = AccessTools.TypeByName("CombatExtended.Verb_ShootCE");
            var ammo = AccessTools.TypeByName("CombatExtended.CompAmmoUser");
            var magazine = ammo == null ? null : AccessTools.Property(ammo, "CurMagCount");
            if (shoot == null || !typeof(Verb).IsAssignableFrom(shoot) || magazine?.PropertyType != typeof(int) || !magazine.CanWrite) return;
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                var provider = new CombatExtendedTechnoWeapon(shoot, ammo, magazine);
                foreach (var definition in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    if (!provider.Supports(definition)) continue;
                    definition.comps = new List<CompProperties>(definition.comps ?? new List<CompProperties>())
                    {
                        new CompProperties { compClass = typeof(CompCombatExtendedTechnoWeapon) }
                    };
                }
                NativeTechnoWeaponCopy.Register(provider);
                harmony.Patch(AccessTools.PropertyGetter(typeof(CompEquippable), nameof(CompEquippable.PrimaryVerb)),
                    postfix: new HarmonyMethod(typeof(CombatExtendedTechnoWeapon), nameof(RefreshVerb)));
                harmony.Patch(AccessTools.Method(typeof(StatWorker), nameof(StatWorker.GetValue),
                        new[] { typeof(Thing), typeof(bool), typeof(int) }),
                    postfix: new HarmonyMethod(typeof(CombatExtendedTechnoWeapon), nameof(ApplyRank)));
                harmony.Patch(AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.TryDropEquipment)),
                    postfix: new HarmonyMethod(typeof(CombatExtendedTechnoWeapon), nameof(VanishOnDrop)) { priority = Priority.Last });
                var inventory = AccessTools.TypeByName("CombatExtended.CompInventory");
                var switchWeapon = inventory == null ? null : AccessTools.Method(inventory, "SwitchToNextViableWeapon");
                if (switchWeapon?.GetParameters() is ParameterInfo[] parameters && parameters.Length > 0 && parameters[0].ParameterType == typeof(bool))
                    harmony.Patch(switchWeapon, prefix: new HarmonyMethod(typeof(CombatExtendedTechnoWeapon), nameof(KeepCopyEquipped)));
                var underbarrel = AccessTools.TypeByName("CombatExtended.CompUnderBarrel");
                if (underbarrel != null)
                {
                    var restore = new HarmonyMethod(typeof(CombatExtendedTechnoWeapon), nameof(RestoreModeBurst));
                    foreach (var name in new[] { "SwitchToUB", "SwithToB" })
                    {
                        var switchMode = AccessTools.Method(underbarrel, name, Type.EmptyTypes);
                        if (switchMode != null) harmony.Patch(switchMode, postfix: restore);
                    }
                }
                harmony.Patch(AccessTools.Method(typeof(TradeUtility), nameof(TradeUtility.PlayerSellableNow)),
                    postfix: new HarmonyMethod(typeof(CombatExtendedTechnoWeapon), nameof(PreventSale)));
            });
        }

        public bool Supports(ThingDef definition) => definition?.equipmentType == EquipmentType.Primary &&
            definition.thingClass != null && typeof(ThingWithComps).IsAssignableFrom(definition.thingClass) &&
            shootVerb.IsAssignableFrom(definition.Verbs?.Find(verb => verb?.isPrimary == true)?.verbClass);

        public bool IsCopy(Thing weapon) => weapon.TryGetComp<CompCombatExtendedTechnoWeapon>()?.IsCopy == true;

        public ThingWithComps Create(Thing source, int power)
        {
            var copy = (ThingWithComps)ThingMaker.MakeThing(source.def, source.Stuff);
            var identity = copy.TryGetComp<CompCombatExtendedTechnoWeapon>();
            if (identity == null)
            {
                copy.Destroy();
                return null;
            }

            try
            {
                foreach (var comp in copy.AllComps)
                    if (ammoComponent.IsInstanceOfType(comp)) magazineCount.SetValue(comp, 0);
                identity.Mark(power);
                return copy;
            }
            catch
            {
                copy.Destroy();
                throw;
            }
        }

        private static void RefreshVerb(CompEquippable __instance, Verb __result)
        {
            if (!CompCombatExtendedTechnoWeapon.HasAnyCopy) return;
            __instance.parent.TryGetComp<CompCombatExtendedTechnoWeapon>()?.Refresh(__result);
        }

        private static void ApplyRank(Thing thing, StatDef ___stat, ref float __result)
        {
            if (!CompCombatExtendedTechnoWeapon.HasAnyCopy) return;
            if (___stat != StatDefOf.RangedWeapon_Cooldown && ___stat != StatDefOf.RangedWeapon_DamageMultiplier) return;
            var identity = thing.TryGetComp<CompCombatExtendedTechnoWeapon>();
            if (identity?.IsCopy != true) return;
            __result *= 1f + (___stat == StatDefOf.RangedWeapon_Cooldown ? -.04f : .04f) * Mathf.Clamp(identity.Power, 0, 8);
        }

        private static void VanishOnDrop(bool __result, ref ThingWithComps resultingEq)
        {
            if (!__result || !CompCombatExtendedTechnoWeapon.HasAnyCopy || resultingEq?.TryGetComp<CompCombatExtendedTechnoWeapon>()?.IsCopy != true) return;
            if (!resultingEq.Destroyed) resultingEq.Destroy(DestroyMode.Vanish);
            resultingEq = null;
        }

        private static void KeepCopyEquipped(ThingComp __instance, ref bool __0)
        {
            // A fresh copy is empty by design. Leave it available for reloading when CE finds no sidearm.
            if (__0 && CompCombatExtendedTechnoWeapon.HasAnyCopy && (__instance.parent as Pawn)?.equipment?.Primary?.TryGetComp<CompCombatExtendedTechnoWeapon>()?.IsCopy == true)
                __0 = false;
        }

        private static void RestoreModeBurst(ThingComp __instance)
        {
            if (!CompCombatExtendedTechnoWeapon.HasAnyCopy) return;
            var weapon = __instance.parent;
            var identity = weapon.TryGetComp<CompCombatExtendedTechnoWeapon>();
            if (identity?.IsCopy == true)
                identity.RestoreBurst(weapon.TryGetComp<CompEquippable>()?.PrimaryVerb);
        }

        private static void PreventSale(Thing __0, ref bool __result)
        {
            if (__result && CompCombatExtendedTechnoWeapon.HasAnyCopy && __0?.TryGetComp<CompCombatExtendedTechnoWeapon>()?.IsCopy == true) __result = false;
        }
    }

    public sealed class CompCombatExtendedTechnoWeapon : ThingComp
    {
        private static volatile bool hasAnyCopy;
        private static int activeGameHash;
        private static ThingDef cachedBaseLabelDef;

        private static void EnsureCurrentGame()
        {
            int gameHash = Current.Game != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Current.Game) : 0;
            if (gameHash != activeGameHash)
            {
                hasAnyCopy = false;
                activeGameHash = gameHash;
            }
        }

        internal static bool HasAnyCopy
        {
            get
            {
                EnsureCurrentGame();
                return hasAnyCopy;
            }
        }

        private int power = -1;
        private VerbProperties enhanced;
        private int enhancedBurst;

        internal bool IsCopy => power >= 0;
        internal int Power => power;
        internal void Mark(int rank)
        {
            EnsureCurrentGame();
            power = Math.Max(0, rank);
            hasAnyCopy = true;
        }

        internal void Refresh(Verb verb)
        {
            if (power <= 0 || verb?.verbProps == null || verb.verbProps == enhanced) return;
            int clamped = Mathf.Clamp(power, 0, 8);
            var properties = verb.verbProps.MemberwiseClone();
            properties.range *= 1f + .04f * clamped;
            properties.warmupTime *= 1f - .04f * clamped;
            properties.burstShotCount = Mathf.Max(1, Mathf.RoundToInt(properties.burstShotCount * (1f + .04f * clamped)));
            properties.ticksBetweenBurstShots = Mathf.Max(1, Mathf.RoundToInt(properties.ticksBetweenBurstShots * (1f - .04f * clamped)));
            enhancedBurst = properties.burstShotCount;
            enhanced = properties;
            verb.verbProps = properties;
        }

        internal void RestoreBurst(Verb verb)
        {
            // The native switch writes the definition's burst count into the already enhanced verb.
            if (enhanced != null && verb?.verbProps == enhanced)
                enhanced.burstShotCount = enhancedBurst;
        }

        public override string TransformLabel(string label)
        {
            if (!IsCopy) return label;
            cachedBaseLabelDef ??= DefDatabase<ThingDef>.GetNamed("TM_TechnoWeapon_Base0");
            return label + " (" + cachedBaseLabelDef.label + ")";
        }

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref power, "TM_ceTechnoWeaponPower", -1);
            if (power >= 0)
            {
                EnsureCurrentGame();
                hasAnyCopy = true;
            }
        }
    }
}
