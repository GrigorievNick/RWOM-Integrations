using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.Golems.Extended;
using TorannMagic.Visuals;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations.Golems.CombatExtended
{
    // Stone golem smash under Combat Extended. GolemCombat.xml points the smash maneuver at CE's melee verb, so the blow on the
    // target goes through CE's dodge, parry, crit and penetration (the smash tool's ToolCE values). This postfix adds back what
    // RoM's Verb_GolemSmash does on a hit: the ground strike visuals and blunt damage to hostiles around the target, now with
    // the verb's CE blunt penetration instead of none. A dodged or parried smash has no ground strike.
    internal static class CeGolemSmash
    {
        private const float Radius = 2f;   // as Verb_GolemSmash
        private static ManeuverDef smash;
        private static PropertyInfo bluntPenetration;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive(CeGolemsStartup.PackageId)) return;
            Type verb = AccessTools.TypeByName("CombatExtended.Verb_MeleeAttackCE");
            MethodInfo apply = verb == null ? null : AccessTools.DeclaredMethod(verb, "ApplyMeleeDamageToTarget", new[] { typeof(LocalTargetInfo) });
            bluntPenetration = verb == null ? null : AccessTools.Property(verb, "ArmorPenetrationBlunt");
            smash = DefDatabase<ManeuverDef>.GetNamedSilentFail("TM_GolemSmashMD");
            if (apply == null || bluntPenetration?.PropertyType != typeof(float) || smash == null)
            {
                GolemLog.WarnOnce("ce-smash-api", "Combat Extended melee verb not found; the stone golem smash hits only its target under CE.");
                return;
            }
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(CeGolemSmash), nameof(GroundStrike)));
        }

        // Postfix on CombatExtended.Verb_MeleeAttackCE.ApplyMeleeDamageToTarget; runs only for the smash maneuver
        private static void GroundStrike(Verb __instance, LocalTargetInfo target)
        {
            if (__instance.maneuver != smash) return;
            try
            {
                Pawn caster = __instance.CasterPawn;
                Map map = caster?.Map;
                float amount = __instance.tool?.power ?? 0f;
                if (map == null || !target.IsValid || amount <= 0f) return;
                IntVec3 root = target.Cell;
                float penetration = (float)bluntPenetration.GetValue(__instance);

                Vector3 at = root.ToVector3Shifted();
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_EarthCrack, at, map, 2.5f, .25f, .25f, 1.75f, 0, 0, 0, Rand.Range(0, 360));
                TM_GpuSkillVfxDirector.SpawnPlume(map, at, 2.35f, 0.72f, TM_VisualSchool.Nature,
                    new Color(0.76f, 0.56f, 0.32f), new Color(1.00f, 0.84f, 0.50f),
                    alphaScale: 0.96f, impactMode: TM_GpuImpactMode.CrystalEarthSpikes, symmetry: 7f, twist: 1.0f);
                TM_GpuSkillVfxDirector.SpawnEjecta(map, at, 1.15f, TM_VisualSchool.Nature,
                    new Color(0.76f, 0.56f, 0.32f), new Color(1.00f, 0.84f, 0.50f), 0.85f);
                Find.CameraDriver.shaker.DoShake(.02f);

                int cellCount = GenRadial.NumCellsInRadius(Radius);
                for (int i = 0; i < cellCount; i++)
                {
                    IntVec3 cell = root + GenRadial.RadialPattern[i];
                    if (!cell.InBounds(map)) continue;
                    List<Thing> things = cell.GetThingList(map);
                    // backwards: damage can destroy things and shrink the list
                    for (int j = things.Count - 1; j >= 0; j--)
                    {
                        if (j >= things.Count) continue;
                        Thing t = things[j];
                        // the target already took CE's blow; only hostile pawns and buildings take the ground strike
                        if (t == target.Thing || t == caster || !(t is Pawn || t.def.category == ThingCategory.Building)) continue;
                        if (!t.HostileTo(caster)) continue;
                        TM_Action.DamageEntities(t, null, amount, penetration, DamageDefOf.Blunt, caster);
                    }
                }
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("ce-smash", "Stone golem smash ground strike failed under Combat Extended; the blow on the target still lands.", e);
            }
        }
    }
}
