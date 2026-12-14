using System;
using System.Reflection;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Optional zero-dependency reflection bridge to Atmosphere Overhaul (AtmosphereOverhaul.RimWorld.AtmosphereInterface).
    /// - Feeds physical AO wind into RWoM's 1:1 viscous Aether &amp; Miasma simulation (high-inertia drag).
    /// - Pushes physical wind &amp; thermal impulses back into AO when RWoM Wind, Fire, or Ice spells are cast.
    /// </summary>
    public static class AtmosphereOverhaulAdapter
    {
        private delegate bool TryGetWindDelegate(Map map, IntVec3 cell, out Vector2 wind);

        private static TryGetWindDelegate tryGetWind;
        private static Func<Map, IntVec3, Vector2, bool> addWindImpulse;
        private static Func<Map, IntVec3, float, bool> addTemperatureDelta;
        private static bool installed;

        public static bool IsBound => tryGetWind != null;

        public static void Install()
        {
            if (installed) return;
            installed = true;

            Type apiType = GenTypes.GetTypeInAnyAssembly("AtmosphereOverhaul.RimWorld.AtmosphereInterface");
            if (apiType == null)
                return;

            MethodInfo mWind = apiType.GetMethod(
                "TryGetWind",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(Map), typeof(IntVec3), typeof(Vector2).MakeByRefType() },
                modifiers: null);
            if (mWind != null)
            {
                tryGetWind = (TryGetWindDelegate)Delegate.CreateDelegate(typeof(TryGetWindDelegate), mWind, throwOnBindFailure: false);
            }

            MethodInfo mImpulse = apiType.GetMethod(
                "AddWindImpulse",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(Map), typeof(IntVec3), typeof(Vector2) },
                modifiers: null);
            if (mImpulse != null)
            {
                addWindImpulse = (Func<Map, IntVec3, Vector2, bool>)Delegate.CreateDelegate(typeof(Func<Map, IntVec3, Vector2, bool>), mImpulse, throwOnBindFailure: false);
            }

            MethodInfo mTemp = apiType.GetMethod(
                "AddTemperatureDelta",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(Map), typeof(IntVec3), typeof(float) },
                modifiers: null);
            if (mTemp != null)
            {
                addTemperatureDelta = (Func<Map, IntVec3, float, bool>)Delegate.CreateDelegate(typeof(Func<Map, IntVec3, float, bool>), mTemp, throwOnBindFailure: false);
            }

            if (tryGetWind != null)
            {
                MapComponent_AetherFlow.ExternalWindProvider = SampleAmbientPhysicalWind;
                MapComponent_AetherFlow.ExternalSpellAtmosphereHook = OnSpellCastAtmosphereImpulse;
                Log.Message("[RWoM Integrations] Linked Aether Currents with Atmosphere Overhaul physical wind & thermal fields.");
            }
        }

        private static Vector2? SampleAmbientPhysicalWind(Map map, IntVec3 center)
        {
            if (tryGetWind == null || map == null) return null;

            // Sample 4 outer unroofed perimeter anchors + center to estimate ambient synoptic wind
            int w = map.Size.x;
            int h = map.Size.z;
            IntVec3[] probes =
            {
                new IntVec3(Mathf.Clamp(4, 0, w - 1), 0, h / 2),
                new IntVec3(Mathf.Clamp(w - 5, 0, w - 1), 0, h / 2),
                new IntVec3(w / 2, 0, Mathf.Clamp(4, 0, h - 1)),
                new IntVec3(w / 2, 0, Mathf.Clamp(h - 5, 0, h - 1)),
                center.InBounds(map) ? center : map.Center
            };

            Vector2 sum = Vector2.zero;
            int valid = 0;
            for (int i = 0; i < probes.Length; i++)
            {
                if (tryGetWind(map, probes[i], out Vector2 v) && !float.IsNaN(v.x) && !float.IsNaN(v.y))
                {
                    sum += v;
                    valid++;
                }
            }
            return valid > 0 ? (sum / valid) : (Vector2?)null;
        }

        private static void OnSpellCastAtmosphereImpulse(Pawn caster, IntVec3 targetCell, TMAbilityDef def, float strength)
        {
            if (caster?.Map == null || def == null) return;
            Map map = caster.Map;
            string n = def.defName ?? string.Empty;
            IntVec3 focus = targetCell.IsValid && targetCell.InBounds(map) ? targetCell : caster.Position;
            if (!focus.InBounds(map)) return;

            // 1. Wind / Cyclone / Weather spells push real air in Atmosphere Overhaul!
            if (addWindImpulse != null && (n.IndexOf("Wind", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Cyclone", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Storm", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Gale", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                Vector2 dir = new Vector2(focus.x - caster.Position.x, focus.z - caster.Position.z);
                if (dir.sqrMagnitude < 0.1f) dir = new Vector2(1f, 0.3f);
                Vector2 gust = dir.normalized * (6.5f * Mathf.Clamp(strength, 0.15f, 1.0f));
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        IntVec3 c = new IntVec3(focus.x + dx, 0, focus.z + dz);
                        if (c.InBounds(map)) addWindImpulse(map, c, gust);
                    }
                }
            }

            // 2. Fire & Ice spells nudge real local air temperature in Atmosphere Overhaul!
            if (addTemperatureDelta != null)
            {
                float tempDelta = 0f;
                if (n.IndexOf("Fire", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Ignite", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Sunfire", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tempDelta = 9.0f * strength;
                }
                else if (n.IndexOf("Ice", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Frost", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Blizzard", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Snow", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tempDelta = -10.0f * strength;
                }

                if (Mathf.Abs(tempDelta) > 0.1f)
                {
                    addTemperatureDelta(map, focus, tempDelta);
                }
            }
        }
    }
}
