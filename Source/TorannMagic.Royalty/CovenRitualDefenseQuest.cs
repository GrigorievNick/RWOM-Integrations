using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using Verse.Grammar;

namespace TorannMagic.Royalty;

public sealed class CovenRitualDefenseQuest : QuestNode
{
    private const int RequiredSeniority = 3;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var coven, out var guild) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 12)) return;
        slate.Set("map", home);
        var partDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_CovenHiddenCircle");
        var site = SiteMaker.MakeSite(new[] { partDef }, tile, null, ifHostileThenMustRemainHostile: false);
        var part = site.parts.Single();
        part.things = new ThingOwner<Thing>(part, oneStackOnly: false) { dontTickContents = true };
        var circle = (Building_CovenDefenseCircle)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_CovenDefenseCircle"));
        var ritualist = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("TM_CovenInvoker"), coven,
            PawnGenerationContext.NonPlayer, tile, forceGenerateNewPawn: true));
        part.things.TryAdd(circle);
        part.things.TryAdd(ritualist);
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("covenRitualist", ritualist.LabelShort) });

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = coven, minimumTitle = coven.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        quest.AddPart(new QuestPart_ExtraFaction
        {
            affectedPawns = new List<Pawn> { ritualist }, extraFaction = new ExtraFaction(coven, ExtraFactionType.HomeFaction)
        });
        var objective = new QuestPart_CovenRitualDefense
        {
            inSignalEnable = slate.Get<string>("inSignal"), site = site, circle = circle, ritualist = ritualist,
            coven = coven, guild = guild, threatPoints = slate.Get("points", 475f)
        };
        quest.AddPart(objective);
        FactionContractRewards.Add(coven, home, objective.OutSignalCompleted, favor: 10, goodwill: 16,
            new ThingDefCount(ThingDef.Named("TM_CastScroll_Blink"), 2), new ThingDefCount(ThingDef.Named("RawMagicyte"), 55));
        quest.End(QuestEndOutcome.Success, inSignal: objective.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: objective.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(8 * GenDate.TicksPerDay);
    }

    private static bool FindParticipants(Slate slate, out Map home, out Faction coven, out Faction guild)
    {
        static bool Suitable(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Suitable(home)) home = Find.Maps.FirstOrDefault(Suitable);
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_DarkCoven" &&
            !faction.defeated && faction.def.HasRoyalTitles && FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        guild = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_AssassinGuild" &&
            !faction.defeated && faction.HostileTo(Faction.OfPlayer));
        return home != null && coven != null && guild != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class QuestPart_CovenRitualDefense : QuestPartActivable
{
    public Site site;
    public Building_CovenDefenseCircle circle;
    public Pawn ritualist;
    public Faction coven;
    public Faction guild;
    public float threatPoints;
    private List<Pawn> attackers = new();
    private bool attackLaunched;
    public bool ritualFinished;

    internal bool StartAssault()
    {
        if (attackLaunched) return true;
        var map = circle.Map;
        if (map == null || guild is not { defeated: false } || !guild.HostileTo(Faction.OfPlayer) ||
            !CellFinder.TryFindRandomEdgeCellWith(cell => cell.Standable(map) &&
                map.reachability.CanReach(cell, ritualist.Position, PathEndMode.Touch, TraverseParms.For(TraverseMode.NoPassClosedDoors)),
                map, 0f, out var edge))
        {
            Lose();
            return false;
        }
        var parms = new IncidentParms { target = map, faction = guild, points = threatPoints };
        attackers = PawnGroupMakerUtility.GeneratePawns(IncidentParmsUtility.GetDefaultPawnGroupMakerParms(
            PawnGroupKindDefOf.Combat, parms, ensureCanGenerateAtLeastOnePawn: true)).ToList();
        if (attackers.Count == 0) { Lose(); return false; }
        foreach (var raider in attackers)
            GenSpawn.Spawn(raider, CellFinder.RandomClosewalkCellNear(edge, map, 3), map);
        LordMaker.MakeNewLord(guild, new LordJob_EnvoyAmbush(ritualist), map, attackers);
        attackLaunched = true;
        Find.LetterStack.ReceiveLetter("TM_Royalty_CovenCircleAssaultLabel".Translate(),
            "TM_Royalty_CovenCircleAssault".Translate(), LetterDefOf.ThreatBig, ritualist, guild);
        return true;
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (site is not { Destroyed: false } || circle is not { Destroyed: false } ||
            ritualist is not { Dead: false, Destroyed: false } || (site.HasMap &&
                (!circle.Spawned || circle.Map != site.Map || ritualist.MapHeld != site.Map || ritualist.IsPrisoner)))
        {
            Lose();
            return;
        }
        if (ritualFinished && attackLaunched &&
            !attackers.Any(raider => raider is { Spawned: true, Dead: false, Downed: false, IsPrisoner: false }))
            Complete();
    }

    private void Lose() => Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));

    public override void Cleanup()
    {
        foreach (var lord in attackers.Where(pawn => pawn?.Spawned == true).Select(pawn => pawn.GetLord()).Where(lord => lord != null).Distinct())
            lord.ReceiveMemo(LordJob_EnvoyAmbush.EndMemo);
        FactionAidWithdrawal.Schedule(ritualist, coven, quest);
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref circle, "circle");
        Scribe_References.Look(ref ritualist, "ritualist");
        Scribe_References.Look(ref coven, "coven");
        Scribe_References.Look(ref guild, "guild");
        Scribe_Values.Look(ref threatPoints, "threatPoints");
        Scribe_Values.Look(ref ritualFinished, "ritualFinished");
        Scribe_Values.Look(ref attackLaunched, "attackLaunched");
        Scribe_Collections.Look(ref attackers, "attackers", LookMode.Reference);
        attackers ??= new List<Pawn>();
    }
}

