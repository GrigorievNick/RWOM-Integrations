using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI.Group;
using Verse.Grammar;

namespace TorannMagic.Royalty;

public sealed class OrderCaravanDefenseQuest : QuestNode
{
    private const int RequiredSeniority = 6;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var order, out var guild) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 6, maxDist: 13)) return;
        slate.Set("map", home);
        var depot = SiteMaker.MakeSite(new[] { DefDatabase<SitePartDef>.GetNamed("TM_Royalty_OrderSupplyDepot") },
            tile, null, ifHostileThenMustRemainHostile: false);
        var quartermaster = GenerateGuest("TM_OrderRecruit", order, home.Tile);
        var packAnimal = GenerateGuest("Muffalo", order, home.Tile);
        var supplies = ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_OrderCaravanSupplies"));
        quartermaster.inventory.innerContainer.TryAdd(supplies);
        var guests = new List<Pawn> { quartermaster, packAnimal };
        QuestGen.AddQuestDescriptionRules(new List<Rule>
        {
            new Rule_String("orderQuartermaster", quartermaster.LabelShort),
            new Rule_String("orderPackAnimal", packAnimal.LabelShort)
        });

        var quest = QuestGen.quest;
        quest.ReservePawns(guests);
        string accepted = slate.Get<string>("inSignal");
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = order, minimumTitle = order.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(depot);
        quest.AddPart(new QuestPart_PawnsArrive
        {
            inSignal = accepted, mapParent = home.Parent, pawns = guests, joinPlayer = true, arrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn
        });
        var defense = new QuestPart_OrderCaravanDefense
        {
            inSignalEnable = accepted, home = home.Parent, depot = depot, order = order, guild = guild,
            quartermaster = quartermaster, packAnimal = packAnimal, supplies = supplies, threatPoints = slate.Get("points", 525f)
        };
        quest.AddPart(defense);
        FactionContractRewards.Add(order, home, defense.OutSignalCompleted, favor: 16, goodwill: 22,
            new ThingDefCount(ThingDef.Named("TM_ElephantTusk"), 1), new ThingDefCount(ThingDefOf.MedicineIndustrial, 18));
        quest.End(QuestEndOutcome.Success, inSignal: defense.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: defense.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(8 * GenDate.TicksPerDay);
    }

    private static Pawn GenerateGuest(string kind, Faction order, PlanetTile tile)
    {
        var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named(kind), order,
            PawnGenerationContext.NonPlayer, tile, forceGenerateNewPawn: true));
        QuestGen.AddToGeneratedPawns(pawn);
        return pawn;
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

