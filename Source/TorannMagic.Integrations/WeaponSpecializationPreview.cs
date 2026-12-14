using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic.Integrations
{
    public sealed class WeaponSpecializationRow
    {
        public readonly string Key;
        public readonly float Before, After;
        public readonly bool Integer;

        public WeaponSpecializationRow(string key, float before, float after, bool integer = false)
        {
            Key = key; Before = before; After = after; Integer = integer;
        }
    }

    // Definition-only forecast. No StatWorker, ThingMaker, pawn, quality/material,
    // firing simulation, random state or mutable live verb participates in this model.
    public sealed class WeaponSpecializationPreview
    {
        public readonly List<WeaponSpecializationRow> Rows = new();
        public readonly bool Applies, Unsupported, RoundedBurst, RoundedInterval;
        public readonly string Reason;
        public readonly int Rank, MaxRank;

        private WeaponSpecializationPreview(ThingDef weapon, string school, int rank, int verbIndex)
        {
            MaxRank = SuperSoldierWeapons.MaxPowerRank(school);
            Rank = Math.Clamp(rank, 0, Math.Max(0, MaxRank));
            var verbs = weapon?.Verbs;
            var baseline = verbs != null && verbIndex >= 0 && verbIndex < verbs.Count ? verbs[verbIndex] : null;
            // Only the native, ordinary properties and firing class are verifiable.
            // A subclass can replace firing-field meaning even if it inherits Verb_Shoot.
            Unsupported = baseline == null || baseline.GetType() != typeof(VerbProperties) || baseline.verbClass != typeof(Verb_Shoot);
            bool known = school == "TM_PistolSpec" || school == "TM_RifleSpec" || school == "TM_ShotgunSpec";
            if (weapon == null || !known) Reason = "RWOMI_WeaponReason_None";
            else if (WeaponSpecializationSettings.Get(weapon.defName) == SuperSoldierWeaponCategory.Disabled) Reason = "RWOMI_WeaponReason_Disabled";
            else if (!SuperSoldierWeapons.Matches(weapon, school)) Reason = "RWOMI_WeaponReason_Mismatch";
            else if (Rank == 0) Reason = "RWOMI_WeaponReason_RankZero";
            else if (Unsupported || !WeaponSpecializationCatalog.Eligible(weapon)) Reason = "RWOMI_WeaponReason_Unsupported";
            else { Applies = true; Reason = "RWOMI_WeaponReason_Eligible"; }

            var enhanced = Applies ? SuperSoldierWeapons.Enhance(baseline, school, Rank) : baseline;
            AddStat("Damage", StatDefOf.RangedWeapon_DamageMultiplier);
            AddStat("Cooldown", StatDefOf.RangedWeapon_Cooldown);
            AddStat("Touch", StatDefOf.AccuracyTouch);
            AddStat("Short", StatDefOf.AccuracyShort);
            AddStat("Medium", StatDefOf.AccuracyMedium);
            AddStat("Long", StatDefOf.AccuracyLong);
            Add("Range", baseline?.range ?? 0, enhanced?.range ?? 0);
            Add("Warmup", baseline?.warmupTime ?? 0, enhanced?.warmupTime ?? 0);
            Add("Burst", baseline?.burstShotCount ?? 0, enhanced?.burstShotCount ?? 0, true);
            Add("Interval", baseline?.ticksBetweenBurstShots ?? 0, enhanced?.ticksBetweenBurstShots ?? 0, true);
            RoundedBurst = Applies && school != "TM_ShotgunSpec" && baseline.burstShotCount > 0 && enhanced.burstShotCount == baseline.burstShotCount;
            RoundedInterval = Applies && baseline.ticksBetweenBurstShots > 0 && enhanced.ticksBetweenBurstShots == baseline.ticksBetweenBurstShots;

            void AddStat(string key, StatDef stat)
            {
                float raw = weapon?.statBases?.FirstOrDefault(modifier => modifier?.stat == stat)?.value ?? stat?.defaultBaseValue ?? 0;
                float enhancedRaw = Applies ? raw * SuperSoldierWeapons.StatFactor(school, Rank, stat) : raw;
                // Live specialization multiplies the unfinalized value. Bound the
                // baseline and enhanced value independently, never multiply an
                // already capped baseline. Stat parts/post-process curves, scenario
                // factors and third-party finalization remain outside this forecast.
                Add(key, Limit(raw), Limit(enhancedRaw));
                float Limit(float value) => stat == null ? value : Math.Clamp(value, stat.minValue, stat.maxValue);
            }
        }

        private void Add(string key, float before, float after, bool integer = false) =>
            Rows.Add(new WeaponSpecializationRow("RWOMI_WeaponStat_" + key, before, after, integer));

        public static WeaponSpecializationPreview Build(ThingDef weapon, string school, int rank, int verbIndex = 0) =>
            new WeaponSpecializationPreview(weapon, school, rank, verbIndex);
    }
}
