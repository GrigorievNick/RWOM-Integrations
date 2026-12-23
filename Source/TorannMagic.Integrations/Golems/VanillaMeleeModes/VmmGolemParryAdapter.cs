using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.Golems.Extended;
using TorannMagic.Integrations.Golems.CombatExtended;
using Verse;

namespace TorannMagic.Integrations.Golems.VanillaMeleeModes
{
    // Vanilla Melee Modes for the RoM stone golem parry: VMM parry/counter stat offsets from hediffs, VMM texts and battle log entries.
    // Uses VMM def names and keys only, no VMM assembly reference.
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

        // null keeps RoM's own text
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
        // Registered only with VMM active; otherwise RoM's own parry chances and texts apply.
        // With Combat Extended, CE parries for the stone golem and CeGolemsStartup registers its own adapter instead.
        static VmmGolemParryStartup()
        {
            if (!ModsConfig.IsActive(VmmGolemParryAdapter.PackageId) || ModsConfig.IsActive(CeGolemsStartup.PackageId)) return;
            try
            {
                GolemHooks.Parry = new VmmGolemParryAdapter();
            }
            catch (Exception e)
            {
                GolemLog.WarnOnce("vmm-parry", "Vanilla Melee Modes parry adapter not registered: " + e.Message);
            }
        }
    }
}
