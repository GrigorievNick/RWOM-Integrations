using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI.Group;

namespace TorannMagic.Royalty;

public sealed class CourierInterceptionQuest : QuestNode
{
    protected override bool TestRunInt(Slate slate) => TryFindContract(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TryFindContract(slate, out var home, out var guild, out var coven) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 4, maxDist: 12)) return;
        slate.Set("map", home);

        var courierPartDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_CovenCourier");
        var campDef = DefDatabase<SitePartDef>.GetNamed("BanditCamp");
        var site = SiteMaker.MakeSite(new[] { campDef, courierPartDef }, tile, coven,
            ifHostileThenMustRemainHostile: true, threatPoints: slate.Get("points", 350f));
        var courierPart = site.parts.Single(part => part.def == courierPartDef);
        var courier = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("TM_CovenAcolyte"), coven,
            PawnGenerationContext.NonPlayer, tile, forceGenerateNewPawn: true));
        slate.Set("courierName", courier.LabelShort);
        var dispatch = ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_SealedDispatch"));
        courier.inventory.innerContainer.TryAdd(dispatch);
        courierPart.things = new ThingOwner<Thing>(courierPart, oneStackOnly: true);
        courierPart.things.dontTickContents = true;
        courierPart.things.TryAdd(courier);

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = guild,
            minimumTitle = guild.def.RoyalTitlesAwardableInSeniorityOrderForReading[0]
        });
        quest.SpawnWorldObject(site);
        var delivery = new QuestPart_ReturnContractItem
        {
            inSignalEnable = slate.Get<string>("inSignal"),
            artifact = dispatch,
            home = home.Parent
        };
        quest.AddPart(delivery);
        FactionContractRewards.Add(guild, home, delivery.OutSignalCompleted, favor: 7, goodwill: 15,
            FactionContractRewards.SmokeEquipmentReward(),
            new ThingDefCount(ThingDefOf.MedicineIndustrial, 6));
        quest.End(QuestEndOutcome.Success, inSignal: delivery.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: delivery.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(8 * GenDate.TicksPerDay);
    }

    private static bool TryFindContract(Slate slate, out Map home, out Faction guild, out Faction coven)
    {
        static bool Valid(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Valid(home)) home = Find.Maps.FirstOrDefault(Valid);
        guild = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => f.def.defName == "TM_AssassinGuild" &&
            !f.defeated && f.def.HasRoyalTitles && PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists
                .Any(pawn => pawn.royalty?.GetCurrentTitle(f) != null));
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f =>
            f.def.defName == "TM_DarkCoven" && !f.defeated && f.HostileTo(Faction.OfPlayer));
        return home != null && guild != null && coven != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class GenStep_CovenCourier : GenStep_Scatterer
{
    public override int SeedPart => 338463779;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && cell.Standable(map) && !cell.Fogged(map);

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var things = parms.sitePart?.things;
        if (things?.FirstOrDefault() is not Pawn courier) return;
        var guards = map.mapPawns.AllPawnsSpawned.FirstOrDefault(pawn => pawn.Faction == courier.Faction && pawn.GetLord() != null);
        GenSpawn.Spawn((Pawn)things.Take(courier), cell, map);
        guards?.GetLord().AddPawn(courier);
    }
}
