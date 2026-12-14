using System;
using System.Collections.Concurrent;
using Verse;
using Verse.AI;

namespace TorannMagic.Integrations
{
    // Optional framework ownership is separate from combat evidence. A support
    // cast must never make an otherwise peaceful NPC eligible for combat AI.
    public static class VefCastOwnership
    {
        private const byte FlagCastDriver = 1;
        private const byte FlagVerbCast = 2;
        private static readonly ConcurrentDictionary<Type, byte> TypeFlagsCache = new ConcurrentDictionary<Type, byte>();

        public static bool IsCasting(Pawn pawn)
        {
            if (pawn == null) return false;
            Type driverClass = pawn.CurJob?.def?.driverClass;
            if (driverClass != null && (GetFlags(driverClass) & FlagCastDriver) != 0) return true;
            // Protect an active framework warmup independently of the current job.
            // CompAbilities.currentlyCasting is not ownership evidence: it can be stale.
            if (pawn.stances?.curStance is Stance_Warmup warmup && warmup.verb != null)
            {
                return (GetFlags(warmup.verb.GetType()) & FlagVerbCast) != 0;
            }
            return false;
        }

        private static byte GetFlags(Type type)
        {
            if (TypeFlagsCache.TryGetValue(type, out byte cached)) return cached;
            byte computed = ComputeFlags(type);
            TypeFlagsCache[type] = computed;
            return computed;
        }

        private static byte ComputeFlags(Type type)
        {
            byte flags = 0;
            for (Type cur = type; cur != null; cur = cur.BaseType)
            {
                string fullName = cur.FullName;
                if (fullName == "VEF.Abilities.JobDriver_CastAbilityOnce"
                    || fullName == "VEF.Abilities.JobDriver_GotoTargetAndCastAbilityOnce")
                {
                    if (cur.Assembly.GetName().Name == "VEF") flags |= FlagCastDriver;
                }
                else if (fullName == "VEF.Abilities.Verb_CastAbility")
                {
                    if (cur.Assembly.GetName().Name == "VEF") flags |= FlagVerbCast;
                }
            }
            return flags;
        }
    }
}

