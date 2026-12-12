using System;
using System.Collections.Generic;
using TorannMagic.Core.Atlas;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Registers Colony Atlas satellite sub-constellations via TorannMagic.Core.Atlas
    /// for active gameplay mods supported by RWoM Integrations.
    /// </summary>
    public static class ColonyAtlasClusters
    {
        public static void Install()
        {
            if (IsAnyModActive("CETeam.CombatExtended"))
                RegisterCombatExtended();

            if (IsAnyModActive("VanillaExpanded.VPsycastsE"))
                RegisterVanillaPsycastsExpanded();

            if (IsAnyModActive("vanillaexpanded.gravship", "vanillaexpanded.gravship2", "Ludeon.RimWorld.Odyssey"))
                RegisterGravshipOdyssey();

            if (IsAnyModActive("Kure.AROM"))
                RegisterKureClassExpansion();

            if (IsAnyModActive("Ludeon.RimWorld.Royalty"))
                RegisterRoyalty();

            if (IsAnyModActive("MemeGoddess.GiddyUp", "owlchemist.giddyup", "roolo.giddyupcore"))
                RegisterGiddyUp();

            if (IsAnyModActive("Dreadarm.SimpleSidearms", "PeteTimesSix.SimpleSidearms"))
                RegisterSimpleSidearms();

            if (IsAnyModActive("kikohi.jewelry"))
                RegisterJewelry();

            if (IsAnyModActive("Ludeon.RimWorld.Biotech"))
                RegisterBiotech();

            if (IsAnyModActive("Ludeon.RimWorld.Ideology"))
                RegisterIdeology();

            if (IsAnyModActive("Ludeon.RimWorld.Anomaly"))
                RegisterAnomaly();

            if (IsAnyModActive("Orion.Hospitality"))
                RegisterHospitality();

            if (IsAnyModActive("Dubwise.DubsBadHygiene"))
                RegisterDubsBadHygiene();
        }

        private static bool IsAnyModActive(params string[] packageIds)
        {
            for (int i = 0; i < packageIds.Length; i++)
            {
                if (ModsConfig.IsActive(packageIds[i]))
                    return true;
            }
            return false;
        }

        private static AtlasClusterSpec BuildDiamondCluster(
            string id,
            string titleKey,
            string titleFallback,
            string sourceMod,
            AtlasAnchorBranch anchor,
            Color color,
            AtlasExternalStatMod gateStat,
            AtlasExternalStatMod leftStat,
            AtlasExternalStatMod rightStat,
            AtlasExternalStatMod midStat,
            string notable1Name,
            AtlasExternalStatMod[] notable1Stats,
            string notable2Name,
            AtlasExternalStatMod[] notable2Stats,
            string keystoneName,
            AtlasExternalStatMod[] keystoneStats,
            AtlasCustomEffectMod[] gateCustom = null,
            AtlasCustomEffectMod[] leftCustom = null,
            AtlasCustomEffectMod[] rightCustom = null,
            AtlasCustomEffectMod[] midCustom = null,
            AtlasCustomEffectMod[] notable1Custom = null,
            AtlasCustomEffectMod[] notable2Custom = null,
            AtlasCustomEffectMod[] keystoneCustom = null,
            AtlasClusterAccessMode accessMode = AtlasClusterAccessMode.AnchoredToBranch)
        {
            var b = AtlasClusterBuilder.Create(id, titleKey, titleFallback, sourceMod, anchor, color)
                .WithAccessMode(accessMode);

            b.AddNode("gate", AtlasClusterNodeTier.Minor, $"TM_Atlas_Ext_{id}_gate", titleFallback, 0f, 0f, 1,
                string.IsNullOrEmpty(gateStat.StatDefName) ? null : new[] { gateStat }, gateCustom);

            b.AddNode("l1", AtlasClusterNodeTier.Minor, $"TM_Atlas_Ext_{id}_l1", leftStat.FallbackLabel ?? titleFallback, 78f, -64f, 1,
                string.IsNullOrEmpty(leftStat.StatDefName) ? null : new[] { leftStat }, leftCustom);

            b.AddNode("r1", AtlasClusterNodeTier.Minor, $"TM_Atlas_Ext_{id}_r1", rightStat.FallbackLabel ?? titleFallback, 78f, +64f, 1,
                string.IsNullOrEmpty(rightStat.StatDefName) ? null : new[] { rightStat }, rightCustom);

            b.AddNode("n1", AtlasClusterNodeTier.Notable, $"TM_Atlas_Ext_{id}_n1", notable1Name, 154f, -98f, 3,
                notable1Stats, notable1Custom);

            b.AddNode("m1", AtlasClusterNodeTier.Minor, $"TM_Atlas_Ext_{id}_m1", midStat.FallbackLabel ?? titleFallback, 150f, 0f, 1,
                string.IsNullOrEmpty(midStat.StatDefName) ? null : new[] { midStat }, midCustom);

            b.AddNode("n2", AtlasClusterNodeTier.Notable, $"TM_Atlas_Ext_{id}_n2", notable2Name, 154f, +98f, 3,
                notable2Stats, notable2Custom);

            b.AddNode("l2", AtlasClusterNodeTier.Minor, $"TM_Atlas_Ext_{id}_l2", leftStat.FallbackLabel ?? titleFallback, 228f, -56f, 1,
                string.IsNullOrEmpty(leftStat.StatDefName) ? null : new[] { leftStat }, leftCustom);

            b.AddNode("r2", AtlasClusterNodeTier.Minor, $"TM_Atlas_Ext_{id}_r2", rightStat.FallbackLabel ?? titleFallback, 228f, +56f, 1,
                string.IsNullOrEmpty(rightStat.StatDefName) ? null : new[] { rightStat }, rightCustom);

            b.AddNode("k1", AtlasClusterNodeTier.Keystone, $"TM_Atlas_Ext_{id}_k1", keystoneName, 298f, 0f, 6,
                keystoneStats, keystoneCustom);

            b.Link("gate", "l1")
             .Link("gate", "r1")
             .Link("l1", "n1")
             .Link("l1", "m1")
             .Link("r1", "n2")
             .Link("r1", "m1")
             .Link("n1", "l2")
             .Link("m1", "l2")
             .Link("m1", "r2")
             .Link("n2", "r2")
             .Link("l2", "k1")
             .Link("r2", "k1");

            return b.Register();
        }

        public static AtlasClusterSpec RegisterCombatExtended()
        {
            var carryW = new AtlasExternalStatMod("CarryWeight", 4f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CarryWeight", "Carry Weight", isFlat: true);
            var carryB = new AtlasExternalStatMod("CarryBulk", 3f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CarryBulk", "Carry Bulk", isFlat: true);
            var reload = new AtlasExternalStatMod("ReloadSpeed", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ReloadSpeed", "Reload Speed");
            var aimAcc = new AtlasExternalStatMod("AimingAccuracy", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_AimingAccuracy", "Aiming Accuracy");
            var supp = new AtlasExternalStatMod("Suppressability", 0.04f, AtlasExternalStatMode.FactorInverse, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_Suppressability", "Suppression Resistance");

            return BuildDiamondCluster(
                "ce", "TM_Atlas_Cluster_CE", "Ballistics & Drill", "Combat Extended",
                AtlasAnchorBranch.Warfare, new Color(0.92f, 0.36f, 0.28f),
                gateStat: carryW,
                leftStat: reload,
                rightStat: aimAcc,
                midStat: carryB,
                notable1Name: "Rapid Magazine Discipline",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("ReloadSpeed", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ReloadSpeed", "Reload Speed"),
                    new AtlasExternalStatMod("CarryBulk", 8f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CarryBulk", "Carry Bulk", isFlat: true)
                },
                notable2Name: "Ballistic Precision",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("AimingAccuracy", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_AimingAccuracy", "Aiming Accuracy"),
                    supp
                },
                keystoneName: "Iron Vanguard Doctrine",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("ReloadSpeed", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ReloadSpeed", "Reload Speed"),
                    new AtlasExternalStatMod("AimingAccuracy", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_AimingAccuracy", "Aiming Accuracy"),
                    new AtlasExternalStatMod("Suppressability", 0.15f, AtlasExternalStatMode.FactorInverse, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_Suppressability", "Suppression Resistance"),
                    new AtlasExternalStatMod("CarryWeight", 12f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CarryWeight", "Carry Weight", isFlat: true)
                },
                accessMode: AtlasClusterAccessMode.Standalone);
        }

        public static AtlasClusterSpec RegisterVanillaPsycastsExpanded()
        {
            var entropyMax = new AtlasExternalStatMod("PsychicEntropyMax", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_EntropyMax", "Neural Heat Limit");
            var entropyRec = new AtlasExternalStatMod("PsychicEntropyRecoveryRate", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_EntropyRec", "Neural Heat Recovery");
            var medGain = new AtlasExternalStatMod("MeditationFocusGain", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MeditationGain", "Meditation Psyfocus Gain");
            var psySens = new AtlasExternalStatMod("PsychicSensitivity", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_PsychicSensitivity", "Psychic Resonance");

            return BuildDiamondCluster(
                "vpe", "TM_Atlas_Cluster_VPE", "Psionic Convergence", "Vanilla Psycasts Expanded",
                AtlasAnchorBranch.Arcane, new Color(0.54f, 0.56f, 0.98f),
                gateStat: medGain,
                leftStat: entropyMax,
                rightStat: entropyRec,
                midStat: psySens,
                notable1Name: "Expanded Neural Conduit",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("PsychicEntropyMax", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_EntropyMax", "Neural Heat Limit"),
                    new AtlasExternalStatMod("PsychicSensitivity", 0.06f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_PsychicSensitivity", "Psychic Resonance")
                },
                notable2Name: "Astral Meditation",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("MeditationFocusGain", 0.10f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MeditationGain", "Meditation Psyfocus Gain"),
                    new AtlasExternalStatMod("PsychicEntropyRecoveryRate", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_EntropyRec", "Neural Heat Recovery")
                },
                keystoneName: "Archotech Resonance",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("PsychicEntropyMax", 0.15f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_EntropyMax", "Neural Heat Limit"),
                    new AtlasExternalStatMod("PsychicEntropyRecoveryRate", 0.15f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_EntropyRec", "Neural Heat Recovery"),
                    new AtlasExternalStatMod("MeditationFocusGain", 0.15f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MeditationGain", "Meditation Psyfocus Gain")
                },
                keystoneCustom: new[]
                {
                    new AtlasCustomEffectMod("rwom.manaRegen", 0.10f, "TM_Atlas_Stat_ManaRegen", "Mana Regeneration")
                },
                accessMode: AtlasClusterAccessMode.Standalone);
        }

        public static AtlasClusterSpec RegisterGravshipOdyssey()
        {
            var construct = new AtlasExternalStatMod("ConstructionSpeed", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ConstructionSpeed", "Construction Speed");
            var work = new AtlasExternalStatMod("WorkSpeedGlobal", 0.02f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_WorkSpeedGlobal", "Global Work Speed");
            var carry = new AtlasExternalStatMod("CarryingCapacity", 5f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_CarryingCapacity", "Carry Capacity", isFlat: true);
            var vacRes = new AtlasExternalStatMod("VacuumResistance", 0.03f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_VacuumRes", "Vacuum Resistance");

            return BuildDiamondCluster(
                "vge", "TM_Atlas_Cluster_VGE", "Starborne Engineering", "Odyssey / Gravship",
                AtlasAnchorBranch.Craft, new Color(0.26f, 0.78f, 0.94f),
                gateStat: construct,
                leftStat: work,
                rightStat: carry,
                midStat: vacRes,
                notable1Name: "Hull Fabrication",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("ConstructionSpeed", 0.09f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ConstructionSpeed", "Construction Speed"),
                    new AtlasExternalStatMod("WorkSpeedGlobal", 0.05f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_WorkSpeedGlobal", "Global Work Speed")
                },
                notable2Name: "Orbital Logistics",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("CarryingCapacity", 15f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_CarryingCapacity", "Carry Capacity", isFlat: true),
                    new AtlasExternalStatMod("VacuumResistance", 0.08f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_VacuumRes", "Vacuum Resistance")
                },
                keystoneName: "Aether Shipwrights",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("ConstructionSpeed", 0.15f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ConstructionSpeed", "Construction Speed"),
                    new AtlasExternalStatMod("WorkSpeedGlobal", 0.10f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_WorkSpeedGlobal", "Global Work Speed"),
                    new AtlasExternalStatMod("CarryingCapacity", 25f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_CarryingCapacity", "Carry Capacity", isFlat: true)
                },
                keystoneCustom: new[]
                {
                    new AtlasCustomEffectMod("rwom.vge.gravEfficiency", 0.15f, "TM_Atlas_ExtStat_GravEfficiency", "Gravship Arcane Efficiency")
                },
                accessMode: AtlasClusterAccessMode.Standalone);
        }

        public static AtlasClusterSpec RegisterKureClassExpansion()
        {
            var learn = new AtlasExternalStatMod("GlobalLearningFactor", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_GlobalLearningFactor", "Learning Speed");
            var emptyStat = default(AtlasExternalStatMod);

            return BuildDiamondCluster(
                "kure", "TM_Atlas_Cluster_Kure", "Grand Orders", "Kure's Class Expansion",
                AtlasAnchorBranch.Arcane, new Color(0.84f, 0.36f, 0.90f),
                gateStat: learn,
                leftStat: emptyStat,
                rightStat: emptyStat,
                midStat: emptyStat,
                notable1Name: "Arcane Ascension",
                notable1Stats: null,
                notable2Name: "Martial Ascension",
                notable2Stats: null,
                keystoneName: "Sovereign of Dual Paths",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("GlobalLearningFactor", 0.12f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_GlobalLearningFactor", "Learning Speed")
                },
                leftCustom: new[] { new AtlasCustomEffectMod("rwom.manaRegen", 0.03f, "TM_Atlas_Stat_ManaRegen", "Mana Regeneration") },
                rightCustom: new[] { new AtlasCustomEffectMod("rwom.staminaRegen", 0.03f, "TM_Atlas_Stat_StaminaRegen", "Stamina Regeneration") },
                midCustom: new[] { new AtlasCustomEffectMod("rwom.classXp", 0.04f, "TM_Atlas_Stat_ClassXpGain", "Class Experience Gain") },
                notable1Custom: new[]
                {
                    new AtlasCustomEffectMod("rwom.maxMana", 0.08f, "TM_Atlas_Stat_MaxMana", "Maximum Mana"),
                    new AtlasCustomEffectMod("rwom.manaRegen", 0.08f, "TM_Atlas_Stat_ManaRegen", "Mana Regeneration")
                },
                notable2Custom: new[]
                {
                    new AtlasCustomEffectMod("rwom.maxStamina", 0.08f, "TM_Atlas_Stat_MaxStamina", "Maximum Stamina"),
                    new AtlasCustomEffectMod("rwom.staminaRegen", 0.08f, "TM_Atlas_Stat_StaminaRegen", "Stamina Regeneration")
                },
                keystoneCustom: new[]
                {
                    new AtlasCustomEffectMod("rwom.classXp", 0.18f, "TM_Atlas_Stat_ClassXpGain", "Class Experience Gain"),
                    new AtlasCustomEffectMod("rwom.maxMana", 0.12f, "TM_Atlas_Stat_MaxMana", "Maximum Mana"),
                    new AtlasCustomEffectMod("rwom.maxStamina", 0.12f, "TM_Atlas_Stat_MaxStamina", "Maximum Stamina")
                });
        }

        public static AtlasClusterSpec RegisterRoyalty()
        {
            var social = new AtlasExternalStatMod("SocialImpact", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact");
            var nego = new AtlasExternalStatMod("NegotiationAbility", 0.04f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_Negotiation", "Negotiation & Recruitment");
            var arrest = new AtlasExternalStatMod("ArrestSuccessChance", 0.04f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ArrestChance", "Arrest & Warden Control");
            var trade = new AtlasExternalStatMod("TradePriceImprovement", 0.025f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Trade Price Improvement");
            var med = new AtlasExternalStatMod("MeditationFocusGain", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MeditationGain", "Meditation Psyfocus Gain");
            var entropyRec = new AtlasExternalStatMod("PsychicEntropyRecoveryRate", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_EntropyRec", "Neural Heat Recovery");

            var b = AtlasClusterBuilder.Create(
                    "royalty", "TM_Atlas_Cluster_Royalty", "Noble Order", "Royalty",
                    AtlasAnchorBranch.Vitality, new Color(0.94f, 0.76f, 0.30f))
                .AsStandalone();

            // Standalone Core Gate
            b.AddNode("gate", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_gate", "Noble Order", 0f, 0f, 1, new[] { social });

            // Left Wing: Diplomacy, Negotiation & Prisoner Recruitment
            b.AddNode("l1", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_l1", "Negotiation & Recruitment", 74f, -66f, 1, new[] { nego });
            b.AddNode("l2", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_l2", "Arrest & Warden Control", 148f, -110f, 1, new[] { arrest });
            b.AddNode("n1", AtlasClusterNodeTier.Notable, "TM_Atlas_Ext_royalty_n1", "Royal Wardens & Envoys", 158f, -52f, 3, new[]
            {
                new AtlasExternalStatMod("NegotiationAbility", 0.09f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_Negotiation", "Negotiation & Recruitment"),
                new AtlasExternalStatMod("ArrestSuccessChance", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ArrestChance", "Arrest & Warden Control")
            });
            b.AddNode("l3", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_l3", "Negotiation & Recruitment", 236f, -86f, 1, new[] { nego });

            // Center Spine: Royal Court, Social & Trade
            b.AddNode("m1", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_m1", "Trade Price Improvement", 82f, 0f, 1, new[] { trade });
            b.AddNode("m2", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_m2", "Social Impact", 165f, 0f, 1, new[] { social });
            b.AddNode("n3", AtlasClusterNodeTier.Notable, "TM_Atlas_Ext_royalty_n3", "Sovereign Charter", 244f, 0f, 3, new[]
            {
                new AtlasExternalStatMod("SocialImpact", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact"),
                new AtlasExternalStatMod("TradePriceImprovement", 0.05f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Trade Price Improvement")
            });

            // Right Wing: Noble Meditation & Psionic Composure
            b.AddNode("r1", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_r1", "Meditation Psyfocus Gain", 74f, +66f, 1, new[] { med });
            b.AddNode("r2", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_r2", "Neural Heat Recovery", 148f, +110f, 1, new[] { entropyRec });
            b.AddNode("n2", AtlasClusterNodeTier.Notable, "TM_Atlas_Ext_royalty_n2", "Imperial Meditation", 158f, +52f, 3, new[]
            {
                new AtlasExternalStatMod("MeditationFocusGain", 0.09f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MeditationGain", "Meditation Psyfocus Gain"),
                new AtlasExternalStatMod("PsychicEntropyRecoveryRate", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_EntropyRec", "Neural Heat Recovery")
            });
            b.AddNode("r3", AtlasClusterNodeTier.Minor, "TM_Atlas_Ext_royalty_r3", "Meditation Psyfocus Gain", 236f, +86f, 1, new[] { med });

            // Apex Keystone
            b.AddNode("k1", AtlasClusterNodeTier.Keystone, "TM_Atlas_Ext_royalty_k1", "Crown of the Arcane Order", 328f, 0f, 6, new[]
            {
                new AtlasExternalStatMod("SocialImpact", 0.16f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact"),
                new AtlasExternalStatMod("NegotiationAbility", 0.16f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_Negotiation", "Negotiation & Recruitment"),
                new AtlasExternalStatMod("TradePriceImprovement", 0.08f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Trade Price Improvement"),
                new AtlasExternalStatMod("MeditationFocusGain", 0.12f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MeditationGain", "Meditation Psyfocus Gain")
            });

            b.Link("gate", "l1").Link("gate", "m1").Link("gate", "r1")
             .Link("l1", "l2").Link("l1", "n1").Link("l2", "l3").Link("n1", "l3").Link("n1", "m2")
             .Link("m1", "m2").Link("m2", "n3")
             .Link("r1", "r2").Link("r1", "n2").Link("r2", "r3").Link("n2", "r3").Link("n2", "m2")
             .Link("l3", "k1").Link("n3", "k1").Link("r3", "k1");

            return b.Register();
        }

        public static AtlasClusterSpec RegisterGiddyUp()
        {
            var mountSpeed = new AtlasExternalStatMod("MoveSpeed", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountSpeed", "Tamed Mount Speed");
            var mountArmor = new AtlasExternalStatMod("ArmorRating_Sharp", 0.03f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountArmor", "Tamed Mount Armor");
            var mountCarry = new AtlasExternalStatMod("CarryingCapacity", 6f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountCarry", "Tamed Mount Carry Capacity", isFlat: true);
            var train = new AtlasExternalStatMod("TrainAnimalChance", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_TrainAnimalChance", "Animal Training Chance");

            return BuildDiamondCluster(
                "giddyup", "TM_Atlas_Cluster_GiddyUp", "Cavalry Mastery", "Giddy-Up",
                AtlasAnchorBranch.Nature, new Color(0.36f, 0.84f, 0.48f),
                gateStat: mountSpeed,
                leftStat: mountArmor,
                rightStat: mountCarry,
                midStat: train,
                notable1Name: "Armored Chargers",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("ArmorRating_Sharp", 0.08f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountArmor", "Tamed Mount Armor"),
                    new AtlasExternalStatMod("MoveSpeed", 0.06f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountSpeed", "Tamed Mount Speed")
                },
                notable2Name: "Caravan Steeds",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("CarryingCapacity", 18f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountCarry", "Tamed Mount Carry Capacity", isFlat: true),
                    new AtlasExternalStatMod("TrainAnimalChance", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_TrainAnimalChance", "Animal Training Chance")
                },
                keystoneName: "Windstrider Cavalry",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("MoveSpeed", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountSpeed", "Tamed Mount Speed"),
                    new AtlasExternalStatMod("ArmorRating_Sharp", 0.12f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountArmor", "Tamed Mount Armor"),
                    new AtlasExternalStatMod("CarryingCapacity", 30f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.TamedAnimals, "TM_Atlas_ExtStat_MountCarry", "Tamed Mount Carry Capacity", isFlat: true)
                });
        }

        public static AtlasClusterSpec RegisterSimpleSidearms()
        {
            var aim = new AtlasExternalStatMod("AimingDelayFactor", 0.025f, AtlasExternalStatMode.FactorInverse, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_AimingSpeed", "Aiming Speed");
            var meleeHit = new AtlasExternalStatMod("MeleeHitChance", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_MeleeHitChance", "Melee Hit Chance");
            var shootAcc = new AtlasExternalStatMod("ShootingAccuracyPawn", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ShootingAccuracy", "Shooting Accuracy");
            var dodge = new AtlasExternalStatMod("MeleeDodgeChance", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_MeleeDodgeChance", "Melee Dodge Chance");

            return BuildDiamondCluster(
                "sidearms", "TM_Atlas_Cluster_Sidearms", "Arsenal Switching", "Simple Sidearms",
                AtlasAnchorBranch.Warfare, new Color(0.92f, 0.56f, 0.24f),
                gateStat: aim,
                leftStat: meleeHit,
                rightStat: shootAcc,
                midStat: dodge,
                notable1Name: "Close-Quarters Reflex",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("MeleeHitChance", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_MeleeHitChance", "Melee Hit Chance"),
                    new AtlasExternalStatMod("MeleeDodgeChance", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_MeleeDodgeChance", "Melee Dodge Chance")
                },
                notable2Name: "Quick-Draw Marksman",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("ShootingAccuracyPawn", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ShootingAccuracy", "Shooting Accuracy"),
                    new AtlasExternalStatMod("AimingDelayFactor", 0.07f, AtlasExternalStatMode.FactorInverse, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_AimingSpeed", "Aiming Speed")
                },
                keystoneName: "Master of Every Blade",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("MeleeHitChance", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_MeleeHitChance", "Melee Hit Chance"),
                    new AtlasExternalStatMod("ShootingAccuracyPawn", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ShootingAccuracy", "Shooting Accuracy"),
                    new AtlasExternalStatMod("AimingDelayFactor", 0.12f, AtlasExternalStatMode.FactorInverse, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_AimingSpeed", "Aiming Speed")
                });
        }

        public static AtlasClusterSpec RegisterJewelry()
        {
            var labor = new AtlasExternalStatMod("GeneralLaborSpeed", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_GeneralLaborSpeed", "Crafting & Labor Speed");
            var trade = new AtlasExternalStatMod("TradePriceImprovement", 0.02f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Trade Price Improvement");
            var social = new AtlasExternalStatMod("SocialImpact", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact");
            var work = new AtlasExternalStatMod("WorkSpeedGlobal", 0.02f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_WorkSpeedGlobal", "Global Work Speed");

            return BuildDiamondCluster(
                "jewelry", "TM_Atlas_Cluster_Jewelry", "Lapidary Guild", "Jewelry",
                AtlasAnchorBranch.Craft, new Color(0.92f, 0.44f, 0.74f),
                gateStat: labor,
                leftStat: trade,
                rightStat: social,
                midStat: work,
                notable1Name: "Faceted Perfection",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("GeneralLaborSpeed", 0.09f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_GeneralLaborSpeed", "Crafting & Labor Speed"),
                    new AtlasExternalStatMod("WorkSpeedGlobal", 0.05f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_WorkSpeedGlobal", "Global Work Speed")
                },
                notable2Name: "Gilded Prestige",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("TradePriceImprovement", 0.05f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Trade Price Improvement"),
                    new AtlasExternalStatMod("SocialImpact", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact")
                },
                keystoneName: "Grand Jeweler's Atelier",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("GeneralLaborSpeed", 0.15f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_GeneralLaborSpeed", "Crafting & Labor Speed"),
                    new AtlasExternalStatMod("TradePriceImprovement", 0.08f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Trade Price Improvement"),
                    new AtlasExternalStatMod("SocialImpact", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact")
                },
                accessMode: AtlasClusterAccessMode.Standalone);
        }

        public static AtlasClusterSpec RegisterBiotech()
        {
            var immunity = new AtlasExternalStatMod("ImmunityGainSpeed", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ImmunityGain", "Immunity Gain Speed");
            var toxRes = new AtlasExternalStatMod("ToxicEnvironmentResistance", 0.04f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ToxRes", "Toxic Environment Resistance");
            var learn = new AtlasExternalStatMod("GlobalLearningFactor", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_GlobalLearningFactor", "Child & Lineage Learning");
            var tend = new AtlasExternalStatMod("MedicalTendQuality", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MedTend", "Xenogenetic Care");

            return BuildDiamondCluster(
                "biotech", "TM_Atlas_Cluster_Biotech", "Arcane Xenogenetics", "Biotech",
                AtlasAnchorBranch.Medicine, new Color(0.32f, 0.88f, 0.72f),
                gateStat: immunity,
                leftStat: toxRes,
                rightStat: learn,
                midStat: tend,
                notable1Name: "Purified Genome",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("ToxicEnvironmentResistance", 0.10f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ToxRes", "Toxic Environment Resistance"),
                    new AtlasExternalStatMod("ImmunityGainSpeed", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ImmunityGain", "Immunity Gain Speed")
                },
                notable2Name: "Bloodline Awakening",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("GlobalLearningFactor", 0.09f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_GlobalLearningFactor", "Child & Lineage Learning")
                },
                notable2Custom: new[]
                {
                    new AtlasCustomEffectMod("rwom.classXp", 0.08f, "TM_Atlas_Stat_ClassXpGain", "Class Experience Gain")
                },
                keystoneName: "Sovereign Xenogerm Lineage",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("ImmunityGainSpeed", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ImmunityGain", "Immunity Gain Speed"),
                    new AtlasExternalStatMod("ToxicEnvironmentResistance", 0.16f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ToxRes", "Toxic Environment Resistance"),
                    new AtlasExternalStatMod("GlobalLearningFactor", 0.12f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_GlobalLearningFactor", "Child & Lineage Learning")
                },
                keystoneCustom: new[]
                {
                    new AtlasCustomEffectMod("rwom.classXp", 0.12f, "TM_Atlas_Stat_ClassXpGain", "Class Experience Gain")
                },
                accessMode: AtlasClusterAccessMode.Standalone);
        }

        public static AtlasClusterSpec RegisterIdeology()
        {
            var conv = new AtlasExternalStatMod("ConversionPower", 0.04f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ConversionPower", "Conversion Power");
            var cert = new AtlasExternalStatMod("CertaintyLossFactor", 0.04f, AtlasExternalStatMode.FactorInverse, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CertaintyGuard", "Faith Certainty");
            var social = new AtlasExternalStatMod("SocialImpact", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact");
            var suppress = new AtlasExternalStatMod("SuppressionPower", 0.04f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SuppressionPower", "Warden Suppression");

            return BuildDiamondCluster(
                "ideology", "TM_Atlas_Cluster_Ideology", "Sacred Doctrines", "Ideology",
                AtlasAnchorBranch.Vitality, new Color(0.95f, 0.62f, 0.28f),
                gateStat: social,
                leftStat: conv,
                rightStat: cert,
                midStat: suppress,
                notable1Name: "Evangelists of the Veil",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("ConversionPower", 0.10f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ConversionPower", "Conversion Power"),
                    new AtlasExternalStatMod("SocialImpact", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact")
                },
                notable2Name: "Unbreakable Creed",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("CertaintyLossFactor", 0.12f, AtlasExternalStatMode.FactorInverse, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CertaintyGuard", "Faith Certainty"),
                    new AtlasExternalStatMod("SuppressionPower", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SuppressionPower", "Warden Suppression")
                },
                keystoneName: "High Conclave Covenant",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("ConversionPower", 0.16f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ConversionPower", "Conversion Power"),
                    new AtlasExternalStatMod("CertaintyLossFactor", 0.18f, AtlasExternalStatMode.FactorInverse, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CertaintyGuard", "Faith Certainty"),
                    new AtlasExternalStatMod("SocialImpact", 0.12f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Social Impact")
                },
                accessMode: AtlasClusterAccessMode.Standalone);
        }

        public static AtlasClusterSpec RegisterAnomaly()
        {
            var study = new AtlasExternalStatMod("StudyEfficiency", 0.04f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_StudyEff", "Dark Study Efficiency");
            var research = new AtlasExternalStatMod("ResearchSpeed", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ResearchSpeed", "Occult Research Speed");
            var psySens = new AtlasExternalStatMod("PsychicSensitivity", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_PsychicSensitivity", "Void Attunement");
            var mental = new AtlasExternalStatMod("MentalBreakThreshold", 0.015f, AtlasExternalStatMode.OffsetSubtract, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SanityWard", "Void Sanity Ward");

            return BuildDiamondCluster(
                "anomaly", "TM_Atlas_Cluster_Anomaly", "Void Containment", "Anomaly",
                AtlasAnchorBranch.Arcane, new Color(0.76f, 0.24f, 0.38f),
                gateStat: study,
                leftStat: research,
                rightStat: mental,
                midStat: psySens,
                notable1Name: "Bioferrite Metallurgy",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("StudyEfficiency", 0.10f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_StudyEff", "Dark Study Efficiency"),
                    new AtlasExternalStatMod("ResearchSpeed", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ResearchSpeed", "Occult Research Speed")
                },
                notable2Name: "Occult Mindshield",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("MentalBreakThreshold", 0.03f, AtlasExternalStatMode.OffsetSubtract, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SanityWard", "Void Sanity Ward")
                },
                notable2Custom: new[]
                {
                    new AtlasCustomEffectMod("rwom.manaRegen", 0.06f, "TM_Atlas_Stat_ManaRegen", "Mana Regeneration")
                },
                keystoneName: "Archotech Shard Sanctum",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("StudyEfficiency", 0.18f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_StudyEff", "Dark Study Efficiency"),
                    new AtlasExternalStatMod("ResearchSpeed", 0.12f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ResearchSpeed", "Occult Research Speed"),
                    new AtlasExternalStatMod("MentalBreakThreshold", 0.05f, AtlasExternalStatMode.OffsetSubtract, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SanityWard", "Void Sanity Ward")
                },
                keystoneCustom: new[]
                {
                    new AtlasCustomEffectMod("rwom.maxMana", 0.10f, "TM_Atlas_Stat_MaxMana", "Maximum Mana")
                },
                accessMode: AtlasClusterAccessMode.Standalone);
        }

        public static AtlasClusterSpec RegisterHospitality()
        {
            var nego = new AtlasExternalStatMod("NegotiationAbility", 0.035f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_Negotiation", "Guest Diplomacy");
            var trade = new AtlasExternalStatMod("TradePriceImprovement", 0.02f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Guest Trade Margin");
            var social = new AtlasExternalStatMod("SocialImpact", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Host Charm");
            var cook = new AtlasExternalStatMod("CookSpeed", 0.04f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CookSpeed", "Tavern Culinary Speed");

            return BuildDiamondCluster(
                "hospitality", "TM_Atlas_Cluster_Hospitality", "Arcane Sanctuary Inn", "Hospitality",
                AtlasAnchorBranch.Nature, new Color(0.96f, 0.78f, 0.44f),
                gateStat: social,
                leftStat: nego,
                rightStat: trade,
                midStat: cook,
                notable1Name: "Bardic Hearth",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("SocialImpact", 0.09f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Host Charm"),
                    new AtlasExternalStatMod("NegotiationAbility", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_Negotiation", "Guest Diplomacy")
                },
                notable2Name: "Merchant Quarter",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("TradePriceImprovement", 0.05f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Guest Trade Margin"),
                    new AtlasExternalStatMod("CookSpeed", 0.10f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_CookSpeed", "Tavern Culinary Speed")
                },
                keystoneName: "Grand Wayfarer Haven",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("SocialImpact", 0.15f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_SocialImpact", "Host Charm"),
                    new AtlasExternalStatMod("NegotiationAbility", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_Negotiation", "Guest Diplomacy"),
                    new AtlasExternalStatMod("TradePriceImprovement", 0.08f, AtlasExternalStatMode.OffsetAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_TradePrice", "Guest Trade Margin")
                });
        }

        public static AtlasClusterSpec RegisterDubsBadHygiene()
        {
            var tend = new AtlasExternalStatMod("MedicalTendQuality", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MedTend", "Sanitary Medical Care");
            var work = new AtlasExternalStatMod("WorkSpeedGlobal", 0.02f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_WorkSpeedGlobal", "Aqueduct Work Efficiency");
            var immunity = new AtlasExternalStatMod("ImmunityGainSpeed", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ImmunityGain", "Clean Water Immunity");
            var construct = new AtlasExternalStatMod("ConstructionSpeed", 0.03f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ConstructionSpeed", "Plumbing Construction");

            return BuildDiamondCluster(
                "dbh", "TM_Atlas_Cluster_DBH", "Elemental Aqueducts", "Dubs Bad Hygiene",
                AtlasAnchorBranch.Medicine, new Color(0.32f, 0.72f, 0.96f),
                gateStat: immunity,
                leftStat: tend,
                rightStat: construct,
                midStat: work,
                notable1Name: "Purified Springs",
                notable1Stats: new[]
                {
                    new AtlasExternalStatMod("ImmunityGainSpeed", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ImmunityGain", "Clean Water Immunity"),
                    new AtlasExternalStatMod("MedicalTendQuality", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MedTend", "Sanitary Medical Care")
                },
                notable2Name: "Thermal Bathhouses",
                notable2Stats: new[]
                {
                    new AtlasExternalStatMod("WorkSpeedGlobal", 0.06f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_WorkSpeedGlobal", "Aqueduct Work Efficiency"),
                    new AtlasExternalStatMod("ConstructionSpeed", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_ConstructionSpeed", "Plumbing Construction")
                },
                keystoneName: "Hydro-Arcane Sanctum",
                keystoneStats: new[]
                {
                    new AtlasExternalStatMod("ImmunityGainSpeed", 0.14f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_ImmunityGain", "Clean Water Immunity"),
                    new AtlasExternalStatMod("MedicalTendQuality", 0.12f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_ExtStat_MedTend", "Sanitary Medical Care"),
                    new AtlasExternalStatMod("WorkSpeedGlobal", 0.08f, AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists, "TM_Atlas_Stat_WorkSpeedGlobal", "Aqueduct Work Efficiency")
                });
        }
    }
}
