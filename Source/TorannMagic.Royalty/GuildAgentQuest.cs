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

public sealed class GuildAgentQuest : QuestNode
{
    private const int RequiredSeniority = 6;

    protected override bool TestRunInt(Slate slate) => TryFindContract(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TryFindContract(slate, out var home, out var guild, out var coven) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 15)) return;
        slate.Set("map", home);
        var safehouseDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_GuildSafehouse");
        var site = SiteMaker.MakeSite(new[] { safehouseDef }, tile, null, ifHostileThenMustRemainHostile: false);
        var agent = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("TM_GuildStalker"), guild,
            PawnGenerationContext.NonPlayer, tile, forceGenerateNewPawn: true));
        var limb = agent.health.hediffSet.GetNotMissingParts().FirstOrDefault(part => part.def == BodyPartDefOf.Leg)
            ?? agent.RaceProps.body.corePart;
        var injury = HediffMaker.MakeHediff(HediffDefOf.Cut, agent, limb);
        injury.Severity = 12f;
        agent.health.AddHediff(injury, limb);
        var safehouse = site.parts.Single();
        safehouse.things = new ThingOwner<Thing>(safehouse, oneStackOnly: true) { dontTickContents = true };
        safehouse.things.TryAdd(agent);
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("guildAgent", agent.LabelShort) });

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = guild, minimumTitle = guild.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        quest.AddPart(new QuestPart_ExtraFaction
        {
            affectedPawns = new List<Pawn> { agent }, extraFaction = new ExtraFaction(guild, ExtraFactionType.HomeFaction)
        });
        string agentTag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID("guildAgent");
        QuestUtility.AddQuestTag(agent, agentTag);
        var defense = new QuestPart_GuildSafehouse
        {
            inSignalEnable = slate.Get<string>("inSignal"),
            agent = agent, site = site, guild = guild, coven = coven, threatPoints = slate.Get("points", 550f)
        };
        quest.AddPart(defense);
        var shuttle = QuestGen_Shuttle.GenerateShuttle(owningFaction: guild, requiredPawns: new[] { agent },
            dropEverythingIfUnsatisfied: true, hideControls: false, shuttleDef: ThingDef.Named("TM_Royalty_GuildShuttle"));
        string shuttleTag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID("guildAgentShuttle");
        QuestUtility.AddQuestTag(shuttle, shuttleTag);
        var ship = quest.GenerateTransportShip(TransportShipDefOf.Ship_Shuttle, null, shuttle).transportShip;
        quest.AddShipJob_Arrive(ship, site, startMode: ShipJobStartMode.Instant, inSignal: defense.OutSignalCompleted);
        quest.AddShipJob_WaitTime(ship, GenDate.TicksPerDay, leaveImmediatelyWhenSatisfied: false, inSignal: defense.OutSignalCompleted);
        quest.AddShipJob_FlyAway(ship, inSignal: defense.OutSignalCompleted);
        quest.SendTransportShipAwayOnCleanup(ship, unsatisfiedDropMode: TransportShipDropMode.All);

        string delivered = QuestGenUtility.QuestTagSignal(shuttleTag, "SentSatisfied");
        FactionContractRewards.Add(guild, home, delivered, favor: 16, goodwill: 22,
            new ThingDefCount(ThingDef.Named("BookOfShadow"), 1), new ThingDefCount(ThingDefOf.MedicineIndustrial, 12));
        quest.End(QuestEndOutcome.Success, inSignal: delivered, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: defense.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.QuestTagSignal(agentTag, "Killed"), sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.QuestTagSignal(shuttleTag, "SentUnsatisfied"), sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.QuestTagSignal(shuttleTag, "Destroyed"), sendStandardLetter: true);
        quest.AddDeadline(8 * GenDate.TicksPerDay);
    }

    private static bool TryFindContract(Slate slate, out Map home, out Faction guild, out Faction coven)
    {
        static bool Suitable(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Suitable(home)) home = Find.Maps.FirstOrDefault(Suitable);
        guild = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_AssassinGuild" &&
            !faction.defeated && faction.def.HasRoyalTitles && FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction =>
            faction.def.defName == "TM_DarkCoven" && !faction.defeated && faction.HostileTo(Faction.OfPlayer));
        return home != null && guild != null && coven != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class GenStep_GuildSafehouse : GenStep_Scatterer
{
    public override int SeedPart => 261617249;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && CellRect.CenteredOn(cell, 5, 5).Cells.All(test =>
            test.InBounds(map) && test.Standable(map) && test.GetEdifice(map) == null && !test.Fogged(map) &&
            test.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy));

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Pawn agent) return;
        var footprint = CellRect.CenteredOn(cell, 5, 5);
        var openEntrance = new IntVec3(cell.x, 0, footprint.minZ);
        foreach (var border in footprint.EdgeCells.Where(border => border != openEntrance))
            GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog), border, map);
        foreach (var interior in footprint.ContractedBy(1).Cells)
            map.roofGrid.SetRoof(interior, RoofDefOf.RoofConstructed);
        agent.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn((Pawn)contents.Take(agent), cell, map);
        MapGenerator.SetVar("RectOfInterest", footprint);
    }
}

