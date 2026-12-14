using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TorannMagic.Resources;
using Verse;

namespace TorannMagic.Integrations
{
    // Optional provider: never alter deposits or mining payment, only planning estimates.
    internal static class ColonyManagerAdapter
    {
        static readonly FieldInfo Yield = AccessTools.Field(typeof(MineableMagicyte), "magicyteYield");
        static MethodInfo counted, allowed, disallowed, staticCount;
        static FieldInfo designations;
        static PropertyInfo manager;
        static PropertyInfo countValueProperty;
        static readonly ConditionalWeakTable<object, object> PendingLoad = new ConditionalWeakTable<object, object>();

        internal static void Install(Harmony harmony)
        {
            var type = AccessTools.TypeByName("ColonyManagerRedux.Managers.ManagerJob_Mining");
            if (type == null) return;
            var instanceCount = AccessTools.Method(type, "GetCountInMineral", new[] { typeof(Mineable) });
            var aggregate = AccessTools.Method(type, "GetCountInDesignationsCoroutine");
            var addDesignation = AccessTools.Method(type, "AddDesignation", new[] { typeof(Designation) });
            var exposeData = AccessTools.Method(type, "ExposeData");
            // The generic base also declares a gather overload. Select this concrete
            // override rather than ambiguous name-only lookup across the hierarchy.
            var gather = AccessTools.GetDeclaredMethods(type).SingleOrDefault(m => m.Name == "GatherJobDataCoroutine");
            counted = AccessTools.Method(type, "Counted", new[] { typeof(ThingDef) });
            allowed = AccessTools.Method(type, "Allowed", new[] { typeof(ThingDef) });
            disallowed = AccessTools.Method(type, "IsDisallowedDesignation");
            staticCount = AccessTools.Method(type, "GetCountInMineral", new[] { typeof(ThingDef) });
            designations = AccessTools.Field(type, "_designations");
            manager = AccessTools.Property(type, "Manager");
            if (Yield == null || instanceCount == null || aggregate == null || addDesignation == null || exposeData == null || gather == null || counted == null ||
                allowed == null || disallowed == null || staticCount == null || designations == null ||
                manager == null || !aggregate.ReturnType.IsGenericType ||
                aggregate.ReturnType.GetGenericTypeDefinition() != typeof(IEnumerable<>))
            {
                Log.Warning("[RWoM Integrations] Unsupported Colony Manager mining API; estimates adapter not installed.");
                return;
            }
            harmony.Patch(instanceCount, postfix: new HarmonyMethod(typeof(ColonyManagerAdapter), nameof(MineralCount)));
            harmony.Patch(aggregate, postfix: new HarmonyMethod(AccessTools.Method(typeof(ColonyManagerAdapter), nameof(DesignationCount))
                .MakeGenericMethod(aggregate.ReturnType.GetGenericArguments())));
            harmony.Patch(addDesignation,
                prefix: new HarmonyMethod(typeof(ColonyManagerAdapter), nameof(NormalizeMiningTarget)));
            harmony.Patch(exposeData,
                postfix: new HarmonyMethod(typeof(ColonyManagerAdapter), nameof(MarkLoaded)));
            harmony.Patch(gather,
                prefix: new HarmonyMethod(typeof(ColonyManagerAdapter), nameof(RebindMiningDesignations)));
        }

        static void NormalizeMiningTarget(Designation __0)
        {
            // Mine is a cell designation. A Thing target cannot be indexed reliably
            // while map objects are still being restored during load.
            if (__0?.def == DesignationDefOf.Mine && __0.def.targetType == TargetType.Cell &&
                __0.target.Thing is MineableMagicyte ore && ore.Spawned)
                __0.target = ore.Position;
        }

        static void MarkLoaded(object __instance)
        {
            if (Scribe.mode == LoadSaveMode.PostLoadInit) PendingLoad.GetValue(__instance, _ => new object());
        }

        static void RebindMiningDesignations(object __instance)
        {
            // Bind once at the first gather, when map objects and designation indexes
            // are available, before the vendor drops unbound saved references.
            if (__instance == null || !PendingLoad.Remove(__instance)) return;
            var map = (manager.GetValue(__instance) as MapComponent)?.map;
            var owned = designations.GetValue(__instance) as IList;
            if (map == null || owned == null) return;
            for (int i = 0; i < owned.Count; i++)
            {
                var saved = owned[i] as Designation;
                if (saved?.def != DesignationDefOf.Mine || !saved.target.Cell.IsValid ||
                    !saved.target.Cell.InBounds(map) ||
                    !(saved.target.Cell.GetFirstMineable(map) is MineableMagicyte)) continue;
                var live = map.designationManager.DesignationAt(saved.target.Cell, saved.def);
                // Rebind only an already existing designation. Never recreate work the
                // player cancelled or take ownership of unrelated map designations.
                if (live != null) owned[i] = live;
            }
        }

        static int Deposit(object job, MineableMagicyte ore) =>
            (bool)counted.Invoke(job, new object[] { ore.def.building.mineableThing }) ? (int)Yield.GetValue(ore) : 0;

        static void MineralCount(object __instance, Mineable __0, ref int __result)
        {
            if (__0 is MineableMagicyte ore) __result = Deposit(__instance, ore);
        }

        static void DesignationCount<T>(object __instance, object __0, ref IEnumerable<T> __result)
        {
            __result = CorrectDesignations(__result, __instance, __0);
        }

        static IEnumerable<T> CorrectDesignations<T>(IEnumerable<T> original, object job, object count)
        {
            // Keep the vendor's coroutine, scheduling, hauling and deconstruction counting.
            foreach (var condition in original) yield return condition;
            var map = (manager.GetValue(job) as MapComponent)?.map;
            var owned = designations.GetValue(job) as IEnumerable;
            if (map == null || owned == null || count == null) yield break;
            int correction = 0;
            foreach (Designation designation in owned)
            {
                if (designation?.def != DesignationDefOf.Mine || !designation.target.Cell.IsValid ||
                    !designation.target.Cell.InBounds(map) ||
                    (bool)disallowed.Invoke(job, new object[] { designation })) continue;
                // Match the exact rock selection in the vendor's grouping pass.
                var things = map.thingGrid.ThingsListAtFast(designation.target.Cell);
                if (things.Count == 0 || !(things[0] is MineableMagicyte ore) ||
                    !(bool)allowed.Invoke(job, new object[] { ore.def })) continue;
                correction += Deposit(job, ore) - (int)staticCount.Invoke(job, new object[] { ore.def });
            }
            var value = countValueProperty;
            if (value == null || value.DeclaringType != count.GetType())
            {
                value = AccessTools.Property(count.GetType(), "Value");
                countValueProperty = value;
            }
            if (value != null)
                value.SetValue(count, (int)value.GetValue(count) + correction);
        }
    }
}
