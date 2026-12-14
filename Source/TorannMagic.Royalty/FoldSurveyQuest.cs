using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;
using Verse.Grammar;

namespace TorannMagic.Royalty;

public sealed class FoldSurveyQuest : QuestNode
{
    private const int RequiredSeniority = 4;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var fold) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 4, maxDist: 11)) return;
        slate.Set("map", home);
        var surveySite = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_FoldSurveySite");
        var site = SiteMaker.MakeSite(new[] { surveySite }, tile, null, ifHostileThenMustRemainHostile: false);
        var marker = (Building_FoldSurveyMarker)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_FoldSurveyMarker"));
        var part = site.parts.Single();
        part.things = new ThingOwner<Thing>(part, oneStackOnly: true) { dontTickContents = true };
        part.things.TryAdd(marker);
        var researcher = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("SeerDefender"), fold,
            PawnGenerationContext.NonPlayer, home.Tile, forceGenerateNewPawn: true));
        QuestGen.AddToGeneratedPawns(researcher);
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("foldResearcher", researcher.LabelShort) });

        var quest = QuestGen.quest;
        quest.ReservePawns(new[] { researcher });
        string accepted = slate.Get<string>("inSignal");
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = fold, minimumTitle = fold.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        quest.AddPart(new QuestPart_PawnsArrive
        {
            inSignal = accepted, mapParent = home.Parent, pawns = new List<Pawn> { researcher },
            joinPlayer = true, arrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn
        });
        var survey = new QuestPart_FoldSurvey
        {
            inSignalEnable = accepted, home = home.Parent, sponsor = fold, researcher = researcher,
            site = site, marker = marker
        };
        quest.AddPart(survey);
        FactionContractRewards.Add(fold, home, survey.OutSignalCompleted, favor: 12, goodwill: 18,
            new ThingDefCount(ThingDef.Named("BookOfArcanist"), 1), new ThingDefCount(ThingDef.Named("RawMagicyte"), 55));
        quest.End(QuestEndOutcome.Success, inSignal: survey.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: survey.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(8 * GenDate.TicksPerDay);
    }

    private static bool FindParticipants(Slate slate, out Map home, out Faction fold)
    {
        static bool Suitable(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Suitable(home)) home = Find.Maps.FirstOrDefault(Suitable);
        fold = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "Seers" &&
            !faction.defeated && faction.def.HasRoyalTitles && !faction.HostileTo(Faction.OfPlayer) &&
            FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        return home != null && fold != null;
    }
}

public sealed class QuestPart_FoldSurvey : QuestPartActivable
{
    public MapParent home;
    public Faction sponsor;
    public Pawn researcher;
    public Site site;
    public Building_FoldSurveyMarker marker;
    public bool surveyed;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (researcher is { Dead: false, Destroyed: false } && researcher.MapHeld != null)
                yield return new GlobalTargetInfo(researcher);
            if (!surveyed && marker is { Spawned: true }) yield return new GlobalTargetInfo(marker);
        }
    }

    internal bool HasEscort(Pawn accompanying)
        => FactionContractEscort.HasOnMap(accompanying);

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (researcher is not { Dead: false, Destroyed: false } || home is not { Destroyed: false } ||
            (!surveyed && (site is not { Destroyed: false } || marker is not { Destroyed: false } ||
                (site.HasMap && marker.Map != site.Map))) ||
            FactionContractEscort.TravellingAlone(researcher))
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (surveyed && home.Map is Map colony && researcher.Faction == Faction.OfPlayer && researcher.MapHeld == colony)
            Complete();
    }

    public override void Cleanup()
    {
        FactionAidWithdrawal.Schedule(researcher, sponsor, quest);
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref home, "home");
        Scribe_References.Look(ref sponsor, "sponsor");
        Scribe_References.Look(ref researcher, "researcher");
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref marker, "marker");
        Scribe_Values.Look(ref surveyed, "surveyed");
    }
}

internal static class FactionContractEscort
{
    private static bool CanEscort(Pawn candidate, Pawn guest)
        => candidate != guest && candidate.IsFreeColonist && !candidate.Downed && !candidate.IsQuestLodger();

    internal static bool HasOnMap(Pawn guest)
        => guest.Map?.mapPawns.FreeColonistsSpawned.Any(candidate => CanEscort(candidate, guest)) == true;

    internal static bool TravellingAlone(Pawn guest)
        => guest.GetCaravan() is Caravan caravan && !caravan.PawnsListForReading.Any(candidate => CanEscort(candidate, guest));
}

public sealed class GenStep_FoldSurveySite : GenStep_Scatterer
{
    public override int SeedPart => 493923763;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && cell.Standable(map) && !cell.Fogged(map) && cell.GetThingList(map).Count == 0;

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Building_FoldSurveyMarker marker) return;
        GenSpawn.Spawn(contents.Take(marker), cell, map);
        foreach (var floor in GenRadial.RadialCellsAround(cell, 2.2f, true).Where(floor =>
            floor.InBounds(map) && floor.Standable(map) && (floor == cell || floor.GetThingList(map).Count == 0)))
            map.terrainGrid.SetTerrain(floor, TerrainDefOf.FlagstoneSandstone);
        MapGenerator.SetVar("RectOfInterest", CellRect.CenteredOn(cell, 5, 5));
    }
}

public sealed class Building_FoldSurveyMarker : Building
{
    private QuestPart_FoldSurvey Survey => Find.QuestManager.QuestsListForReading.Where(quest => quest.State == QuestState.Ongoing)
        .SelectMany(quest => quest.PartsListForReading.OfType<QuestPart_FoldSurvey>())
        .FirstOrDefault(part => part.marker == this && !part.surveyed);

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
    {
        foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
        if (Survey is not { } survey) yield break;
        var label = "TM_Royalty_FoldSurveyStudy".Translate();
        if (survey.researcher != pawn)
        {
            yield return new FloatMenuOption(label + ": " + "TM_Royalty_FoldSurveyResearcherOnly".Translate(survey.researcher.LabelShort), null);
            yield break;
        }
        if (!survey.HasEscort(pawn) || !pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly))
        {
            yield return new FloatMenuOption(label + ": " + "TM_Royalty_FoldSurveyNeedsEscort".Translate(), null);
            yield break;
        }
        yield return new FloatMenuOption(label, () =>
            pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_Royalty_FoldSurveyStudy"), this), JobTag.Misc));
    }

    internal bool CanStudy(Pawn pawn) => Survey is { } survey && survey.researcher == pawn && survey.HasEscort(pawn);

    internal bool RecordObservations(Pawn pawn)
    {
        if (Survey is not { } survey || survey.researcher != pawn || !survey.HasEscort(pawn)) return false;
        survey.surveyed = true;
        Messages.Message("TM_Royalty_FoldSurveyRecorded".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent);
        return true;
    }
}

public sealed class JobDriver_FoldSurvey : JobDriver
{
    private Building_FoldSurveyMarker Marker => job.GetTarget(TargetIndex.A).Thing as Building_FoldSurveyMarker;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
        => pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Marker?.CanStudy(pawn) != true);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_General.WaitWith(TargetIndex.A, 1200, useProgressBar: true, face: TargetIndex.A);
        yield return Toils_General.DoAtomic(() =>
        {
            if (Marker?.RecordObservations(pawn) != true) EndJobWith(JobCondition.Incompletable);
        });
    }
}
