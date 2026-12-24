using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.Golems;
using TorannMagic.Golems.Extended;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations.Golems.BetterPawnControl
{
    // Golems follow the colonists' work policy of Better Pawn Control (the maintained fork): each golem has its own priorities per policy.
    // If that mod changes so that this no longer works, golems keep their work and the player is told in a letter and in the Golems window.
    internal static class BpcGolemWork
    {
        internal const string PackageId = "KyleMHB.BetterPawnControlForked";

        private static readonly List<TMPawnGolem> Golems = new List<TMPawnGolem>();
        private static Harmony harmony;
        private static MethodInfo activePolicy;
        private static FieldInfo policyId;
        private static MethodInfo workTabSwitchedOff;
        private static bool broken;
        private static bool letterSent;

        internal static bool ModActive => ModsConfig.IsActive(PackageId);

        internal static void Install(Harmony instance)
        {
            if (!ModActive) return;
            harmony = instance;
            if (AccessTools.Method(typeof(TMPawnGolem), "RefreshWork") == null || AccessTools.Method(typeof(TMPawnGolem), "HasWork") == null)
            {
                GolemLog.WarnOnce("bpc-rwom", "This RWoM version has no golem work priorities, so golems do not follow the policies of Better Pawn Control.");
                return;
            }
            try
            {
                Type manager = AccessTools.TypeByName("BetterPawnControlForked.WorkManager");
                Type policy = AccessTools.TypeByName("BetterPawnControlForked.Policy");
                Type link = AccessTools.TypeByName("BetterPawnControlForked.WorkLink");
                if (manager == null || policy == null || link == null) throw new MissingMemberException("work policy classes not found");
                MethodInfo load = AccessTools.Method(manager, "LoadState", new[] { typeof(List<>).MakeGenericType(link), typeof(List<Pawn>), policy });
                MethodInfo delete = AccessTools.Method(manager, "DeletePolicy", new[] { policy });
                activePolicy = AccessTools.Method(manager, "GetActivePolicy", Type.EmptyTypes);
                policyId = AccessTools.Field(policy, "id");
                if (load == null || delete == null || activePolicy?.ReturnType != policy || policyId?.FieldType != typeof(int))
                {
                    throw new MissingMemberException("work policy methods not found");
                }
                Type mods = AccessTools.TypeByName("BetterPawnControlForked.Widget_ModsAvailable");
                workTabSwitchedOff = mods == null ? null : AccessTools.PropertyGetter(mods, "DisableBPCOnWorkTab");
                harmony.Patch(delete, prefix: new HarmonyMethod(typeof(BpcGolemWork), nameof(DeletePolicy_Prefix)));
                harmony.Patch(load, prefix: new HarmonyMethod(typeof(BpcGolemWork), nameof(LoadState_Prefix)));
            }
            catch (Exception e)
            {
                Break(e);
            }
        }

        // Every way of applying a work policy ends here: the menu, the emergency button, and opening the Work tab.
        // Runs before the change, while the policy that is left is still the active one.
        private static void LoadState_Prefix(object __2)
        {
            if (broken || __2 == null) return;
            int before;
            int policy;
            try
            {
                before = (int)policyId.GetValue(activePolicy.Invoke(null, null));
                policy = (int)policyId.GetValue(__2);
            }
            catch (Exception e)
            {
                Break(e);
                return;
            }
            GolemWorkPolicies policies = Current.Game?.GetComponent<GolemWorkPolicies>();
            if (policies == null || Find.CurrentMap == null) return;
            // the map's own list is shared and includes golems at rest in their workstations
            Golems.Clear();
            foreach (Pawn pawn in Find.CurrentMap.mapPawns.PawnsInFaction(Faction.OfPlayer))
            {
                if (pawn is TMPawnGolem golem) Golems.Add(golem);
            }
            foreach (TMPawnGolem golem in Golems)
            {
                try
                {
                    policies.Switch(golem, before, policy);
                }
                catch (Exception e)
                {
                    GolemLog.ErrorOnce("bpc-switch", "Could not change the work of " + golem.LabelShort + " with the work policy.", e);
                }
            }
            Golems.Clear();
        }

        // Policy 0 cannot be deleted
        private static void DeletePolicy_Prefix(object __0)
        {
            if (broken || __0 == null) return;
            try
            {
                int policy = (int)policyId.GetValue(__0);
                if (policy > 0) Current.Game?.GetComponent<GolemWorkPolicies>()?.Forget(policy);
            }
            catch (Exception e)
            {
                Break(e);
            }
        }

        private static void Break(Exception e)
        {
            if (broken) return;
            broken = true;
            GolemLog.ErrorOnce("bpc-broken", "Golems no longer follow the work policies of Better Pawn Control: this version is not supported. They keep their current work.", e);
            try
            {
                harmony.Patch(AccessTools.Method(typeof(MainTabWindow_Golems), nameof(MainTabWindow_Golems.DoWindowContents)),
                    postfix: new HarmonyMethod(typeof(BpcGolemWork), nameof(GolemsWindow_Postfix)));
            }
            catch (Exception windowError)
            {
                GolemLog.ErrorOnce("bpc-window", "Could not add the note to the Golems window.", windowError);
            }
            if (Current.ProgramState == ProgramState.Playing) TellPlayerIfBroken();
        }

        // Once per start of the game
        internal static void TellPlayerIfBroken()
        {
            if (letterSent || !ShowNotice() || Current.Game == null) return;
            letterSent = true;
            Find.LetterStack.ReceiveLetter("RWOMI_BpcBrokenLabel".Translate(), "RWOMI_BpcBrokenText".Translate(), LetterDefOf.NeutralEvent);
        }

        // Not for players who switched the work policies off themselves
        private static bool ShowNotice()
        {
            if (!broken) return false;
            try
            {
                return workTabSwitchedOff == null || !(bool)workTabSwitchedOff.Invoke(null, null);
            }
            catch (Exception)
            {
                return true;
            }
        }

        // In the free strip below the table
        private static void GolemsWindow_Postfix(Rect __0)
        {
            if (!ShowNotice()) return;
            GUI.color = ColorLibrary.RedReadable;
            Widgets.Label(new Rect(__0.x, __0.yMax - 44f, __0.width, 44f), "RWOMI_BpcBrokenNote".Translate());
            GUI.color = Color.white;
        }
    }
}
