using System.Collections.Generic;
using TorannMagic.Golems;
using Verse;

namespace TorannMagic.Integrations.Golems.BetterPawnControl
{
    // Golem work priorities for each work policy of Better Pawn Control, saved here and not in that mod's data
    public class GolemWorkPolicies : GameComponent
    {
        private List<GolemWorkRecord> records = new List<GolemWorkRecord>();

        public GolemWorkPolicies(Game game)
        {
        }

        public override void FinalizeInit()
        {
            LongEventHandler.ExecuteWhenFinished(BpcGolemWork.TellPlayerIfBroken);
        }

        // Keeps the golem's priorities under the policy it leaves and sets those stored for the new one.
        // Without stored priorities the golem goes on as it is.
        public void Switch(TMPawnGolem golem, int activeBefore, int policy)
        {
            GolemWorkRecord record = records.Find(r => r.golem == golem);
            if (record == null)
            {
                record = new GolemWorkRecord { golem = golem, current = activeBefore };
                records.Add(record);
            }
            // the same policy again, as when the Work tab opens: keep what the player changed since
            if (record.current == policy) return;
            golem.RefreshWork();
            if (golem.workSettings == null) return;
            if (record.current != GolemWorkRecord.Deleted) record.Store(record.current);
            record.Apply(policy);
            record.current = policy;
        }

        // Better Pawn Control gives the id of a deleted policy to a new one
        public void Forget(int policy)
        {
            foreach (GolemWorkRecord record in records)
            {
                record.priorities.Remove(policy);
                if (record.current == policy) record.current = GolemWorkRecord.Deleted;
            }
        }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                // Without Better Pawn Control its policies are gone from the save, and it would start its ids again
                if (!BpcGolemWork.ModActive) records.Clear();
                records.RemoveAll(r => r.golem == null || r.golem.Destroyed || r.golem.Dead);
            }
            Scribe_Collections.Look(ref records, "golemWorkRecords", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (records == null) records = new List<GolemWorkRecord>();
                records.RemoveAll(r => r?.golem == null);
            }
        }
    }

    public class GolemWorkRecord : IExposable
    {
        public const int Deleted = -1;

        public TMPawnGolem golem;
        // the policy that the golem's present priorities belong to
        public int current;
        public Dictionary<int, WorkPriorities> priorities = new Dictionary<int, WorkPriorities>();

        // Only work that the golem has, so that work it unlocks later is not switched off by an older policy
        public void Store(int policy)
        {
            var stored = new WorkPriorities();
            foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (golem.HasWork(work)) stored.byWork[work.defName] = golem.workSettings.GetPriority(work);
            }
            priorities[policy] = stored;
        }

        public void Apply(int policy)
        {
            if (!priorities.TryGetValue(policy, out WorkPriorities stored)) return;
            foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (!golem.HasWork(work) || golem.WorkTypeIsDisabled(work)) continue;
                if (!stored.byWork.TryGetValue(work.defName, out int priority)) continue;
                if (golem.workSettings.GetPriority(work) != priority) golem.workSettings.SetPriority(work, priority);
            }
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref golem, "golem");
            Scribe_Values.Look(ref current, "current");
            Scribe_Collections.Look(ref priorities, "priorities", LookMode.Value, LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && priorities == null) priorities = new Dictionary<int, WorkPriorities>();
        }
    }

    public class WorkPriorities : IExposable
    {
        public Dictionary<string, int> byWork = new Dictionary<string, int>();

        public void ExposeData()
        {
            Scribe_Collections.Look(ref byWork, "byWork", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && byWork == null) byWork = new Dictionary<string, int>();
        }
    }
}
