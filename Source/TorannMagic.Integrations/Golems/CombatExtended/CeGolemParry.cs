using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using TorannMagic.Golems;
using TorannMagic.Golems.Extended;
using Verse;

namespace TorannMagic.Integrations.Golems.CombatExtended
{
    // Combat Extended's parry for RoM golems (canParry in GolemCombat.xml). CE leaves two gaps:
    // - A pawn with a skill tracker gets one parry per 4 Melee levels. Golems have a tracker at Melee 0, so they would never parry.
    //   They get their race's maxParry instead, as CE does for animals.
    // - CE ripostes only with its own melee verbs and logs an error for any other. The hollow golem's decay touch and null cleave
    //   are RoM verbs, so they strike back here.
    internal static class CeGolemParry
    {
        private static Type raceExtension, meleeVerb;
        private static FieldInfo maxParry;
        private static Func<object, Pawn, int> getUsedParries;
        private static Action<Verb_MeleeAttack, LocalTargetInfo> applyStrike;
        private static readonly Dictionary<ThingDef, int> MaxParryByDef = new Dictionary<ThingDef, int>();

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive(CeGolemsStartup.PackageId)) return;
            MaxParryByDef.Clear();
            getUsedParries = null;
            applyStrike = null;

            Type tracker = AccessTools.TypeByName("CombatExtended.ParryTracker");
            raceExtension = AccessTools.TypeByName("CombatExtended.RacePropertiesExtensionCE");
            meleeVerb = AccessTools.TypeByName("CombatExtended.Verb_MeleeAttackCE");
            MethodInfo canParry = tracker == null ? null : AccessTools.Method(tracker, "CheckCanParry", new[] { typeof(Pawn) });
            MethodInfo usedParries = tracker == null ? null : AccessTools.Method(tracker, "GetUsedParriesFor", new[] { typeof(Pawn) });
            maxParry = raceExtension == null ? null : AccessTools.Field(raceExtension, "maxParry");
            if (canParry?.ReturnType != typeof(bool) || usedParries?.ReturnType != typeof(int) || maxParry?.FieldType != typeof(int))
            {
                GolemLog.WarnOnce("ce-parry-api", "Combat Extended parry tracker not found; golems parry only from Melee 4 up.");
            }
            else
            {
                getUsedParries = BuildUsedParriesDelegate(tracker, usedParries);
                harmony.Patch(canParry, postfix: new HarmonyMethod(typeof(CeGolemParry), nameof(CheckCanParry_Postfix)));
            }

            MethodInfo doParry = meleeVerb == null ? null :
                AccessTools.DeclaredMethod(meleeVerb, "DoParry", new[] { typeof(Pawn), typeof(Thing), typeof(bool), typeof(bool) });
            MethodInfo strike = AccessTools.Method(typeof(Verb_MeleeAttack), "ApplyMeleeDamageToTarget", new[] { typeof(LocalTargetInfo) });
            if (doParry == null || strike == null)
            {
                GolemLog.WarnOnce("ce-riposte-api", "Combat Extended riposte not found; the hollow golem may not strike back after a parry.");
                return;
            }
            applyStrike = BuildStrikeDelegate(strike);
            harmony.Patch(doParry, prefix: new HarmonyMethod(typeof(CeGolemParry), nameof(DoParry_Prefix)),
                postfix: new HarmonyMethod(typeof(CeGolemParry), nameof(DoParry_Postfix)));
        }

        private static Func<object, Pawn, int> BuildUsedParriesDelegate(Type trackerType, MethodInfo method)
        {
            var dm = new DynamicMethod(
                "CeGolemParry_GetUsedParries",
                typeof(int),
                new[] { typeof(object), typeof(Pawn) },
                typeof(CeGolemParry),
                skipVisibility: true);
            ILGenerator il = dm.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Castclass, trackerType);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(method.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, method);
            il.Emit(OpCodes.Ret);
            return (Func<object, Pawn, int>)dm.CreateDelegate(typeof(Func<object, Pawn, int>));
        }

        private static Action<Verb_MeleeAttack, LocalTargetInfo> BuildStrikeDelegate(MethodInfo method)
        {
            var dm = new DynamicMethod(
                "CeGolemParry_ApplyStrike",
                typeof(void),
                new[] { typeof(Verb_MeleeAttack), typeof(LocalTargetInfo) },
                typeof(CeGolemParry),
                skipVisibility: true);
            ILGenerator il = dm.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(method.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, method);
            if (method.ReturnType != typeof(void))
                il.Emit(OpCodes.Pop);
            il.Emit(OpCodes.Ret);
            return (Action<Verb_MeleeAttack, LocalTargetInfo>)dm.CreateDelegate(typeof(Action<Verb_MeleeAttack, LocalTargetInfo>));
        }

        private static int GetMaxParry(ThingDef def)
        {
            if (MaxParryByDef.TryGetValue(def, out int cached)) return cached;
            int value = -1;
            List<DefModExtension> extensions = def.modExtensions;
            if (extensions != null)
            {
                for (int i = 0; i < extensions.Count; i++)
                {
                    if (raceExtension.IsInstanceOfType(extensions[i]))
                    {
                        value = (int)maxParry.GetValue(extensions[i]);
                        break;
                    }
                }
            }
            MaxParryByDef[def] = value;
            return value;
        }

        // CE checks canParry before it asks the tracker, so this only runs for races that may parry
        private static void CheckCanParry_Postfix(object __instance, Pawn pawn, ref bool __result)
        {
            if (__result || !(pawn is TMPawnGolem) || pawn.def == null || getUsedParries == null) return;
            try
            {
                int limit = GetMaxParry(pawn.def);
                if (limit < 0) return;
                __result = getUsedParries(__instance, pawn) < limit;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("ce-parry", "Golem parry limit failed under Combat Extended; CE's own limit applies.", e);
            }
        }

        // A riposte with a RoM verb becomes a plain parry for CE, and the postfix lands the blow
        private static void DoParry_Prefix(Verb __instance, Pawn defender, ref bool isRiposte, out Verb __state)
        {
            __state = null;
            if (!isRiposte || __instance?.caster == null || !(defender is TMPawnGolem)) return;
            Verb verb = defender.meleeVerbs?.TryGetMeleeVerb(__instance.caster);
            if (!(verb is Verb_MeleeAttack) || verb is Verb_MeleeApplyHediff || meleeVerb.IsInstanceOfType(verb)) return;
            isRiposte = false;
            __state = verb;
        }

        private static void DoParry_Postfix(Verb __instance, Pawn defender, Verb __state)
        {
            if (__state == null || applyStrike == null) return;
            try
            {
                Thing attacker = __instance?.caster;
                if (attacker == null || !attacker.Spawned || defender == null || !defender.Spawned || defender.Dead) return;
                applyStrike((Verb_MeleeAttack)__state, new LocalTargetInfo(attacker));
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("ce-riposte", "Golem riposte failed under Combat Extended; the parry still applies.", e);
            }
        }
    }
}
