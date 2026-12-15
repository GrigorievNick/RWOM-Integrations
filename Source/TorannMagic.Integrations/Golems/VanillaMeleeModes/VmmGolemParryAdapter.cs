using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.Golems.Extended;
using Verse;

namespace TorannMagic.Integrations.Golems.VanillaMeleeModes
{
    /// <summary>
    /// Vanilla Melee Modes (Aliza.VanillaMeleeModes) adapter for the RoM stone golem parry.
    /// Registered only when Vanilla Melee Modes is active; without it RoM's own parry chances and texts apply.
    ///   - parry / counter chance bonus from VMM stat offsets on the golem's hediffs
    ///   - VMM's "Parry!" / "Counter!" texts and battle log rule packs
    /// Names only VMM def names and keys; no VMM assembly reference.
    /// </summary>
    public sealed class VmmGolemParryAdapter : IGolemParryAdapter
    {
        public const string PackageId = "Aliza.VanillaMeleeModes";
        private const string ParryStat = "VMM_MeleeParryChance";
        private const string CounterStat = "VMM_MeleeCounterChance";

        public float ParryChanceOffset(Pawn golem) => HediffOffset(golem, ParryStat);
        public float CounterChanceOffset(Pawn golem) => HediffOffset(golem, CounterStat);
        public string ParryText(Pawn golem) => Text("VMM_MoteText_Parry");
        public string CounterText(Pawn golem) => Text("VMM_MoteText_Counter");
        public void OnParried(Pawn golem, Pawn attacker) => LogEvent(golem, attacker, "VMM_Melee_Parried");
        public void OnCounter(Pawn golem, Pawn attacker) => LogEvent(golem, attacker, "VMM_Melee_CounterAttack");

        private static float HediffOffset(Pawn pawn, string statDefName)
        {
            float sum = 0f;
            List<Hediff> hs = pawn?.health?.hediffSet?.hediffs;
            if (hs == null) return 0f;
            for (int i = 0; i < hs.Count; i++)
            {
                List<StatModifier> offsets = hs[i]?.CurStage?.statOffsets;
                if (offsets == null) continue;
                for (int j = 0; j < offsets.Count; j++)
                    if (offsets[j].stat != null && offsets[j].stat.defName == statDefName) sum += offsets[j].value;
            }
            return sum;
        }

        private static string Text(string key) => key.CanTranslate() ? key.Translate().ToString() : null;

        private static void LogEvent(Pawn initiator, Pawn other, string rulePackDefName)
        {
            if (Find.BattleLog == null) return;
            RulePackDef rules = DefDatabase<RulePackDef>.GetNamedSilentFail(rulePackDefName);
            if (rules != null) Find.BattleLog.Add(new BattleLogEntry_Event(initiator, rules, other));
        }
    }

    [StaticConstructorOnStartup]
    public static class VmmGolemParryStartup
    {
        static VmmGolemParryStartup()
        {
            if (!ModsConfig.IsActive(VmmGolemParryAdapter.PackageId)) return;
            try
            {
                GolemHooks.Parry = new VmmGolemParryAdapter();
            }
            catch (Exception e)
            {
                Log.Warning("[RWoM Integrations] Vanilla Melee Modes golem parry adapter not registered: " + e.Message);
            }
        }
    }
}
