using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.Golems;
using TorannMagic.Golems.Extended;
using Verse;

namespace TorannMagic.Integrations.Golems.CombatExtended
{
    // The runeplate helm's parry bonus on CE's MeleeParryChance, for golems near their master. RoM decides who gets it and how much.
    // Added last, so CE's Melee-level and limb factors do not scale it, and a golem at Melee 0 gets all of it.
    public class StatPart_RuneplateParry : StatPart
    {
        private static Func<Pawn, float> parryChanceFor;

        internal static void Install()
        {
            // Not in every RoM version: without the set there is nothing to add
            Type runeplate = typeof(CompCrabPylon).Assembly.GetType("TorannMagic.Golems.Extended.GolemRuneplate", false);
            if (runeplate == null) return;
            MethodInfo method = AccessTools.Method(runeplate, "ParryChanceFor", new[] { typeof(Pawn) });
            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail("MeleeParryChance");
            if (method == null || !method.IsStatic || method.ReturnType != typeof(float) || stat == null)
            {
                GolemLog.WarnOnce("ce-runeplate-api", "Runeplate parry or Combat Extended's MeleeParryChance not found; the runeplate helm gives golems no parry bonus.");
                return;
            }
            parryChanceFor = (Func<Pawn, float>)Delegate.CreateDelegate(typeof(Func<Pawn, float>), method);
            stat.parts ??= new List<StatPart>();
            for (int i = 0; i < stat.parts.Count; i++)
                if (stat.parts[i] is StatPart_RuneplateParry) return;
            stat.parts.Add(new StatPart_RuneplateParry { parentStat = stat });
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            // 0 = this golem cannot parry at all
            if (val <= 0f || !(req.Thing is TMPawnGolem golem)) return;
            float bonus = parryChanceFor(golem);
            if (bonus <= 0f) return;
            // CE's curve flattens values above 30% after the stat parts, so go through it: +10% stays +10% on the final chance
            SimpleCurve curve = parentStat.postProcessCurve;
            val = curve == null ? val + bonus : curve.EvaluateInverted(curve.Evaluate(val) + bonus);
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!(req.Thing is TMPawnGolem golem)) return null;
            float bonus = parryChanceFor(golem);
            return bonus <= 0f ? null : "TM_GolemRuneplateInspect".Translate(golem.TryGetComp<CompGolem>().pawnMaster.LabelShortCap) + ": +" + bonus.ToStringPercent();
        }
    }
}