public sealed class GenStep_CovenHiddenCircle : GenStep_Scatterer
{
    public override int SeedPart => 528310691;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && CellRect.CenteredOn(cell, 5, 5).Cells.All(test =>
            test.InBounds(map) && test.Standable(map) && !test.Fogged(map) && test.GetThingList(map).Count == 0);

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        var circle = contents?.OfType<Building_CovenDefenseCircle>().FirstOrDefault();
        var ritualist = contents?.OfType<Pawn>().FirstOrDefault();
        if (circle == null || ritualist == null) return;
        foreach (var floor in CellRect.CenteredOn(cell, 5, 5).Cells)
            map.terrainGrid.SetTerrain(floor, TerrainDefOf.FlagstoneSandstone);
        GenSpawn.Spawn(contents.Take(circle), cell, map);
        ritualist.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn((Pawn)contents.Take(ritualist), cell + IntVec3.South, map);
        MapGenerator.SetVar("RectOfInterest", CellRect.CenteredOn(cell, 5, 5));
    }
}

public sealed class Building_CovenDefenseCircle : Building
{
    private QuestPart_CovenRitualDefense Contract => Find.QuestManager.QuestsListForReading.Where(quest => quest.State == QuestState.Ongoing)
        .SelectMany(quest => quest.PartsListForReading.OfType<QuestPart_CovenRitualDefense>())
        .FirstOrDefault(part => part.circle == this && !part.ritualFinished);

    internal bool CanPerform(Pawn pawn) => Contract is { } contract && contract.ritualist == pawn &&
        FactionContractEscort.HasOnMap(pawn) && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Consciousness);

    internal bool BeginRitual(Pawn pawn) => CanPerform(pawn) && Contract.StartAssault();

    internal bool FinishRitual(Pawn pawn)
    {
        if (!CanPerform(pawn)) return false;
        Contract.ritualFinished = true;
        Messages.Message("TM_Royalty_CovenRitualCompleted".Translate(), this, MessageTypeDefOf.PositiveEvent);
        return true;
    }

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
    {
        foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
        if (Contract is not { } contract) yield break;
        var label = "TM_Royalty_CovenPerformRitual".Translate();
        if (contract.ritualist != pawn || !CanPerform(pawn) || !pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly))
            yield return new FloatMenuOption(label + ": " + "TM_Royalty_CovenRitualNeedsGuard".Translate(contract.ritualist.LabelShort), null);
        else
            yield return new FloatMenuOption(label, () => pawn.jobs.TryTakeOrderedJob(
                JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_Royalty_CovenPerformRitual"), this), JobTag.Misc));
    }
}

public sealed class JobDriver_CovenDefenseRitual : JobDriver
{
    private Building_CovenDefenseCircle Circle => job.GetTarget(TargetIndex.A).Thing as Building_CovenDefenseCircle;

    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Circle?.CanPerform(pawn) != true);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_General.DoAtomic(() => { if (Circle?.BeginRitual(pawn) != true) EndJobWith(JobCondition.Incompletable); });
        yield return Toils_General.WaitWith(TargetIndex.A, 1800, useProgressBar: true, face: TargetIndex.A);
        yield return Toils_General.DoAtomic(() => { if (Circle?.FinishRitual(pawn) != true) EndJobWith(JobCondition.Incompletable); });
    }
}
