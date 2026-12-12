using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic.Achievements
{
    [HarmonyPatch]
    internal static class ClassOutcomeHooks
    {
        internal static IEnumerable<MethodBase> TargetMethods()
        {
            // Transaction boundaries only. Never patch storage, import, generation or editor APIs.
            string[] names = {
                "ClassInitiation.CompleteBook", "JobDriver_GladiatorInitiation.Complete", "ClassEnrollment.ChooseWanderer",
                "ClassEnrollment.ChooseCorpseChild", "CorpseChild.Complete",
                "ClassAscension.Complete", "WandererLessons.Read",
                "GladiatorMastery.Choose", "GladiatorAscension.Choose",
                "BladeMastery.Claim", "BladeAscension.Choose", "RangerMastery.Claim", "RangerAscension.Choose",
                "SniperMastery.Claim", "SniperAscension.Choose",
                "ApothecaryMartialPath.Claim", "CommanderMartialPath.Claim", "DeathKnightMartialPath.Claim",
                "FacelessMartialPath.Claim", "MonkMartialPath.Claim", "PsionicMartialPath.Claim",
                "ShadowWalkerMartialPath.Claim", "SuperSoldierMartialPath.Advance",
                "CustomClassProgression.TryEnrollSpecificBaseClass",
                "CustomClassProgression.TryEnrollAdvancedClass",
                "CustomClassProgression.TryAdvanceStage"
            };
            foreach (string name in names)
            {
                int split = name.LastIndexOf('.');
                var type = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression." + name.Substring(0, split), false);
                if (type == null)
                {
                    Log.Warning("[RWoM Integrations] Achievement hook type missing: " + name);
                    continue;
                }
                var methods = type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance)
                    .Where(m => m.Name == name.Substring(split+1) && m.ReturnType == typeof(bool)
                        && m.GetParameters().FirstOrDefault()?.ParameterType == typeof(Pawn));
                // CompleteBook's two-argument overload delegates to this one.
                var target = methods.SingleOrDefault(m => name != "ClassInitiation.CompleteBook" || m.GetParameters().Length == 3);
                if (target != null) yield return target;
                else Log.Warning("[RWoM Integrations] Achievement hook method missing or ambiguous: " + name);
            }
        }

        private static Dictionary<string,int> Snapshot(Pawn pawn) => pawn.GetComp<CompClassProgression>()?.State?.Disciplines
            .ToDictionary(p => p.ClassId, p => (int)p.Stage) ?? new Dictionary<string,int>();

        private static void Prefix(Pawn __0, out Dictionary<string,int> __state)
        {
            __state = null;
            try {
                if (Current.Game == null || __0 == null || __0.Faction != Faction.OfPlayer || __0.Dead || Scribe.mode != LoadSaveMode.Inactive) return;
                __state = Snapshot(__0);
            }
            catch (Exception error) { Log.Warning("[RWoM Integrations] Achievement snapshot failed: " + error); }
        }
        private static void Postfix(Pawn __0, bool __result, Dictionary<string,int> __state)
        {
            if (!__result || __state == null) return;
            try
            {
                var paths = __0.GetComp<CompClassProgression>()?.State?.Disciplines;
                if (paths == null) return;
                foreach (string milestone in MilestoneTransitions.Compare(__state, Snapshot(__0),
                    paths.ToDictionary(p => p.ClassId, p => (int)p.Domain), true))
                    MilestoneDelivery.Committed(milestone);
            }
            catch (Exception error) { Log.Warning("[RWoM Integrations] Achievement outcome failed: " + error); }
        }
    }
}
