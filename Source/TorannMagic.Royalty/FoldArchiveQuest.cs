using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TorannMagic.Royalty;

public sealed class FoldArchiveQuest : QuestNode
{
    private const int RequiredSeniority = 3;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var fold, out var coven)) return;
        slate.Set("map", home);

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = fold, minimumTitle = fold.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        var defense = new QuestPart_FoldArchive
        {
            inSignalEnable = slate.Get<string>("inSignal"),
            home = home.Parent, coven = coven, threatPoints = slate.Get("points", 475f)
        };
        quest.AddPart(defense);
        FactionContractRewards.Add(fold, home, defense.OutSignalCompleted, favor: 10, goodwill: 16,
            new ThingDefCount(ThingDef.Named("BookOfEnchanter"), 1), new ThingDefCount(ThingDef.Named("RawMagicyte"), 50));
        quest.End(QuestEndOutcome.Success, inSignal: defense.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: defense.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(2 * GenDate.TicksPerDay);
    }

    private static bool FindParticipants(Slate slate, out Map home, out Faction fold, out Faction coven)
    {
        static bool Suitable(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground &&
            !map.Tile.LayerDef.isSpace && QuestPart_FoldArchive.FindArchiveCell(map).IsValid;
        home = slate.Get<Map>("map");
        if (!Suitable(home)) home = Find.Maps.FirstOrDefault(Suitable);
        fold = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "Seers" &&
            !faction.defeated && faction.def.HasRoyalTitles && !faction.HostileTo(Faction.OfPlayer) &&
            FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_DarkCoven" &&
            !faction.defeated && faction.HostileTo(Faction.OfPlayer));
        return home != null && fold != null && coven != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class QuestPart_FoldArchive : QuestPartActivable
{
    private const int WaveInterval = 4 * GenDate.TicksPerHour;
    private const int WaveTotal = 2;
    public MapParent home;
    public Faction coven;
    public float threatPoints;
    private Building archive;
    private int wavesLaunched;
    private int nextWaveAt;
    private List<Pawn> attackers = new();

    internal static IntVec3 FindArchiveCell(Map map)
    {
        var center = map.mapPawns.FreeColonistsSpawned.FirstOrDefault()?.Position ?? map.Center;
        return GenRadial.RadialCellsAround(center, 45f, false).FirstOrFallback(cell =>
            cell.InBounds(map) && !cell.OnEdge(map) && cell.Standable(map) && !cell.Roofed(map) && !cell.Fogged(map) &&
            cell.GetThingList(map).Count == 0 && cell.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy) &&
            map.reachability.CanReachMapEdge(cell, TraverseParms.For(TraverseMode.PassDoors)), IntVec3.Invalid);
    }

    protected override void Enable(SignalArgs args)
    {
        base.Enable(args);
        if (home?.Map is not Map map) return;
        var cell = FindArchiveCell(map);
        if (!cell.IsValid) return;
        archive = (Building)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_FoldArchiveCache"));
        archive.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(archive, cell, map);
        nextWaveAt = Find.TickManager.TicksGame + WaveInterval;
        Find.LetterStack.ReceiveLetter("TM_Royalty_ArchiveArrivedLabel".Translate(),
            "TM_Royalty_ArchiveArrived".Translate(), LetterDefOf.NeutralEvent, archive);
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        int now = Find.TickManager.TicksGame;
        if (now % 60 != 0) return;
        if (archive is not { Spawned: true, Destroyed: false } || home?.Map != archive.Map || coven is not { defeated: false })
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (wavesLaunched < WaveTotal)
        {
            if (now < nextWaveAt) return;
            if (SpawnWave())
            {
                wavesLaunched++;
                nextWaveAt = now + WaveInterval;
            }
            else
                Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (!attackers.Any(pawn => pawn is { Spawned: true, Dead: false, Downed: false, IsPrisoner: false })) Complete();
    }

    private bool SpawnWave()
    {
        var map = archive.Map;
        if (!CellFinder.TryFindRandomEdgeCellWith(cell => cell.Standable(map) &&
            map.reachability.CanReach(cell, archive.Position, PathEndMode.Touch, TraverseParms.For(TraverseMode.PassDoors)),
            map, 0f, out var edge)) return false;
        var parms = new IncidentParms { target = map, faction = coven, points = threatPoints * (wavesLaunched == 0 ? .75f : 1f) };
        var wave = PawnGroupMakerUtility.GeneratePawns(IncidentParmsUtility.GetDefaultPawnGroupMakerParms(
            PawnGroupKindDefOf.Combat, parms, ensureCanGenerateAtLeastOnePawn: true)).ToList();
        if (wave.Count == 0) return false;
        foreach (var attacker in wave)
            GenSpawn.Spawn(attacker, CellFinder.RandomClosewalkCellNear(edge, map, 3), map);
        LordMaker.MakeNewLord(coven, new LordJob_EnvoyAmbush(archive), map, wave);
        attackers.AddRange(wave);
        Find.LetterStack.ReceiveLetter("TM_Royalty_ArchiveAssaultLabel".Translate(),
            "TM_Royalty_ArchiveAssault".Translate(wavesLaunched + 1, WaveTotal),
            LetterDefOf.ThreatBig, wave[0], coven);
        return true;
    }

    public override void Cleanup()
    {
        foreach (var lord in attackers.Where(pawn => pawn?.Spawned == true).Select(pawn => pawn.GetLord()).Where(lord => lord != null).Distinct())
            lord.ReceiveMemo(LordJob_EnvoyAmbush.EndMemo);
        if (archive is { Destroyed: false }) archive.Destroy(DestroyMode.Vanish);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref home, "home");
        Scribe_References.Look(ref coven, "coven");
        Scribe_References.Look(ref archive, "archive");
        Scribe_Values.Look(ref threatPoints, "threatPoints");
        Scribe_Values.Look(ref wavesLaunched, "wavesLaunched");
        Scribe_Values.Look(ref nextWaveAt, "nextWaveAt");
        Scribe_Collections.Look(ref attackers, "attackers", LookMode.Reference);
        attackers ??= new List<Pawn>();
    }
}
