using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;
using Verse.Grammar;

namespace TorannMagic.Royalty;

public sealed class OrderSmithQuest : QuestNode
{
    private const int RequiredSeniority = 4;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var order) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 4, maxDist: 12)) return;
        slate.Set("map", home);
        var site = SiteMaker.MakeSite(new[] { DefDatabase<SitePartDef>.GetNamed("TM_Royalty_OrderSmithSite") },
            tile, null, ifHostileThenMustRemainHostile: false);
        var part = site.parts.Single();
        part.things = new ThingOwner<Thing>(part, oneStackOnly: true) { dontTickContents = true };
        var forge = (Building_OrderFieldForge)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_OrderFieldForge"));
        var billet = ThingMaker.MakeThing(ThingDefOf.Steel);
        billet.stackCount = Building_OrderFieldForge.BilletCount;
        forge.GetDirectlyHeldThings().TryAdd(billet);
        part.things.TryAdd(forge);

        var smith = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("TM_OrderRecruit"),
            order, PawnGenerationContext.NonPlayer, home.Tile, forceGenerateNewPawn: true));
        QuestGen.AddToGeneratedPawns(smith);
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("orderSmith", smith.LabelShort) });

        var quest = QuestGen.quest;
        quest.ReservePawns(new[] { smith });
        string accepted = slate.Get<string>("inSignal");
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = order, minimumTitle = order.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        quest.AddPart(new QuestPart_PawnsArrive
        {
            inSignal = accepted, mapParent = home.Parent, pawns = new List<Pawn> { smith }, joinPlayer = true,
            arrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn
        });
        var objective = new QuestPart_OrderSmith
        {
            inSignalEnable = accepted, home = home.Parent, sponsor = order, smith = smith, site = site, forge = forge
        };
        quest.AddPart(objective);
        FactionContractRewards.Add(order, home, objective.OutSignalCompleted, favor: 12, goodwill: 18,
            new ThingDefCount(ThingDef.Named("TM_ElephantTusk"), 1), new ThingDefCount(ThingDefOf.Steel, 80));
        quest.End(QuestEndOutcome.Success, inSignal: objective.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: objective.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(8 * GenDate.TicksPerDay);
    }

    private static bool FindParticipants(Slate slate, out Map home, out Faction order)
    {
        static bool Suitable(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Suitable(home)) home = Find.Maps.FirstOrDefault(Suitable);
        order = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_WarriorOrder" &&
            !faction.defeated && faction.def.HasRoyalTitles && !faction.HostileTo(Faction.OfPlayer) &&
            FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        return home != null && order != null;
    }
}

public sealed class QuestPart_OrderSmith : QuestPartActivable
{
    public MapParent home;
    public Faction sponsor;
    public Pawn smith;
    public Site site;
    public Building_OrderFieldForge forge;
    public Thing blade;
    private bool forged;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (smith is { Dead: false, Destroyed: false } && smith.MapHeld != null)
                yield return new GlobalTargetInfo(smith);
            if (!forged && forge is { Spawned: true }) yield return new GlobalTargetInfo(forge);
        }
    }

    internal bool NeedsBlade => !forged;

    internal void RegisterBlade(Thing product)
    {
        blade = product;
        forged = true;
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (smith is not { Dead: false, Destroyed: false } || home is not { Destroyed: false } ||
            (!forged && (site is not { Destroyed: false } || forge is not { Destroyed: false } ||
                (site.HasMap && forge.Map != site.Map))) ||
            (forged && blade is not { Destroyed: false }) || FactionContractEscort.TravellingAlone(smith))
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (!forged || home.Map is not Map colony || smith.Faction != Faction.OfPlayer ||
            smith.MapHeld != colony || blade.MapHeld != colony) return;
        blade.Destroy();
        Complete();
    }

    public override void Cleanup()
    {
        if (blade is { Destroyed: false }) blade.Destroy();
        FactionAidWithdrawal.Schedule(smith, sponsor, quest);
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref home, "home");
        Scribe_References.Look(ref sponsor, "sponsor");
        Scribe_References.Look(ref smith, "smith");
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref forge, "forge");
        Scribe_References.Look(ref blade, "blade");
        Scribe_Values.Look(ref forged, "forged");
    }
}

public sealed class GenStep_OrderSmithSite : GenStep_Scatterer
{
    public override int SeedPart => 307767413;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && CellRect.CenteredOn(cell, 3, 3).Cells.All(test =>
            test.InBounds(map) && test.Standable(map) && !test.Fogged(map) && test.GetThingList(map).Count == 0);

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Building_OrderFieldForge forge) return;
        foreach (var floor in CellRect.CenteredOn(cell, 3, 3).Cells)
            map.terrainGrid.SetTerrain(floor, TerrainDefOf.FlagstoneSandstone);
        GenSpawn.Spawn(contents.Take(forge), cell, map);
        MapGenerator.SetVar("RectOfInterest", CellRect.CenteredOn(cell, 5, 5));
    }
}

public sealed class Building_OrderFieldForge : Building_Casket
{
    public const int BilletCount = 25;
    public override bool CanOpen => false;

    private QuestPart_OrderSmith Contract => Find.QuestManager.QuestsListForReading
        .Where(quest => quest.State == QuestState.Ongoing).SelectMany(quest => quest.PartsListForReading.OfType<QuestPart_OrderSmith>())
        .FirstOrDefault(part => part.forge == this && part.NeedsBlade);

    private Thing Billet => innerContainer.FirstOrDefault(thing => thing.def == ThingDefOf.Steel && thing.stackCount >= BilletCount);

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
    {
        foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
        if (Contract is not { } contract) yield break;
        var label = "TM_Royalty_OrderForgeBlade".Translate();
        if (contract.smith != pawn)
            yield return new FloatMenuOption(label + ": " + "TM_Royalty_OrderSmithOnly".Translate(contract.smith.LabelShort), null);
        else if (!CanWork(pawn) || !pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly))
            yield return new FloatMenuOption(label + ": " + "TM_Royalty_OrderForgeRequirements".Translate(), null);
        else
            yield return new FloatMenuOption(label, () => pawn.jobs.TryTakeOrderedJob(
                JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_Royalty_OrderForgeBlade"), this), JobTag.Misc));
    }

    internal bool CanWork(Pawn pawn) => Contract is { } contract && contract.smith == pawn && Billet != null &&
        FactionContractEscort.HasOnMap(pawn) && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);

    internal bool ForgeBlade(Pawn pawn)
    {
        if (!CanWork(pawn) || pawn.inventory == null) return false;
        var contract = Contract;
        var blade = ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_OrderForgedBlade"));
        if (!pawn.inventory.innerContainer.TryAdd(blade)) { blade.Destroy(); return false; }
        Billet.SplitOff(BilletCount).Destroy();
        contract.RegisterBlade(blade);
        Messages.Message("TM_Royalty_OrderBladeForged".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent);
        return true;
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        innerContainer.ClearAndDestroyContents();
        base.Destroy(mode);
    }
}

public sealed class JobDriver_OrderForgeBlade : JobDriver
{
    private Building_OrderFieldForge Forge => job.GetTarget(TargetIndex.A).Thing as Building_OrderFieldForge;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
        => pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Forge?.CanWork(pawn) != true);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_General.WaitWith(TargetIndex.A, 1500, useProgressBar: true, face: TargetIndex.A);
        yield return Toils_General.DoAtomic(() =>
        {
            if (Forge?.ForgeBlade(pawn) != true) EndJobWith(JobCondition.Incompletable);
        });
    }
}
