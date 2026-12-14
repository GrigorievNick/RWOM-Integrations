using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TorannMagic.Royalty;

public sealed class LordJob_EnvoyAmbush : LordJob
{
    internal const string EndMemo = "TM_SecretOathEncounterEnded";
    private Thing envoy;

    public LordJob_EnvoyAmbush() { }
    internal LordJob_EnvoyAmbush(Thing target) => envoy = target;

    public override StateGraph CreateGraph()
    {
        var graph = new StateGraph();
        var assault = new LordToil_EnvoyAmbush(envoy);
        var withdraw = new LordToil_ExitMapAndDefendSelf();
        graph.AddToil(assault);
        graph.AddToil(withdraw);
        var end = new Transition(assault, withdraw);
        end.AddTrigger(new Trigger_Memo(EndMemo));
        graph.AddTransition(end);
        return graph;
    }

    public override void ExposeData() => Scribe_References.Look(ref envoy, "envoy");
}

internal sealed class LordToil_EnvoyAmbush : LordToil
{
    private readonly Thing envoy;
    internal LordToil_EnvoyAmbush(Thing target) => envoy = target;
    public override bool ForceHighStoryDanger => true;
    public override bool AllowSatisfyLongNeeds => false;

    public override void UpdateAllDuties()
    {
        var duty = DefDatabase<DutyDef>.GetNamed(envoy is Building ? "TM_Royalty_AssaultArchive" : "TM_Royalty_AssaultEnvoy");
        foreach (var pawn in lord.ownedPawns)
            pawn.mindState.duty = new PawnDuty(duty, envoy);
    }
}

public sealed class JobGiver_AssaultEnvoy : ThinkNode_JobGiver
{
    protected override Job TryGiveJob(Pawn pawn)
    {
        if (pawn.mindState.duty?.focus.Thing is not { Spawned: true, Destroyed: false } target || target is Pawn { Dead: true })
            return null;
        bool bashDoors = target is Building;
        if (!pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly, canBashDoors: bashDoors)) return null;
        var job = JobMaker.MakeJob(JobDefOf.AttackMelee, target);
        job.canBashDoors = bashDoors;
        return job;
    }
}
