using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace TorannMagic.Royalty;

public sealed class GuildRegistryQuest : StolenArtifactQuest
{
    protected override string SponsorDef => "TM_AssassinGuild";
    protected override string ArtifactDef => "TM_Royalty_GuildRegistry";
    protected override string CachePartDef => "TM_Royalty_CovenRegistryCache";

    protected override bool CanSponsor(Faction faction)
        => FactionContractRewards.HasColonistWithTitleTier(faction, 2);

    protected override QuestPart_ReturnCampItem CreateObjective(Site site) => new() { camp = site };

    protected override void AddRewards(Faction sponsor, Map home, string success)
    {
        QuestGen.quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = sponsor, minimumTitle = sponsor.def.RoyalTitlesAwardableInSeniorityOrderForReading[2]
        });
        FactionContractRewards.Add(sponsor, home, success, favor: 8, goodwill: 15,
            new ThingDefCount(ThingDef.Named("TM_CastScroll_Blink"), 2), FactionContractRewards.SmokeEquipmentReward());
    }
}

public sealed class GenStep_CovenRegistryCache : GenStep_Scatterer
{
    public override int SeedPart => 421209772;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && cell.Standable(map) && cell.GetThingList(map).Count == 0;

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Thing registry) return;
        var safe = (Building_CovenRegistrySafe)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_CovenRegistrySafe"));
        contents.TryTransferToContainer(registry, safe.GetDirectlyHeldThings(), registry.stackCount);
        GenSpawn.Spawn(safe, cell, map);
    }
}

public sealed class Building_CovenRegistrySafe : Building_Casket
{
    public override int OpenTicks => 360;

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        GetDirectlyHeldThings().ClearAndDestroyContents();
        base.Destroy(mode);
    }
}
