using System;
using HarmonyLib;
using TorannMagic.Core;
using Verse;

namespace TorannMagic.Integrations
{
    [StaticConstructorOnStartup]
    public static class IntegrationStartup
    {
        static IntegrationStartup()
        {
            // The probe only inspects actual pawn job/verb types, so no optional
            // VEF/VPE assembly resolution is needed even with those mods absent.
            TryInstall("CastOwnership", () => CastOwnership.Register("rwom.integrations.vef", VefCastOwnership.IsCasting));
            var harmony = new Harmony("huginn.rwom.integrations");
            TryInstall("PatchAll", () => harmony.PatchAll(typeof(IntegrationStartup).Assembly));
            TryInstall(nameof(JewelryBillMigration), () => JewelryBillMigration.Install(harmony));
            TryInstall(nameof(ColonyManagerAdapter), () => ColonyManagerAdapter.Install(harmony));
            TryInstall(nameof(SmithingAdapter), () => SmithingAdapter.Install(harmony));
            TryInstall(nameof(SpiritPersonaRethemed), () => SpiritPersonaRethemed.Install(harmony));
            TryInstall(nameof(SpiritGlanceRethemed), () => SpiritGlanceRethemed.Install(harmony));
            TryInstall(nameof(CombatExtendedTechnoWeapon), () => CombatExtendedTechnoWeapon.Install(harmony));
            TryInstall(nameof(CombatExtendedWeaponSpecialization), () => CombatExtendedWeaponSpecialization.InstallAccuracy(harmony));
            TryInstall(nameof(CombatExtendedSoldierFire), () => CombatExtendedSoldierFire.Install(harmony));
            TryInstall(nameof(CombatExtendedProjectileLineage), () => CombatExtendedProjectileLineage.Install(harmony));
            TryInstall(nameof(CombatExtendedMagicalShield), () => CombatExtendedMagicalShield.Install(harmony));
            TryInstall(nameof(CombatExtendedElementalShot), () => CombatExtendedElementalShot.Install(harmony));
            TryInstall(nameof(CombatExtendedBallisticTechniques), () => CombatExtendedBallisticTechniques.Install(harmony));
            TryInstall(nameof(CombatExtendedMagicWeapons), () => CombatExtendedMagicWeapons.Install(harmony));
            TryInstall(nameof(CombatExtendedGolemArmor), CombatExtendedGolemArmor.Install);
            TryInstall(nameof(CombatExtendedReflection), () => CombatExtendedReflection.Install(harmony));
            TryInstall(nameof(Golems.CombatExtended.CeGolemParry), () => Golems.CombatExtended.CeGolemParry.Install(harmony));
            TryInstall(nameof(Golems.CombatExtended.CeGolemSmash), () => Golems.CombatExtended.CeGolemSmash.Install(harmony));
            TryInstall(nameof(Golems.BetterPawnControl.BpcGolemWork), () => Golems.BetterPawnControl.BpcGolemWork.Install(harmony));
            TryInstall(nameof(Golems.Numbers.NumbersGolemTable), () => Golems.Numbers.NumbersGolemTable.Install(harmony));
            TryInstall(nameof(EcosystemIntegrations), () => EcosystemIntegrations.Install(harmony));
            TryInstall(nameof(ColonyAtlasClusters), ColonyAtlasClusters.Install);
            TryInstall(nameof(AtmosphereOverhaulAdapter), AtmosphereOverhaulAdapter.Install);
            TryInstall(nameof(RimLayersAdapter), () => RimLayersAdapter.Install(harmony));
            TryInstall(nameof(AlphaBooksAdapter), () => AlphaBooksAdapter.Install(harmony));
            TryInstall(nameof(InGameWikiAdapter), InGameWikiAdapter.TryInitialize);
            TryInstall(nameof(ColonistBarClassIconsCompat), () => ColonistBarClassIconsCompat.Install(harmony));
        }

        private static void TryInstall(string name, Action install)
        {
            try
            {
                install();
            }
            catch (Exception ex)
            {
                Log.Error("[RWoM Integrations] Failed to initialize " + name + ": " + ex);
            }
        }
    }
}
