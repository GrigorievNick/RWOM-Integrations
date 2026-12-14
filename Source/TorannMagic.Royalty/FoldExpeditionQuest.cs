using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace TorannMagic.Royalty;

public sealed class FoldExpeditionQuest : QuestNode
{
    private const int RequiredSeniority = 6;

    protected override bool TestRunInt(Slate slate) => FindParticipants(slate, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!FindParticipants(slate, out var home, out var fold) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 15)) return;
        slate.Set("map", home);
        var campDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_FoldExpeditionCamp");
        var packDef = DefDatabase<SitePartDef>.GetNamed("Manhunters");
        var site = SiteMaker.MakeSite(new[] { campDef, packDef }, tile, null,
            ifHostileThenMustRemainHostile: false, threatPoints: slate.Get("points", 420f));
        var pack = site.parts.Single(part => part.def == packDef);
        pack.parms.animalKind ??= PawnKindDef.Named("Wolf_Timber");
        var camp = site.parts.Single(part => part.def == campDef);
        camp.things = new ThingOwner<Thing>(camp, oneStackOnly: false) { dontTickContents = true };
        var researchers = new List<Pawn>(2);
        for (int index = 0; index < 2; index++)
        {
            var member = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("SeerDefender"),
                fold, PawnGenerationContext.NonPlayer, tile, forceGenerateNewPawn: true));
            camp.things.TryAdd(member);
            researchers.Add(member);
        }
        QuestGen.AddQuestDescriptionRules(new List<Rule>
        {
            new Rule_String("foldExpeditionFirst", researchers[0].LabelShort),
            new Rule_String("foldExpeditionSecond", researchers[1].LabelShort)
        });

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = fold, minimumTitle = fold.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        var rescue = new QuestPart_FoldExpedition
        {
            inSignalEnable = slate.Get<string>("inSignal"), members = researchers, site = site, home = home.Parent, sponsor = fold
        };
        quest.AddPart(rescue);
        FactionContractRewards.Add(fold, home, rescue.OutSignalCompleted, favor: 16, goodwill: 22,
            new ThingDefCount(ThingDef.Named("BookOfArcanist"), 1), new ThingDefCount(ThingDefOf.MedicineIndustrial, 14));
        quest.End(QuestEndOutcome.Success, inSignal: rescue.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: rescue.OutSignalCompleted + ".Lost", sendStandardLetter: true);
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
        return home != null && fold != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class GenStep_FoldExpeditionCamp : GenStep_Scatterer
{
    public override int SeedPart => 704139671;

    private static bool Clear(IntVec3 cell, Map map)
        => cell.InBounds(map) && cell.Standable(map) && !cell.Fogged(map) && cell.GetThingList(map).Count == 0;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && Clear(cell + new IntVec3(-2, 0, 0), map) &&
            Clear(cell + new IntVec3(-2, 0, -1), map) && Clear(cell + new IntVec3(2, 0, 0), map) &&
            Clear(cell + new IntVec3(2, 0, -1), map);

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents == null) return;
        var members = contents.OfType<Pawn>().ToArray();
        for (int index = 0; index < members.Length; index++)
        {
            var member = (Pawn)contents.Take(members[index]);
            HealthUtility.DamageUntilDowned(member, allowBleedingWounds: false);
            HealthUtility.DamageLegsUntilIncapableOfMoving(member, allowBleedingWounds: false);
            member.mindState.WillJoinColonyIfRescued = true;
            var position = cell + new IntVec3(index == 0 ? -2 : 2, 0, 0);
            GenSpawn.Spawn(member, position, map);
            GenSpawn.Spawn(ThingMaker.MakeThing(ThingDef.Named("Bedroll"), ThingDefOf.Cloth),
                position + IntVec3.South, map);
        }
        MapGenerator.SetVar("RectOfInterest", CellRect.CenteredOn(cell, 5, 5));
    }
}

public sealed class QuestPart_FoldExpedition : QuestPartActivable
{
    public List<Pawn> members = new();
    public Site site;
    public MapParent home;
    public Faction sponsor;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        => members.Where(member => member is { Destroyed: false, Dead: false } && member.MapHeld != null)
            .Select(member => new GlobalTargetInfo(member));

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (home is not { Destroyed: false } || members.Count != 2 ||
            members.Any(member => member is not { Dead: false, Destroyed: false } ||
                (member.Faction != Faction.OfPlayer && (site is not { Destroyed: false } ||
                    (site.HasMap && member.MapHeld != site.Map)))))
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (home.Map is Map colony && members.All(member => member.Faction == Faction.OfPlayer && member.MapHeld == colony))
            Complete();
    }

    public override void Cleanup()
    {
        foreach (var member in members)
            FactionAidWithdrawal.Schedule(member, sponsor, quest);
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref members, "members", LookMode.Reference);
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref home, "home");
        Scribe_References.Look(ref sponsor, "sponsor");
        members ??= new List<Pawn>();
    }
}
