using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;

namespace TorannMagic.Royalty;

public sealed class GuildCargoQuest : StolenArtifactQuest
{
    private const int RequiredSeniority = 5;
    protected override string SponsorDef => "TM_AssassinGuild";
    protected override string ArtifactDef => "TM_Royalty_CovenCargo";
    protected override string CachePartDef => "TM_Royalty_CovenCargoDepot";

    protected override bool CanSponsor(Faction faction)
        => FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority);

    protected override QuestPart_ReturnCampItem CreateObjective(Site site)
    {
        var replacement = ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_CargoDecoy"));
        QuestGen.quest.AddPart(new QuestPart_DropPods
        {
            inSignal = QuestGen.slate.Get<string>("inSignal"), mapParent = QuestGen.slate.Get<Map>("map").Parent,
            Things = new[] { replacement }, useTradeDropSpot = true, destroyItemsOnCleanup = false
        });
        return new QuestPart_GuildCargo { camp = site, replacement = replacement };
    }

    protected override void AddRewards(Faction sponsor, Map home, string success)
    {
        QuestGen.quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = sponsor, minimumTitle = sponsor.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        FactionContractRewards.Add(sponsor, home, success, favor: 14, goodwill: 20,
            new ThingDefCount(ThingDef.Named("RawMagicyte"), 65), new ThingDefCount(ThingDef.Named("TM_CastScroll_Blink"), 2));
    }
}

public sealed class QuestPart_GuildCargo : QuestPart_ReturnCampItem
{
    public Thing replacement;
    public bool swapped;
    protected override bool ReadyForDelivery => swapped;

    public override void QuestPartTick()
    {
        if (!swapped && Find.TickManager.TicksGame % 60 == 0 &&
            (replacement == null || replacement.Destroyed || camp is not { Destroyed: false }))
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        base.QuestPartTick();
    }

    public override void Cleanup()
    {
        if (!swapped && replacement is { Destroyed: false }) replacement.Destroy();
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref replacement, "replacement");
        Scribe_Values.Look(ref swapped, "swapped");
    }
}

public sealed class GenStep_CovenCargoDepot : GenStep_Scatterer
{
    public override int SeedPart => 183761327;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && cell.Standable(map) && cell.GetThingList(map).Count == 0;

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Thing cargo) return;
        var crate = (Building_CovenCargoCrate)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_CovenCargoCrate"));
        contents.TryTransferToContainer(cargo, crate.GetDirectlyHeldThings(), 1);
        GenSpawn.Spawn(crate, cell, map);
    }
}

public sealed class Building_CovenCargoCrate : Building_Casket
{
    public override bool CanOpen => false;

    private QuestPart_GuildCargo Contract => Find.QuestManager.QuestsListForReading
        .Where(quest => quest.State == QuestState.Ongoing)
        .SelectMany(quest => quest.PartsListForReading.OfType<QuestPart_GuildCargo>())
        .FirstOrDefault(part => !part.swapped && part.camp == Map?.Parent && part.artifact == ContainedThing);

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
    {
        foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
        if (Contract is not { replacement: { Destroyed: false } decoy }) yield break;

        var label = "TM_Royalty_SwapCargo".Translate();
        if (!pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly) ||
            !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) ||
            (!HasReplacement(pawn, decoy) && (!decoy.Spawned || decoy.Map != Map || decoy.IsForbidden(pawn) ||
                !pawn.CanReserveAndReach(decoy, PathEndMode.Touch, Danger.Deadly))))
        {
            yield return new FloatMenuOption(label + ": " + "TM_Royalty_SwapCargoNeedsDecoy".Translate(), null);
            yield break;
        }
        yield return new FloatMenuOption(label, () =>
            pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_Royalty_SwapCargo"), this, decoy), JobTag.Misc));
    }

    internal static bool HasReplacement(Pawn pawn, Thing decoy)
        => decoy.holdingOwner != null && (decoy.holdingOwner == pawn.inventory?.innerContainer || pawn.carryTracker?.CarriedThing == decoy);

    internal bool TrySwap(Pawn pawn, Thing decoy)
    {
        var contract = Contract;
        if (contract?.replacement != decoy || !HasReplacement(pawn, decoy) || pawn.inventory == null) return false;
        var source = decoy.holdingOwner;
        if (source.TryTransferToContainer(decoy, innerContainer, 1) != 1) return false;
        if (innerContainer.TryTransferToContainer(contract.artifact, pawn.inventory.innerContainer, 1) != 1)
        {
            innerContainer.TryTransferToContainer(decoy, source, 1);
            return false;
        }
        contract.swapped = true;
        contentsKnown = true;
        return true;
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        innerContainer.ClearAndDestroyContents();
        base.Destroy(mode);
    }
}

public sealed class JobDriver_SwapGuildCargo : JobDriver
{
    private Thing Decoy => job.GetTarget(TargetIndex.B).Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        job.count = 1;
        return Decoy != null && pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed) &&
            (Building_CovenCargoCrate.HasReplacement(pawn, Decoy) || pawn.Reserve(job.targetB, job, errorOnFailed: errorOnFailed));
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOnIncapable(PawnCapacityDefOf.Manipulation);
        this.FailOn(() => Decoy is not { Destroyed: false });
        var goToCrate = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_Jump.JumpIf(goToCrate, () => Building_CovenCargoCrate.HasReplacement(pawn, Decoy));
        yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.Touch).FailOnDespawnedNullOrForbidden(TargetIndex.B);
        yield return Toils_Haul.StartCarryThing(TargetIndex.B);
        yield return goToCrate;
        yield return Toils_General.WaitWith(TargetIndex.A, 420, useProgressBar: true, maintainPosture: true);
        yield return Toils_General.DoAtomic(() =>
        {
            if (((Building_CovenCargoCrate)job.targetA.Thing).TrySwap(pawn, Decoy)) return;
            EndJobWith(JobCondition.Incompletable);
        });
    }
}
