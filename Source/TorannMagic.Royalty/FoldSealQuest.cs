using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Royalty;

public sealed class FoldSealQuest : QuestNode
{
    private const int RequiredSeniority = 5;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var fold, out var coven) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 15)) return;
        slate.Set("map", home);
        var ruins = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_FoldSealRuins");
        var site = SiteMaker.MakeSite(new[] { DefDatabase<SitePartDef>.GetNamed("BanditCamp"), ruins }, tile, coven,
            ifHostileThenMustRemainHostile: true, threatPoints: slate.Get("points", 500f));
        var part = site.parts.Single(candidate => candidate.def == ruins);
        var seal = (Building_FoldSeal)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_FoldSeal"));
        part.things = new ThingOwner<Thing>(part, oneStackOnly: true) { dontTickContents = true };
        part.things.TryAdd(seal);

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = fold, minimumTitle = fold.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        var objective = new QuestPart_FoldSeal { inSignalEnable = slate.Get<string>("inSignal"), seal = seal, site = site };
        quest.AddPart(objective);
        FactionContractRewards.Add(fold, home, objective.OutSignalCompleted, favor: 14, goodwill: 18,
            new ThingDefCount(ThingDef.Named("BookOfArcanist"), 1), new ThingDefCount(ThingDef.Named("RawMagicyte"), 65));
        quest.End(QuestEndOutcome.Success, inSignal: objective.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: objective.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(10 * GenDate.TicksPerDay);
    }

    private static bool FindParticipants(Slate slate, out Map home, out Faction fold, out Faction coven)
    {
        static bool Suitable(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Suitable(home)) home = Find.Maps.FirstOrDefault(Suitable);
        fold = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "Seers" &&
            !faction.defeated && faction.def.HasRoyalTitles && !faction.HostileTo(Faction.OfPlayer) &&
            FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_DarkCoven"
            && !faction.defeated && faction.HostileTo(Faction.OfPlayer));
        return home != null && fold != null && coven != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class QuestPart_FoldSeal : QuestPartActivable
{
    public Building_FoldSeal seal;
    public Site site;

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (seal is not { Destroyed: false } || site is not { Destroyed: false } || (site.HasMap && seal.Map != site.Map))
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
        else if (seal.Restored)
            Complete();
    }

    public override void Cleanup()
    {
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref seal, "seal");
        Scribe_References.Look(ref site, "site");
    }
}

public sealed class GenStep_FoldSealRuins : GenStep_Scatterer
{
    public override int SeedPart => 734731559;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && cell.Standable(map) && cell.GetThingList(map).Count == 0;

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Building_FoldSeal seal) return;
        GenSpawn.Spawn(contents.Take(seal), cell, map);
        foreach (var nearby in GenAdj.CellsAdjacent8Way(seal).Where(nearby =>
            nearby.InBounds(map) && nearby.Standable(map) && nearby.GetThingList(map).Count == 0))
            map.terrainGrid.SetTerrain(nearby, TerrainDefOf.FlagstoneSandstone);
    }
}

public sealed class Building_FoldSeal : Building
{
    public const int MagicyteCost = 15;
    private bool restored;
    public bool Restored => restored;
    public override Color DrawColor => restored ? new Color(0.65f, 0.91f, 1f) : base.DrawColor;

    private bool Active => !restored && Find.QuestManager.QuestsListForReading.Where(quest => quest.State == QuestState.Ongoing)
        .Any(quest => quest.PartsListForReading.OfType<QuestPart_FoldSeal>().Any(part => part.seal == this));

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
    {
        foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
        if (!Active) yield break;
        var label = "TM_Royalty_FoldRestoreSeal".Translate();
        var resource = pawn.inventory?.innerContainer.FirstOrDefault(IsOffering)
            ?? Map.listerThings.ThingsOfDef(ThingDef.Named("RawMagicyte")).Where(thing => IsOffering(thing) &&
                !thing.IsForbidden(pawn) && pawn.CanReserveAndReach(thing, PathEndMode.Touch, Danger.Deadly))
                .OrderBy(thing => thing.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
        if (resource == null || !pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly) ||
            !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
        {
            yield return new FloatMenuOption(label + ": " + "TM_Royalty_FoldSealNeedsOffering".Translate(MagicyteCost), null);
            yield break;
        }
        yield return new FloatMenuOption(label, () =>
            pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_Royalty_FoldRestoreSeal"), this, resource), JobTag.Misc));
    }

    internal static bool IsOffering(Thing thing) =>
        thing is { Destroyed: false, stackCount: >= MagicyteCost } && thing.def.defName == "RawMagicyte";

    internal static bool HasOffering(Pawn pawn, Thing resource)
        => resource.holdingOwner != null && (resource.holdingOwner == pawn.inventory?.innerContainer || pawn.carryTracker?.CarriedThing == resource);

    internal bool Restore(Pawn pawn, Thing resource)
    {
        if (!Active || !IsOffering(resource) || !HasOffering(pawn, resource)) return false;
        resource.SplitOff(MagicyteCost).Destroy();
        restored = true;
        Notify_ColorChanged();
        Map.mapDrawer.MapMeshDirty(Position, MapMeshFlagDefOf.Things);
        return true;
    }

    public override string GetInspectString()
    {
        var text = base.GetInspectString();
        var status = (restored ? "TM_Royalty_FoldSealRestored" : "TM_Royalty_FoldSealDamaged").Translate();
        return text.NullOrEmpty() ? status : text + "\n" + status;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref restored, "restored");
    }
}

public sealed class JobDriver_RestoreFoldSeal : JobDriver
{
    private Thing Offering => job.GetTarget(TargetIndex.B).Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        job.count = Building_FoldSeal.MagicyteCost;
        return Building_FoldSeal.IsOffering(Offering) && pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed) &&
            (Building_FoldSeal.HasOffering(pawn, Offering) ||
                pawn.Reserve(job.targetB, job, 1, job.count, errorOnFailed: errorOnFailed));
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOnIncapable(PawnCapacityDefOf.Manipulation);
        this.FailOn(() => !Building_FoldSeal.IsOffering(Offering));
        var reachSeal = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_Jump.JumpIf(reachSeal, () => Building_FoldSeal.HasOffering(pawn, Offering));
        yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.Touch).FailOnDespawnedNullOrForbidden(TargetIndex.B);
        yield return Toils_Haul.StartCarryThing(TargetIndex.B, failIfStackCountLessThanJobCount: true);
        yield return reachSeal;
        yield return Toils_General.WaitWith(TargetIndex.A, 600, useProgressBar: true, face: TargetIndex.A);
        yield return Toils_General.DoAtomic(() =>
        {
            if (!((Building_FoldSeal)job.targetA.Thing).Restore(pawn, Offering)) EndJobWith(JobCondition.Incompletable);
        });
    }
}
