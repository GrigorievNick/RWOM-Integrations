using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;

namespace TorannMagic.Royalty;

public sealed class CovenRecordsQuest : QuestNode
{
    private const int RequiredSeniority = 9;
    private static readonly string[] RecordDefs = { "TM_Royalty_CovenRitualLedger", "TM_Royalty_CovenGateDiagram", "TM_Royalty_CovenNames" };

    protected override bool TestRunInt(Slate slate) => TryFindSponsor(slate, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TryFindSponsor(slate, out var home, out var coven) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 12)) return;
        slate.Set("map", home);
        var archiveDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_CovenEvacuationArchive");
        var archive = SiteMaker.MakeSite(new[] { archiveDef }, tile, null, ifHostileThenMustRemainHostile: false);
        var part = archive.parts.Single();
        var records = RecordDefs.Select(name => ThingMaker.MakeThing(ThingDef.Named(name))).ToList();
        part.things = new ThingOwner<Thing>(part, oneStackOnly: false) { dontTickContents = true };
        foreach (var record in records) part.things.TryAdd(record);

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = coven, minimumTitle = coven.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(archive);
        var objective = new QuestPart_CovenRecords
        {
            inSignalEnable = slate.Get<string>("inSignal"), archive = archive, home = home.Parent, remaining = records
        };
        quest.AddPart(objective);
        FactionContractRewards.Add(coven, home, objective.OutSignalCompleted, favor: 18, goodwill: 24,
            new ThingDefCount(ThingDef.Named("BookOfNecromancer"), 1), new ThingDefCount(ThingDef.Named("RawMagicyte"), 110));
        quest.End(QuestEndOutcome.Success, inSignal: objective.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: objective.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(12 * GenDate.TicksPerDay);
    }

    private static bool TryFindSponsor(Slate slate, out Map home, out Faction coven)
    {
        static bool Suitable(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Suitable(home)) home = Find.Maps.FirstOrDefault(Suitable);
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_DarkCoven" &&
            !faction.defeated && faction.def.HasRoyalTitles && FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        return home != null && coven != null;
    }
}

public sealed class QuestPart_CovenRecords : QuestPartActivable
{
    private const int EvacuationTicks = 6 * GenDate.TicksPerHour;
    public Site archive;
    public MapParent home;
    public List<Thing> remaining;
    private int collapseAt = -1;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        => remaining.Where(record => record is { Spawned: true }).Select(record => new GlobalTargetInfo(record));

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        int now = Find.TickManager.TicksGame;
        if (now % 60 != 0) return;
        if (home is not { Destroyed: false } || remaining.Any(record => record is not { Destroyed: false }))
        {
            Lose();
            return;
        }
        var archiveMap = archive?.Map;
        if (archiveMap != null && collapseAt < 0)
        {
            collapseAt = now + EvacuationTicks;
            Find.LetterStack.ReceiveLetter("TM_Royalty_RecordsCollapseLabel".Translate(),
                "TM_Royalty_RecordsCollapse".Translate(), LetterDefOf.ThreatSmall, archive);
        }
        for (int index = remaining.Count - 1; index >= 0; index--)
        {
            var record = remaining[index];
            if (!record.Spawned || record.Map != home.Map) continue;
            remaining.RemoveAt(index);
            record.Destroy();
            Messages.Message("TM_Royalty_RecordsDelivered".Translate(3 - remaining.Count, 3), MessageTypeDefOf.PositiveEvent);
        }
        if (remaining.Count == 0)
        {
            Complete();
            return;
        }
        if (archiveMap != null && now >= collapseAt)
        {
            bool burned = false;
            foreach (var record in remaining.Where(record => record.MapHeld == archiveMap))
            {
                FireUtility.TryStartFireIn(record.PositionHeld, archiveMap, .6f, null);
                record.Destroy();
                burned = true;
            }
            if (burned) Lose();
        }
    }

    private void Lose() => Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));

    public override void Cleanup()
    {
        QuestPart_DestroyWorldObject.TryRemove(archive);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref archive, "archive");
        Scribe_References.Look(ref home, "home");
        Scribe_Collections.Look(ref remaining, "remaining", LookMode.Reference);
        remaining ??= new List<Thing>();
        Scribe_Values.Look(ref collapseAt, "collapseAt", -1);
    }
}

public sealed class GenStep_CovenEvacuationArchive : GenStep_Scatterer
{
    public override int SeedPart => 38470019;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && !cell.Fogged(map) && ArchiveSpots(cell, map).Count() == 3;

    private static IEnumerable<IntVec3> ArchiveSpots(IntVec3 center, Map map)
    {
        foreach (var offset in new[] { IntVec3.West * 14, IntVec3.East * 14, IntVec3.North * 12 })
        {
            var position = GenRadial.RadialCellsAround(center + offset, 5f, true).FirstOrFallback(cell =>
                cell.InBounds(map) && cell.Standable(map) && cell.GetThingList(map).Count == 0 &&
                map.reachability.CanReachMapEdge(cell, TraverseParms.For(TraverseMode.PassDoors)), IntVec3.Invalid);
            if (position.IsValid) yield return position;
        }
    }

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents == null) return;
        foreach (var (position, record) in ArchiveSpots(cell, map).Zip(contents.ToList()))
        {
            foreach (var floor in CellRect.CenteredOn(position, 1, 1).Cells.Where(spot => spot.InBounds(map) && spot.Standable(map)))
                map.terrainGrid.SetTerrain(floor, TerrainDefOf.FlagstoneSandstone);
            GenSpawn.Spawn(contents.Take(record), position, map);
        }
    }
}
