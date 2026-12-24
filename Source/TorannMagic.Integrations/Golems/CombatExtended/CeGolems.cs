using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.Golems.Extended;
using TorannMagic.Integrations.Golems.VanillaMeleeModes;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations.Golems.CombatExtended
{
    // Combat Extended for the RoM golems series, by reflection only (no CE assembly reference).
    // Def values (armor, tools, body shapes, canParry, bolt penetration) are in CombatExtendedCompat/Patches/GolemCombat.xml.
    [StaticConstructorOnStartup]
    public static class CeGolemsStartup
    {
        public const string PackageId = "CETeam.CombatExtended";

        static CeGolemsStartup()
        {
            if (!ModsConfig.IsActive(PackageId)) return;
            Run("ce-parry", "golem parry", () => GolemHooks.Parry = new CeGolemParryAdapter());
            Run("ce-crab", "crab hauler carry weight", StatPart_CrabCarryWeight.Install);
            Run("ce-runeplate", "runeplate helm parry", StatPart_RuneplateParry.Install);
            Run("ce-ward", "ward sphere against CE rounds", CeWardSphere.Install);
            if (ModsConfig.IsActive(VmmGolemParryAdapter.PackageId))
                Log.Message("[RWoM] Golems: Combat Extended and Vanilla Melee Modes are both active. Golems and Brand: Melee use CE's parry and crit; " +
                    "VMM's melee modes reach them through VMM's own CE patch.");
        }

        private static void Run(string key, string what, Action install)
        {
            try
            {
                install();
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce(key, "Combat Extended " + what + " not set up; RoM's own behaviour applies.", e);
            }
        }
    }

    // RoM's golem parry steps aside: under CE golems parry with CE's own parry (canParry in GolemCombat.xml, CeGolemParry.cs),
    // which already halves or deflects the blow and ripostes, so a blow is never parried twice.
    // -1 keeps RoM's roll at or below 0 for any setting (the sliders stop at 75%).
    public sealed class CeGolemParryAdapter : IGolemParryAdapter
    {
        public float ParryChanceOffset(Pawn golem) => -1f;
        public float CounterChanceOffset(Pawn golem) => -1f;
        public string ParryText(Pawn golem) => null;
        public string CounterText(Pawn golem) => null;

        public void OnParried(Pawn golem, Pawn attacker)
        {
        }

        public void OnCounter(Pawn golem, Pawn attacker)
        {
        }
    }

    // CE sets caravan capacity (MassUtility.Capacity) and inventory weight from its CarryWeight stat, so RoM's crab hauler
    // capacity setting moves onto that stat: at least the setting, nothing while the pylon carapace is fitted (as without CE).
    public class StatPart_CrabCarryWeight : StatPart
    {
        internal static void Install()
        {
            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail("CarryWeight");
            if (stat == null)
            {
                GolemLog.WarnOnce("ce-crab-stat", "Combat Extended CarryWeight stat not found; the crab hauler uses CE's default carry weight.");
                return;
            }
            stat.parts ??= new List<StatPart>();
            for (int i = 0; i < stat.parts.Count; i++)
                if (stat.parts[i] is StatPart_CrabCarryWeight) return;
            stat.parts.Add(new StatPart_CrabCarryWeight { parentStat = stat });
        }

        private static Pawn Crab(StatRequest req)
        {
            Pawn p = req.Thing as Pawn;
            CarrierExtension ext = p?.def?.GetModExtension<CarrierExtension>();
            return ext != null && ext.massCapacity > 0f ? p : null;
        }

        private static float Capacity(Pawn crab) =>
            CompCrabPylon.HasPylon(crab) ? 0f : ModOptions.ExtendedSettings.Get.crabCaravanCapacity;

        public override void TransformValue(StatRequest req, ref float val)
        {
            Pawn crab = Crab(req);
            if (crab == null) return;
            float cap = Capacity(crab);
            val = cap <= 0f ? 0f : Mathf.Max(val, cap);
        }

        public override string ExplanationPart(StatRequest req)
        {
            Pawn crab = Crab(req);
            return crab == null ? null : crab.def.LabelCap + ": " + Capacity(crab).ToStringMass();
        }
    }

    // Ward spheres also shoot down CE rounds. CE rounds are not vanilla projectiles, so RoM's prefix on
    // Projectile.CheckForFreeInterceptBetween never sees them; CE's BlockerRegistry asks this callback instead.
    // Same rules as RoM's WardSpherePatch: hostile rounds landing in the ward, one roll per round and sphere.
    internal static class CeWardSphere
    {
        private static FieldInfo launcherField, destinationField;
        private static PropertyInfo exactPosition;
        private static MethodInfo intercept;
        private static List<CompWardSphere> active;
        private static readonly HashSet<long> rolled = new HashSet<long>();
        private static Game rolledGame;

        internal static void Install()
        {
            Type round = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            Type registry = AccessTools.TypeByName("CombatExtended.Compatibility.BlockerRegistry");
            MethodInfo register = registry == null ? null : AccessTools.Method(registry, "RegisterCheckForCollisionBetweenCallback");
            if (round != null)
            {
                launcherField = AccessTools.Field(round, "launcher");
                destinationField = AccessTools.Field(round, "Destination");
                exactPosition = AccessTools.Property(round, "ExactPosition");
                intercept = AccessTools.Method(round, "InterceptProjectile", new[] { typeof(object), typeof(Vector3), typeof(bool) });
            }
            // RoM's own list of spawned ward spheres (internal to Content)
            active = AccessTools.Field(typeof(CompWardSphere), "Active")?.GetValue(null) as List<CompWardSphere>;
            if (register == null || launcherField?.FieldType != typeof(Thing) || destinationField?.FieldType != typeof(Vector2) ||
                exactPosition?.PropertyType != typeof(Vector3) || intercept == null || active == null || register.GetParameters().Length != 1)
            {
                GolemLog.WarnOnce("ce-ward-api", "Combat Extended interception API not found; ward spheres only stop vanilla projectiles.");
                return;
            }
            Type callback = register.GetParameters()[0].ParameterType;
            register.Invoke(null, new object[] { Delegate.CreateDelegate(callback, AccessTools.Method(typeof(CeWardSphere), nameof(Check))) });
        }

        // CE calls this for every flying round each tick (and per thing it passes), so skip fast with no ward sphere spawned
        private static bool Check(Thing round, Vector3 from, Vector3 to)
        {
            if (active.Count == 0) return false;
            try
            {
                Map map = round.Map;
                if (map == null || !(launcherField.GetValue(round) is Thing launcher)) return false;
                if (Current.Game != rolledGame)
                {
                    rolled.Clear();
                    rolledGame = Current.Game;
                }
                int now = Find.TickManager.TicksGame;
                Vector2 dest = (Vector2)destinationField.GetValue(round);
                Vector3 at = (Vector3)exactPosition.GetValue(round);

                for (int i = 0; i < active.Count; i++)
                {
                    CompWardSphere w = active[i];
                    if (w == null || !w.CanGuard()) continue;
                    Pawn s = w.Sphere;
                    if (s.Map != map || !w.Ready(now)) continue;
                    if (!launcher.HostileTo(s.Faction)) continue;
                    float r = w.Props.radius;
                    // only rounds landing in the ward, and only once they are inside it
                    Vector3 sp = s.DrawPos;
                    float land = r + 1.5f;
                    if (new Vector2(dest.x - sp.x, dest.y - sp.z).sqrMagnitude > land * land) continue;
                    if (new Vector2(at.x - sp.x, at.z - sp.z).sqrMagnitude > r * r) continue;

                    long key = ((long)round.thingIDNumber << 32) | (uint)s.thingIDNumber;
                    if (!rolled.Add(key)) continue;
                    if (rolled.Count > 4000)
                    {
                        rolled.Clear();
                        rolled.Add(key);
                    }

                    if (w.Roll(at, now))
                    {
                        intercept.Invoke(round, new object[] { s, at, true });
                        return true;
                    }
                }
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("ce-ward-sphere", "Ward sphere against Combat Extended rounds failed; rounds fly normally.", e);
            }
            return false;
        }
    }
}