public sealed class QuestPart_GuildSafehouse : QuestPartActivable
{
    public Pawn agent;
    public Faction guild;
    public Faction coven;
    public Site site;
    public float threatPoints;
    private int attackAt = -1;
    private bool attackLaunched;
    private List<Pawn> hunters = new();

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        int now = Find.TickManager.TicksGame;
        if (now % 60 != 0) return;
        if (agent is not { Dead: false, Destroyed: false } || site is not { Destroyed: false } ||
            (attackAt >= 0 && (!agent.Spawned || agent.Map != site.Map || agent.IsPrisoner)))
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (site.Map is not Map map) return;
        if (attackAt < 0)
        {
            if (!agent.Spawned || agent.Map != map)
            {
                Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
                return;
            }
            attackAt = now + GenDate.TicksPerHour;
            Find.LetterStack.ReceiveLetter("TM_Royalty_SafehouseWarningLabel".Translate(),
                "TM_Royalty_SafehouseWarning".Translate(), LetterDefOf.ThreatSmall, agent);
            return;
        }
        if (now < attackAt) return;
        if (!attackLaunched)
        {
            SpawnHunters(map);
            if (hunters.Count == 0) Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            else attackLaunched = true;
            return;
        }
        if (hunters.Any(pawn => pawn is { Spawned: true, Dead: false, Downed: false, IsPrisoner: false })) return;
        Complete();
    }

    private void SpawnHunters(Map map)
    {
        if (coven == null || coven.defeated) return;
        if (!CellFinder.TryFindRandomEdgeCellWith(cell => cell.Standable(map) &&
            map.reachability.CanReach(cell, agent.Position, PathEndMode.Touch, TraverseParms.For(TraverseMode.NoPassClosedDoors)),
            map, 0f, out var edge)) return;
        var parms = new IncidentParms { target = map, faction = coven, points = threatPoints };
        hunters = PawnGroupMakerUtility.GeneratePawns(IncidentParmsUtility.GetDefaultPawnGroupMakerParms(
            PawnGroupKindDefOf.Combat, parms, ensureCanGenerateAtLeastOnePawn: true)).ToList();
        if (hunters.Count == 0) return;
        foreach (var hunter in hunters)
            GenSpawn.Spawn(hunter, CellFinder.RandomClosewalkCellNear(edge, map, 3), map);
        LordMaker.MakeNewLord(coven, new LordJob_EnvoyAmbush(agent), map, hunters);
        Find.LetterStack.ReceiveLetter("TM_Royalty_SafehouseAttackLabel".Translate(),
            "TM_Royalty_SafehouseAttack".Translate(), LetterDefOf.ThreatBig, hunters[0], coven);
    }

    public override void Cleanup()
    {
        FactionAidWithdrawal.Schedule(agent, guild, quest);
        foreach (var lord in hunters.Where(pawn => pawn?.Spawned == true).Select(pawn => pawn.GetLord()).Where(lord => lord != null).Distinct())
            lord.ReceiveMemo(LordJob_EnvoyAmbush.EndMemo);
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref agent, "agent");
        Scribe_References.Look(ref guild, "guild");
        Scribe_References.Look(ref coven, "coven");
        Scribe_References.Look(ref site, "site");
        Scribe_Values.Look(ref threatPoints, "threatPoints");
        Scribe_Values.Look(ref attackAt, "attackAt", -1);
        Scribe_Values.Look(ref attackLaunched, "attackLaunched");
        Scribe_Collections.Look(ref hunters, "hunters", LookMode.Reference);
        hunters ??= new List<Pawn>();
    }
}
