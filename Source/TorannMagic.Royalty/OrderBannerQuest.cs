using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace TorannMagic.Royalty;

public sealed class OrderBannerQuest : StolenArtifactQuest
{
    protected override string SponsorDef => "TM_WarriorOrder";
    protected override string ArtifactDef => "TM_Royalty_OrderFieldBanner";
    protected override string DefendersDef => "TM_AssassinGuild";

    protected override QuestPart_ReturnContractItem CreateObjective(Site site)
        => new QuestPart_ReturnOrderBanner { camp = site };

    protected override void AddRewards(Faction sponsor, Map home, string success)
    {
        QuestGen.quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = sponsor, minimumTitle = sponsor.def.RoyalTitlesAwardableInSeniorityOrderForReading[2]
        });
        FactionContractRewards.Add(sponsor, home, success, favor: 8, goodwill: 15,
            new ThingDefCount(ThingDefOf.MedicineIndustrial, 10), new ThingDefCount(ThingDef.Named("TM_ElephantTusk"), 1));
    }
}

public sealed class QuestPart_ReturnOrderBanner : QuestPart_ReturnCampItem
{
    private bool campSecured;

    protected override bool ReadyForDelivery => campSecured;

    public override void QuestPartTick()
    {
        if (!campSecured && Find.TickManager.TicksGame % 60 == 0 && camp?.Map is Map map &&
            !map.mapPawns.SpawnedPawnsInFaction(camp.Faction).Any(guard => !guard.Dead && !guard.Downed))
        {
            campSecured = true;
            Messages.Message("TM_Royalty_OrderBannerCampSecured".Translate(), camp, MessageTypeDefOf.PositiveEvent);
        }
        base.QuestPartTick();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref campSecured, "campSecured");
    }
}
