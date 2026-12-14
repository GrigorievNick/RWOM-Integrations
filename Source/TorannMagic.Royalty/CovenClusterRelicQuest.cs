using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace TorannMagic.Royalty;

public sealed class CovenClusterRelicQuest : QuestNode
{
    protected override bool TestRunInt(Slate slate) => TryContext(slate, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TryContext(slate, out var home, out var coven) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 15)) return;
        slate.Set("map", home);
        var stashDef = DefDatabase<SitePartDef>.GetNamed("ItemStash");
        var clusterDef = DefDatabase<SitePartDef>.GetNamed("MechClusterForceNoConditionCauser");
        var site = SiteMaker.MakeSite(new[] { stashDef, clusterDef }, tile, Faction.OfMechanoids,
            ifHostileThenMustRemainHostile: true, threatPoints: slate.Get("points", 600f));
        var stash = site.parts.Single(part => part.def == stashDef);
        var relic = ThingMaker.MakeThing(ThingDef.Named("TM_Artifact_OrbOfSouls"));
        stash.things = new ThingOwner<Thing>(stash, oneStackOnly: true);
        stash.things.dontTickContents = true;
        stash.things.TryAdd(relic);

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = coven,
            minimumTitle = coven.def.RoyalTitlesAwardableInSeniorityOrderForReading[0]
        });
        quest.SpawnWorldObject(site);
        var delivery = new QuestPart_ReturnContractItem
        {
            inSignalEnable = slate.Get<string>("inSignal"), artifact = relic, home = home.Parent
        };
        quest.AddPart(delivery);
        FactionContractRewards.Add(coven, home, delivery.OutSignalCompleted, favor: 12, goodwill: 20,
            new ThingDefCount(ThingDef.Named("BookOfNecromancer"), 1), new ThingDefCount(ThingDef.Named("RawMagicyte"), 75));
        quest.End(QuestEndOutcome.Success, inSignal: delivery.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: delivery.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(12 * GenDate.TicksPerDay);
    }

    private static bool TryContext(Slate slate, out Map home, out Faction coven)
    {
        static bool Valid(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Valid(home)) home = Find.Maps.FirstOrDefault(Valid);
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => f.def.defName == "TM_DarkCoven" && !f.defeated &&
            f.def.HasRoyalTitles && PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists
                .Any(pawn => pawn.royalty?.GetCurrentTitle(f) != null));
        return home != null && coven != null && Faction.OfMechanoids != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}
