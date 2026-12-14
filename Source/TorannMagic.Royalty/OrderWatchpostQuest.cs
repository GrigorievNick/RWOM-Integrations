using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TorannMagic.Royalty;

public sealed class OrderWatchpostQuest : QuestNode
{
    private const int RequiredSeniority = 3;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var order, out var guild) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 14)) return;
        slate.Set("map", home);
        var watchpost = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_OrderWatchpostSite");
        var site = SiteMaker.MakeSite(new[] { watchpost, DefDatabase<SitePartDef>.GetNamed("BanditCamp") }, tile, guild,
            ifHostileThenMustRemainHostile: false, threatPoints: slate.Get("points", 475f));
        var part = site.parts.Single(candidate => candidate.def == watchpost);
        part.things = new ThingOwner<Thing>(part, oneStackOnly: true) { dontTickContents = true };
        var beacon = (Building_OrderWatchpostBeacon)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_OrderWatchpostBeacon"));
        part.things.TryAdd(beacon);
        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = order, minimumTitle = order.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        var objective = new QuestPart_OrderWatchpost
        {
            inSignalEnable = slate.Get<string>("inSignal"), site = site, beacon = beacon, defenders = guild, sponsor = order
        };
        quest.AddPart(objective);
        string cleared = objective.OutSignalCompleted;
        FactionContractRewards.Add(order, home, cleared, favor: 10, goodwill: 18,
            new ThingDefCount(ThingDef.Named("TM_ElephantTusk"), 1), new ThingDefCount(ThingDefOf.MedicineIndustrial, 10));
        quest.End(QuestEndOutcome.Success, inSignal: cleared, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: cleared + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(8 * GenDate.TicksPerDay);
    }

    private static bool FindParticipants(Slate slate, out Map home, out Faction order, out Faction guild)
    {
        static bool Suitable(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Suitable(home)) home = Find.Maps.FirstOrDefault(Suitable);
        order = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_WarriorOrder" &&
            !faction.defeated && faction.def.HasRoyalTitles && !faction.HostileTo(Faction.OfPlayer) &&
            FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        guild = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_AssassinGuild" &&
            !faction.defeated && faction.HostileTo(Faction.OfPlayer));
        return home != null && order != null && guild != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class QuestPart_OrderWatchpost : QuestPartActivable
{
    public Site site;
    public Building_OrderWatchpostBeacon beacon;
    public Faction defenders;
    public Faction sponsor;

    internal bool HasGuards(Map map)
        => map.mapPawns.SpawnedPawnsInFaction(defenders).Any(guard => !guard.Dead && !guard.Downed && !guard.IsPrisoner);

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (site is not { Destroyed: false } || beacon is not { Destroyed: false } || (site.HasMap && beacon.Map != site.Map))
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (!beacon.Lit || !beacon.Spawned || HasGuards(beacon.Map)) return;
        site.SetFaction(sponsor);
        site.customLabel = "TM_Royalty_WatchpostReclaimed".Translate();
        beacon.SetFaction(sponsor);
        OrderGarrison.Arrive(beacon.Map, sponsor, beacon.Position, "TM_OrderKnight", "TM_OrderRecruit");
        Find.LetterStack.ReceiveLetter("TM_Royalty_WatchpostGarrisonLabel".Translate(),
            "TM_Royalty_WatchpostGarrison".Translate(), LetterDefOf.PositiveEvent, beacon, sponsor);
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
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref beacon, "beacon");
        Scribe_References.Look(ref defenders, "defenders");
        Scribe_References.Look(ref sponsor, "sponsor");
    }
}

internal static class OrderGarrison
{
    internal static void Arrive(Map map, Faction order, IntVec3 position, params string[] kinds)
    {
        var guards = kinds.Select(kind => PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named(kind),
            order, PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true))).ToList();
        var arrival = PawnsArrivalModeDefOf.EdgeWalkIn.Worker;
        var parms = new IncidentParms { target = map, faction = order };
        if (arrival.TryResolveRaidSpawnCenter(parms))
            arrival.Arrive(guards, parms);
        else
            foreach (var guard in guards)
                GenSpawn.Spawn(guard, CellFinder.RandomClosewalkCellNear(position, map, 5), map);
        LordMaker.MakeNewLord(order, new LordJob_DefendPoint(position, wanderRadius: 12f, defendRadius: 18f), map, guards);
    }
}

public sealed class GenStep_OrderWatchpost : GenStep_Scatterer
{
    public override int SeedPart => 773351319;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && cell.Standable(map) && !cell.Roofed(map) && !cell.Fogged(map) &&
            cell.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy) && cell.GetThingList(map).Count == 0;

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Building_OrderWatchpostBeacon beacon) return;
        map.terrainGrid.SetTerrain(cell, TerrainDefOf.FlagstoneSandstone);
        GenSpawn.Spawn(contents.Take(beacon), cell, map);
    }
}

public sealed class Building_OrderWatchpostBeacon : Building, IThingGlower
{
    private bool lit;
    public bool Lit => lit;
    public bool ShouldBeLitNow() => lit;

    private QuestPart_OrderWatchpost Contract => Find.QuestManager.QuestsListForReading.Where(quest => quest.State == QuestState.Ongoing)
        .SelectMany(quest => quest.PartsListForReading.OfType<QuestPart_OrderWatchpost>())
        .FirstOrDefault(part => part.beacon == this);

    internal bool CanLight() => !lit && Map is Map map && Contract is { } contract && !contract.HasGuards(map);

    internal bool TryLight()
    {
        if (!CanLight()) return false;
        lit = true;
        GetComp<CompGlower>()?.UpdateLit(Map);
        return true;
    }

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
    {
        foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
        if (lit || Contract == null) yield break;
        var label = "TM_Royalty_LightWatchpost".Translate();
        if (!CanLight())
            yield return new FloatMenuOption(label + ": " + "TM_Royalty_LightWatchpostGuards".Translate(), null);
        else if (!pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly))
            yield return new FloatMenuOption(label + ": " + "NoPath".Translate(), null);
        else
            yield return new FloatMenuOption(label, () =>
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_Royalty_LightWatchpost"), this), JobTag.Misc));
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        base.DrawAt(drawLoc, flip);
        if (lit) CompFireOverlay.FireGraphic.Draw(drawLoc + new Vector3(0, 0.0366f, 0.16f), Rotation, this);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref lit, "lit");
    }
}

public sealed class JobDriver_LightOrderWatchpost : JobDriver
{
    private Building_OrderWatchpostBeacon Beacon => job.GetTarget(TargetIndex.A).Thing as Building_OrderWatchpostBeacon;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
        => pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOnIncapable(PawnCapacityDefOf.Manipulation);
        this.FailOn(() => Beacon?.CanLight() != true);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_General.WaitWith(TargetIndex.A, 360, useProgressBar: true, face: TargetIndex.A);
        yield return Toils_General.DoAtomic(() =>
        {
            if (Beacon?.TryLight() != true) EndJobWith(JobCondition.Incompletable);
        });
    }
}