public sealed class QuestPart_OrderCaravanDefense : QuestPartActivable
{
    public MapParent home;
    public Site depot;
    public Faction order;
    public Faction guild;
    public Pawn quartermaster;
    public Pawn packAnimal;
    public Thing supplies;
    public float threatPoints;
    private MapParent encounter;
    private List<Pawn> attackers = new();
    private bool ambushPending;
    private bool repelled;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (quartermaster?.GetCaravan() is Caravan caravan) yield return new GlobalTargetInfo(caravan);
            else if (quartermaster is { Spawned: true, Dead: false }) yield return new GlobalTargetInfo(quartermaster);
        }
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (quartermaster is not { Dead: false, Destroyed: false } || packAnimal is not { Dead: false, Destroyed: false } ||
            supplies is not { Destroyed: false } || depot is not { Destroyed: false } || home is not { Destroyed: false })
        {
            Lose();
            return;
        }
        if (!repelled && encounter != null)
        {
            if (!encounter.HasMap || quartermaster.MapHeld != encounter.Map || packAnimal.MapHeld != encounter.Map)
                Lose();
            else if (!attackers.Any(ActiveAttacker))
            {
                repelled = true;
                Messages.Message("TM_Royalty_OrderCaravanRepelled".Translate(), depot, MessageTypeDefOf.PositiveEvent);
            }
            return;
        }
        bool convoyReady = HasConvoy(out var convoy);
        bool unloadedAtDepot = depot.Map is Map destination && quartermaster.MapHeld == destination &&
            packAnimal.MapHeld == destination && supplies.MapHeld == destination && FactionContractEscort.HasOnMap(quartermaster);
        if (repelled && unloadedAtDepot)
        {
            supplies.Destroy();
            Complete();
            return;
        }
        if (!convoyReady) return;
        if (encounter == null && !ambushPending && convoy.Tile != home.Tile &&
            convoy.Tile != depot.Tile && convoy.pather.Moving && convoy.pather.Destination == depot.Tile)
        {
            ambushPending = true;
            LongEventHandler.QueueLongEvent(() => OpenAmbush(convoy), "GeneratingMapForNewEncounter", false, null);
        }
    }

    private static bool ActiveAttacker(Pawn pawn) => pawn is { Spawned: true, Dead: false, Downed: false, IsPrisoner: false };

    private bool HasConvoy(out Caravan convoy)
    {
        convoy = quartermaster?.GetCaravan();
        return convoy is { Spawned: true, IsPlayerControlled: true } &&
            convoy.PawnsListForReading.Contains(packAnimal) &&
            convoy.PawnsListForReading.Any(pawn => pawn != quartermaster && pawn.IsFreeColonist && !pawn.Downed) &&
            convoy.PawnsListForReading.Any(pawn => pawn.inventory?.innerContainer.Contains(supplies) == true);
    }

    private void OpenAmbush(Caravan convoy)
    {
        ambushPending = false;
        if (quest.State != QuestState.Ongoing || !HasConvoy(out var current) || current != convoy) return;
        if (guild is not { defeated: false } || !guild.HostileTo(Faction.OfPlayer)) { Lose(); return; }
        var parms = new IncidentParms { target = convoy, faction = guild, points = threatPoints };
        attackers = PawnGroupMakerUtility.GeneratePawns(IncidentParmsUtility.GetDefaultPawnGroupMakerParms(
            PawnGroupKindDefOf.Combat, parms, ensureCanGenerateAtLeastOnePawn: true)).ToList();
        if (attackers.Count == 0) { Lose(); return; }
        var map = CaravanIncidentUtility.SetupCaravanAttackMap(convoy, attackers, sendLetterIfRelatedPawns: false);
        encounter = map.Parent;
        LordMaker.MakeNewLord(guild, new LordJob_EnvoyAmbush(quartermaster), map, attackers);
        Find.TickManager.Notify_GeneratedPotentiallyHostileMap();
        Find.LetterStack.ReceiveLetter("TM_Royalty_OrderCaravanAmbushLabel".Translate(),
            "TM_Royalty_OrderCaravanAmbush".Translate(), LetterDefOf.ThreatBig, quartermaster, guild);
    }

    private void Lose() => Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));

    public override void Cleanup()
    {
        foreach (var lord in attackers.Where(pawn => pawn?.Spawned == true).Select(pawn => pawn.GetLord()).Where(lord => lord != null).Distinct())
            lord.ReceiveMemo(LordJob_EnvoyAmbush.EndMemo);
        if (supplies is { Destroyed: false }) supplies.Destroy();
        FactionAidWithdrawal.Schedule(quartermaster, order, quest);
        FactionAidWithdrawal.Schedule(packAnimal, order, quest);
        QuestPart_DestroyWorldObject.TryRemove(encounter);
        QuestPart_DestroyWorldObject.TryRemove(depot);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref home, "home");
        Scribe_References.Look(ref depot, "depot");
        Scribe_References.Look(ref order, "order");
        Scribe_References.Look(ref guild, "guild");
        Scribe_References.Look(ref quartermaster, "quartermaster");
        Scribe_References.Look(ref packAnimal, "packAnimal");
        Scribe_References.Look(ref supplies, "supplies");
        Scribe_References.Look(ref encounter, "encounter");
        Scribe_Values.Look(ref threatPoints, "threatPoints");
        Scribe_Values.Look(ref repelled, "repelled");
        Scribe_Collections.Look(ref attackers, "attackers", LookMode.Reference);
        attackers ??= new List<Pawn>();
    }
}

public sealed class GenStep_OrderSupplyDepot : GenStep_Scatterer
{
    public override int SeedPart => 818635449;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && CellRect.CenteredOn(cell, 5, 5).Cells.All(candidate =>
            candidate.InBounds(map) && candidate.Standable(map) && !candidate.Fogged(map) &&
            candidate.GetThingList(map).Count == 0);

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var yard = CellRect.CenteredOn(cell, 5, 5);
        foreach (var floor in yard.Cells)
            map.terrainGrid.SetTerrain(floor, TerrainDefOf.FlagstoneSandstone);
        var crate = ThingDef.Named("AncientSmallCrate");
        GenSpawn.Spawn(ThingMaker.MakeThing(crate), cell, map);
        GenSpawn.Spawn(ThingMaker.MakeThing(crate), cell + IntVec3.East, map);
        MapGenerator.SetVar("RectOfInterest", yard);
    }
}
