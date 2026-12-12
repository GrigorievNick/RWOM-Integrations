using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;

namespace TorannMagic.Royalty;

public sealed class CovenElementalQuest : QuestNode
{
    private const int RequiredSeniority = 7;

    protected override bool TestRunInt(Slate slate) => TryFindParticipants(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TryFindParticipants(slate, out var home, out var coven, out var guild) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 14)) return;
        slate.Set("map", home);
        var prisonDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_GuildElementalPrison");
        var site = SiteMaker.MakeSite(new[] { DefDatabase<SitePartDef>.GetNamed("BanditCamp"), prisonDef }, tile, guild,
            ifHostileThenMustRemainHostile: true, threatPoints: slate.Get("points", 625f));
        var part = site.parts.Single(part => part.def == prisonDef);
        var altar = (Building_ElementalBinding)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_ElementalBinding"));
        var elemental = (TMPawnSummoned)PawnGenerator.GeneratePawn(new PawnGenerationRequest(
            PawnKindDef.Named("TM_LesserEarth_Elemental"), coven, PawnGenerationContext.NonPlayer, tile, forceGenerateNewPawn: true));
        elemental.validSummoning = true;
        altar.GetDirectlyHeldThings().TryAdd(elemental);
        part.things = new ThingOwner<Thing>(part, oneStackOnly: true) { dontTickContents = true };
        part.things.TryAdd(altar);

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = coven, minimumTitle = coven.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        var objective = new QuestPart_CovenElementalReturn
        {
            inSignalEnable = slate.Get<string>("inSignal"), elemental = elemental,
            binding = altar, site = site, home = home.Parent, sponsor = coven
        };
        quest.AddPart(objective);
        FactionContractRewards.Add(coven, home, objective.OutSignalCompleted, favor: 14, goodwill: 18,
            new ThingDefCount(ThingDef.Named("TM_CastScroll_Blink"), 2), new ThingDefCount(ThingDef.Named("RawMagicyte"), 80));
        quest.End(QuestEndOutcome.Success, inSignal: objective.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: objective.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(10 * GenDate.TicksPerDay);
    }

    private static bool TryFindParticipants(Slate slate, out Map home, out Faction coven, out Faction guild)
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

public sealed class QuestPart_CovenElementalReturn : QuestPartActivable
{
    public Pawn elemental;
    public Building_ElementalBinding binding;
    public Site site;
    public MapParent home;
    public Faction sponsor;
    public bool released;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (released && elemental is { Dead: false, Spawned: true }) yield return new GlobalTargetInfo(elemental);
            else if (binding is { Spawned: true }) yield return new GlobalTargetInfo(binding);
        }
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (elemental is not { Dead: false, Destroyed: false } || home is not { Destroyed: false } ||
            (!released && (binding is not { Destroyed: false } || binding.ContainedThing != elemental || site is not { Destroyed: false })) ||
            (released && elemental.Faction != Faction.OfPlayer))
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (released && elemental.Spawned && elemental.Map == home.Map) Complete();
    }

    public override void Cleanup()
    {
        if (released) FactionAidWithdrawal.Schedule(elemental, sponsor, quest);
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref elemental, "elemental");
        Scribe_References.Look(ref binding, "binding");
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref home, "home");
        Scribe_References.Look(ref sponsor, "sponsor");
        Scribe_Values.Look(ref released, "released");
    }
}

public sealed class GenStep_GuildElementalPrison : GenStep_Scatterer
{
    public override int SeedPart => 743205016;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && GenAdj.AdjacentCellsAndInside
            .Select(offset => cell + offset).All(spot => spot.InBounds(map) && spot.Standable(map) &&
                spot.GetThingList(map).Count == 0 && map.reachability.CanReachMapEdge(spot, TraverseParms.For(TraverseMode.PassDoors)));

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Building_ElementalBinding binding) return;
        foreach (var spot in GenAdj.AdjacentCellsAndInside.Select(offset => cell + offset))
            map.terrainGrid.SetTerrain(spot, TerrainDefOf.FlagstoneSandstone);
        GenSpawn.Spawn(contents.Take(binding), cell, map);
    }
}

public sealed class Building_ElementalBinding : Building_Casket
{
    public Building_ElementalBinding() => GetDirectlyHeldThings().dontTickContents = true;

    public override bool CanOpen => false;

    private QuestPart_CovenElementalReturn Contract => Find.QuestManager.QuestsListForReading
        .Where(quest => quest.State == QuestState.Ongoing)
        .SelectMany(quest => quest.PartsListForReading.OfType<QuestPart_CovenElementalReturn>())
        .FirstOrDefault(part => part.binding == this && !part.released && part.elemental == ContainedThing);

    internal bool CanRelease(Pawn pawn) => Contract != null && pawn.Faction == Faction.OfPlayer &&
        pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);

    internal bool Release(Pawn pawn)
    {
        var contract = Contract;
        if (contract == null || ContainedThing is not Pawn elemental || elemental.Dead) return false;
        elemental.SetFaction(pawn.Faction);
        if (!GetDirectlyHeldThings().TryDrop(elemental, Position, Map, ThingPlaceMode.Near, out _))
        {
            elemental.SetFaction(contract.sponsor);
            return false;
        }
        contract.released = true;
        if (elemental.playerSettings != null)
            elemental.playerSettings.hostilityResponse = HostilityResponseMode.Flee;
        Messages.Message("TM_Royalty_ElementalFreed".Translate(), elemental, MessageTypeDefOf.PositiveEvent);
        return true;
    }

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
    {
        foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
        if (CanRelease(pawn) && pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly))
            yield return new FloatMenuOption("TM_Royalty_UnbindElemental".Translate(), () =>
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_Royalty_UnbindElemental"), this), JobTag.Misc));
    }

    public override void ExposeData()
    {
        base.ExposeData();
        if (Scribe.mode == LoadSaveMode.PostLoadInit) GetDirectlyHeldThings().dontTickContents = true;
    }
}

public sealed class JobDriver_UnbindCovenElemental : JobDriver
{
    private Building_ElementalBinding Binding => job.targetA.Thing as Building_ElementalBinding;
    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Binding?.CanRelease(pawn) != true);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_General.WaitWith(TargetIndex.A, 900, useProgressBar: true, face: TargetIndex.A);
        yield return Toils_General.DoAtomic(() => { if (Binding?.Release(pawn) != true) EndJobWith(JobCondition.Incompletable); });
    }
}
