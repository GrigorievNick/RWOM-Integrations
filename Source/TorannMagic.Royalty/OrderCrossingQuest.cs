using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TorannMagic.Royalty;

public sealed class OrderCrossingQuest : QuestNode
{
    private const int RequiredSeniority = 5;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var order, out var guild) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 13)) return;
        slate.Set("map", home);
        var partDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_OrderCrossingSite");
        var site = SiteMaker.MakeSite(new[] { partDef }, tile, null, ifHostileThenMustRemainHostile: false);
        var part = site.parts.Single();
        part.things = new ThingOwner<Thing>(part, oneStackOnly: true) { dontTickContents = true };
        var standard = (Building_OrderCrossingStandard)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_OrderCrossingStandard"));
        part.things.TryAdd(standard);

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = order, minimumTitle = order.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        var objective = new QuestPart_OrderCrossing
        {
            inSignalEnable = slate.Get<string>("inSignal"), site = site, standard = standard, sponsor = order,
            attackersFaction = guild, threatPoints = slate.Get("points", 520f)
        };
        quest.AddPart(objective);
        string secured = objective.OutSignalCompleted;
        FactionContractRewards.Add(order, home, secured, favor: 14, goodwill: 20,
            new ThingDefCount(ThingDef.Named("TM_ElephantTusk"), 1), new ThingDefCount(ThingDefOf.MedicineIndustrial, 16));
        quest.End(QuestEndOutcome.Success, inSignal: secured, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: secured + ".Lost", sendStandardLetter: true);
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

public sealed class QuestPart_OrderCrossing : QuestPartActivable
{
    private const int AssaultAt = GenDate.TicksPerHour;
    private const int HoldDuration = 4 * GenDate.TicksPerHour;
    private const int SampleInterval = 60;
    public Site site;
    public Building_OrderCrossingStandard standard;
    public Faction sponsor;
    public Faction attackersFaction;
    public float threatPoints;
    private int heldTicks;
    private bool visited;
    private bool launchedAssault;
    private List<Pawn> attackers = new();

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (standard is { Spawned: true }) yield return new GlobalTargetInfo(standard);
        }
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % SampleInterval != 0) return;
        if (site is not { Destroyed: false } || standard is not { Destroyed: false } ||
            (visited && !site.HasMap))
        {
            Lose();
            return;
        }
        if (site.Map is not Map map) return;
        if (!standard.Spawned || standard.Map != map || !standard.UsableBridge ||
            (visited && !map.mapPawns.FreeColonistsSpawned.Any(pawn => !pawn.Downed)))
        {
            Lose();
            return;
        }
        if (!visited)
        {
            visited = true;
            Find.LetterStack.ReceiveLetter("TM_Royalty_CrossingReachedLabel".Translate(),
                "TM_Royalty_CrossingReached".Translate(), LetterDefOf.NeutralEvent, standard);
        }
        if (!map.mapPawns.FreeColonistsSpawned.Any(pawn => !pawn.Downed &&
            pawn.Position.InHorDistOf(standard.Position, Building_OrderCrossingStandard.DefenseRadius))) return;

        heldTicks = System.Math.Min(HoldDuration, heldTicks + SampleInterval);
        standard.HeldTicks = heldTicks;
        if (!launchedAssault && heldTicks >= AssaultAt)
        {
            if (!SpawnAssault(map)) { Lose(); return; }
            launchedAssault = true;
        }
        if (!launchedAssault || heldTicks < HoldDuration ||
            attackers.Any(pawn => pawn is { Spawned: true, Dead: false, Downed: false, IsPrisoner: false })) return;

        site.SetFaction(sponsor);
        site.customLabel = "TM_Royalty_CrossingSecured".Translate();
        standard.SetFaction(sponsor);
        OrderGarrison.Arrive(map, sponsor, standard.Position, "TM_OrderKnight", "TM_OrderRecruit", "TM_OrderRecruit");
        Find.LetterStack.ReceiveLetter("TM_Royalty_CrossingReliefLabel".Translate(),
            "TM_Royalty_CrossingRelief".Translate(), LetterDefOf.PositiveEvent, standard, sponsor);
        Complete();
    }

    private bool SpawnAssault(Map map)
    {
        if (attackersFaction is not { defeated: false }) return false;
        var parms = new IncidentParms { target = map, faction = attackersFaction, points = threatPoints };
        var group = PawnGroupMakerUtility.GeneratePawns(IncidentParmsUtility.GetDefaultPawnGroupMakerParms(
            PawnGroupKindDefOf.Combat, parms, ensureCanGenerateAtLeastOnePawn: true)).ToList();
        if (group.Count == 0) return false;
        var easternBank = GenStep_OrderCrossing.EastBank(map);
        foreach (var raider in group)
            GenSpawn.Spawn(raider, CellFinder.RandomClosewalkCellNear(easternBank, map, 3), map);
        LordMaker.MakeNewLord(attackersFaction, new LordJob_EnvoyAmbush(standard), map, group);
        attackers = group;
        Find.LetterStack.ReceiveLetter("TM_Royalty_CrossingAssaultLabel".Translate(),
            "TM_Royalty_CrossingAssault".Translate(), LetterDefOf.ThreatBig, group[0], attackersFaction);
        return true;
    }

    private void Lose() => Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));

    public override void Cleanup()
    {
        foreach (var lord in attackers.Where(pawn => pawn?.Spawned == true).Select(pawn => pawn.GetLord()).Where(lord => lord != null).Distinct())
            lord.ReceiveMemo(LordJob_EnvoyAmbush.EndMemo);
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref standard, "standard");
        Scribe_References.Look(ref sponsor, "sponsor");
        Scribe_References.Look(ref attackersFaction, "attackersFaction");
        Scribe_Values.Look(ref threatPoints, "threatPoints");
        Scribe_Values.Look(ref heldTicks, "heldTicks");
        Scribe_Values.Look(ref visited, "visited");
        Scribe_Values.Look(ref launchedAssault, "launchedAssault");
        Scribe_Collections.Look(ref attackers, "attackers", LookMode.Reference);
        attackers ??= new List<Pawn>();
    }
}

