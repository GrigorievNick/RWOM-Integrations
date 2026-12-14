using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Verse;

namespace TorannMagic.Odyssey
{
    // The conditional VGE XML adds a native connector. No optional assembly is referenced by RWoM.
    public static class VgeOxygenBridge
    {
        const double OxygenPerMana = 10d;
        static Type cachedPropsType, cachedConnectorType, cachedNetType, cachedStorageType;
        static FieldInfo cachedPipeNetField, cachedNetDefField, cachedStoragesField, cachedMarkedForTransferField;
        static PropertyInfo cachedConnectorPipeNetProp, cachedStoragePipeNetProp, cachedAmountCanAcceptProp, cachedAmountStoredProp;
        static MethodInfo cachedAddResourceMethod;

        static bool PositiveFinite(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        static FieldInfo PipeNetField(object props)
        {
            if (props == null) return null;
            var t = props.GetType();
            if (t != cachedPropsType) { cachedPropsType = t; cachedPipeNetField = t.GetField("pipeNet"); }
            return cachedPipeNetField;
        }

        static ThingComp Connector(ThingWithComps parent)
        {
            var comps = parent?.AllComps;
            if (comps == null) return null;
            for (int i = 0; i < comps.Count; i++)
            {
                var c = comps[i];
                if (c != null && c.GetType().FullName == "PipeSystem.CompResource"
                    && (PipeNetField(c.props)?.GetValue(c.props) as Def)?.defName == "VGE_OxygenNet")
                    return c;
            }
            return null;
        }

        public static bool Available(ThingWithComps parent) => Connector(parent) != null;

        static void EnsureConnectorCache(Type t)
        {
            if (t == cachedConnectorType) return;
            cachedConnectorType = t;
            cachedConnectorPipeNetProp = t.GetProperty("PipeNet");
        }

        static void EnsureNetCache(Type t)
        {
            if (t == cachedNetType) return;
            cachedNetType = t;
            cachedNetDefField = t.GetField("def");
            cachedStoragesField = t.GetField("storages");
        }

        static void EnsureStorageCache(Type t)
        {
            if (t == cachedStorageType) return;
            cachedStorageType = t;
            cachedStoragePipeNetProp = t.GetProperty("PipeNet");
            cachedMarkedForTransferField = t.GetField("markedForTransfer");
            cachedAmountCanAcceptProp = t.GetProperty("AmountCanAccept");
            cachedAmountStoredProp = t.GetProperty("AmountStored");
            cachedAddResourceMethod = t.GetMethod("AddResource", new[] { typeof(float) });
        }

        public static void Supply(CompMagicalOxygen pump, ref double pending)
        {
            var connector = Connector(pump.parent);
            if (connector == null) return;
            try
            {
                EnsureConnectorCache(connector.GetType());
                var netProperty = cachedConnectorPipeNetProp;
                var net = netProperty?.GetValue(connector);
                if (net == null) return;
                EnsureNetCache(net.GetType());
                if ((cachedNetDefField?.GetValue(net) as Def)?.defName != "VGE_OxygenNet") return;
                var storages = cachedStoragesField?.GetValue(net) as IEnumerable;
                if (storages == null) return;
                var sourceMap = pump.parent.Map;
                var sourcePosition = pump.parent.Position;
                var sourceRotation = pump.parent.Rotation;
                var sourceFaction = pump.parent.Faction;
                bool Current() => pump.CanOperate && pump.OutputMode == OxygenOutputMode.PipeNetwork && pump.parent.Map == sourceMap
                    && pump.parent.Position == sourcePosition && pump.parent.Rotation == sourceRotation && pump.parent.Faction == sourceFaction
                    && ReferenceEquals(netProperty.GetValue(connector), net);
                var targets = storages.Cast<object>().OfType<ThingComp>().Where(c => c.GetType().FullName == "PipeSystem.CompResourceStorage").ToArray();
                bool Connected(ThingComp storage)
                {
                    EnsureStorageCache(storage.GetType());
                    return storage.parent != null && storage.parent.Spawned && !storage.parent.Destroyed && storage.parent.Map == sourceMap
                        && storage.parent.Faction == sourceFaction && ReferenceEquals(cachedStoragePipeNetProp?.GetValue(storage), net)
                        && !(bool)(cachedMarkedForTransferField?.GetValue(storage) ?? true);
                }
                double demand = 0d;
                foreach (var storage in targets)
                {
                    if (!Connected(storage)) continue;
                    var available = cachedAmountCanAcceptProp?.GetValue(storage);
                    if (available is float capacity && PositiveFinite(capacity)) demand += capacity;
                }
                if (!Current()) return;
                if (demand > pending)
                    pending += pump.SupplyPulse((float)Math.Min(float.MaxValue, (demand - pending) / OxygenPerMana)) * OxygenPerMana;
                foreach (var storage in targets)
                {
                    if (!Current()) return;
                    EnsureStorageCache(storage.GetType());
                    var stored = cachedAmountStoredProp;
                    var free = cachedAmountCanAcceptProp;
                    var add = cachedAddResourceMethod;
                    if (stored == null || free == null || add == null) continue;
                    if (!Connected(storage)) continue;
                    float capacity = (float)free.GetValue(storage);
                    if (!PositiveFinite(capacity)) continue;
                    // Native fuel payment can invoke callbacks. Retain pending output if the destination changes.
                    if (!Current() || !Connected(storage)) return;
                    capacity = (float)free.GetValue(storage);
                    float before = (float)stored.GetValue(storage);
                    if (!PositiveFinite(capacity) || !PositiveFinite((float)pending) || before < 0 || float.IsNaN(before) || float.IsInfinity(before)) continue;
                    float amount = (float)Math.Min(pending, capacity);
                    // Float storage must never round up past the paid credit.
                    float after = before + amount;
                    if ((double)after - before > pending)
                    {
                        after = BitConverter.ToSingle(BitConverter.GetBytes(BitConverter.ToInt32(BitConverter.GetBytes(after), 0) - 1), 0);
                        amount = after - before;
                    }
                    if (amount <= 0 || before + amount <= before) continue;
                    try { add.Invoke(storage, new object[] { amount }); }
                    finally
                    {
                        // AddResource sets the amount before notifying the designation manager.
                        // Even if that notification throws, do not replay credited oxygen.
                        double credited = (double)(float)stored.GetValue(storage) - before;
                        if (credited > 0) pending = Math.Max(0d, pending - credited);
                    }
                }
            }
            catch (Exception e)
            {
                Compatibility.TM_Log.Error("VGE oxygen transfer failed; paid oxygen retained where possible: " + (e.InnerException ?? e));
            }
        }
    }
}
