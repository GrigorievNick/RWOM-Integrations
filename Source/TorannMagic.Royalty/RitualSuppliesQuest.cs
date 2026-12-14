using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace TorannMagic.Royalty;

public sealed class RitualSuppliesQuest : QuestNode
{
    private const int MagicyteRequired = 60;

    protected override bool TestRunInt(Slate slate) => TrySetContext(slate);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TrySetContext(slate)) return;
        var map = slate.Get<Map>("map");
        var sponsor = slate.Get<Faction>("contractFaction");
        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = sponsor,
            minimumTitle = sponsor.def.RoyalTitlesAwardableInSeniorityOrderForReading[0]
        });

        var shuttle = QuestGen_Shuttle.GenerateShuttle(
            requiredItems: new[] { new ThingDefCount(ThingDef.Named("RawMagicyte"), MagicyteRequired) },
            dropEverythingIfUnsatisfied: true, hideControls: false);
        string tag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID("ritualCourier");
        QuestUtility.AddQuestTag(shuttle, tag);
        string delivered = QuestGenUtility.QuestTagSignal(tag, "SentSatisfied");
        var ship = quest.GenerateTransportShip(TransportShipDefOf.Ship_Shuttle, null, shuttle).transportShip;
        quest.AddShipJob_Arrive(ship, map.Parent, startMode: ShipJobStartMode.Instant);
        quest.AddShipJob_WaitTime(ship, GenDate.TicksPerDay * 2, leaveImmediatelyWhenSatisfied: false);
        quest.AddShipJob_FlyAway(ship);
        quest.SendTransportShipAwayOnCleanup(ship, unsatisfiedDropMode: TransportShipDropMode.All);

        FactionContractRewards.Add(sponsor, map, delivered, favor: 6, goodwill: 15,
            new ThingDefCount(ThingDef.Named("ManaPotion"), 3),
            new ThingDefCount(ThingDef.Named("TM_CastScroll_Purify"), 1));
        quest.End(QuestEndOutcome.Success, inSignal: delivered, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.QuestTagSignal(tag, "SentUnsatisfied"), sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.QuestTagSignal(tag, "Destroyed"), sendStandardLetter: true);
    }

    private static bool TrySetContext(Slate slate)
    {
        var def = DefDatabase<FactionDef>.GetNamedSilentFail("TM_DarkCoven");
        if (def == null) return false;
        var faction = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => f.def == def && !f.defeated &&
            f.def.HasRoyalTitles && PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists.Any(
                pawn => pawn.royalty?.GetCurrentTitle(f) != null));
        if (faction == null) return false;

        var map = slate.Get<Map>("map");
        if (!IsLandingMap(map))
            map = Find.Maps.FirstOrDefault(IsLandingMap);
        if (map == null) return false;
        slate.Set("map", map);
        slate.Set("contractFaction", faction);
        return true;
    }

    private static bool IsLandingMap(Map map)
        => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
}