public sealed class GenStep_OrderCrossing : GenStep
{
    internal const int RiverHalfWidth = 4;
    internal const int BridgeHalfWidth = 2;
    public override int SeedPart => 691728853;
    internal static IntVec3 EastBank(Map map) => map.Center + new IntVec3(16, 0, 0);

    public override void Generate(Map map, GenStepParams parms)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Building_OrderCrossingStandard standard) return;
        var center = map.Center;
        var bridge = TerrainDef.Named("Bridge");
        for (int dx = -RiverHalfWidth; dx <= RiverHalfWidth; dx++)
        {
            for (int z = 0; z < map.Size.z; z++)
            {
                var cell = new IntVec3(center.x + dx, 0, z);
                ClearCell(map, cell);
                map.terrainGrid.SetTerrain(cell, TerrainDefOf.WaterDeep);
                if (System.Math.Abs(z - center.z) <= BridgeHalfWidth)
                    map.terrainGrid.SetTerrain(cell, bridge);
            }
        }
        foreach (var cell in CellRect.CenteredOn(center, 39, 9).Cells.Where(cell =>
            System.Math.Abs(cell.x - center.x) > RiverHalfWidth))
        {
            ClearCell(map, cell);
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.FlagstoneSandstone);
        }
        var position = center + new IntVec3(-10, 0, 0);
        GenSpawn.Spawn(contents.Take(standard), position, map);
        MapGenerator.SetVar("RectOfInterest", CellRect.CenteredOn(position, 19, 13));
    }

    private static void ClearCell(Map map, IntVec3 cell)
    {
        foreach (var obstacle in cell.GetThingList(map).Where(thing =>
            thing.def.category == ThingCategory.Building || thing.def.category == ThingCategory.Plant).ToList())
            obstacle.Destroy(DestroyMode.Vanish);
        map.roofGrid.SetRoof(cell, null);
    }
}

public sealed class Building_OrderCrossingStandard : Building
{
    public const float DefenseRadius = 12f;
    public int HeldTicks;

    internal bool UsableBridge
    {
        get
        {
            var center = Map.Center;
            var margin = GenStep_OrderCrossing.RiverHalfWidth + 1;
            var west = center - new IntVec3(margin, 0, 0);
            var east = center + new IntVec3(margin, 0, 0);
            return Map.reachability.CanReach(west, east, PathEndMode.OnCell, TraverseParms.For(TraverseMode.PassDoors));
        }
    }

    public override string GetInspectString()
    {
        var text = base.GetInspectString();
        string hold = "TM_Royalty_CrossingProgress".Translate(HeldTicks.ToStringTicksToPeriod()).ToString();
        return text.NullOrEmpty() ? hold : text + "\n" + hold;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref HeldTicks, "heldTicks");
    }
}
