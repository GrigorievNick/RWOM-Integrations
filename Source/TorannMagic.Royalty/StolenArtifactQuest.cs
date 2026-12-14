using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace TorannMagic.Royalty;

public class StolenArtifactQuest : QuestNode
{
    protected virtual string SponsorDef => "Seers";
    protected virtual string ArtifactDef => "TM_Artifact_OrbOfEternal";
    protected virtual string DefendersDef => "TM_DarkCoven";
    protected virtual string CachePartDef => "ItemStash";

    protected override bool TestRunInt(Slate slate) => TryFindContract(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TryFindContract(slate, out var home, out var sponsor, out var coven) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 4, maxDist: 14)) return;
        slate.Set("map", home);

        var stashDef = DefDatabase<SitePartDef>.GetNamed(CachePartDef);
        var campDef = DefDatabase<SitePartDef>.GetNamed("BanditCamp");
        var site = SiteMaker.MakeSite(new[] { campDef, stashDef }, tile, coven,
            ifHostileThenMustRemainHostile: true, threatPoints: slate.Get("points", 300f));
        var stash = site.parts.Single(part => part.def == stashDef);
        var artifact = ThingMaker.MakeThing(ThingDef.Named(ArtifactDef));
        stash.things = new ThingOwner<Thing>(stash, oneStackOnly: false);
        stash.things.dontTickContents = true;
        stash.things.TryAdd(artifact);

        var quest = QuestGen.quest;
        quest.SpawnWorldObject(site);
        var returnPart = CreateObjective(site);
        returnPart.inSignalEnable = slate.Get<string>("inSignal");
        returnPart.artifact = artifact;
        returnPart.home = home.Parent;
        quest.AddPart(returnPart);
        AddRewards(sponsor, home, returnPart.OutSignalCompleted);
        quest.End(QuestEndOutcome.Success, inSignal: returnPart.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: returnPart.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(12 * GenDate.TicksPerDay);
    }

    protected virtual QuestPart_ReturnContractItem CreateObjective(Site site) => new QuestPart_ReturnFoldArtifact();

    protected virtual bool CanSponsor(Faction faction) => !faction.HostileTo(Faction.OfPlayer);

    protected virtual void AddRewards(Faction sponsor, Map home, string success)
    {
        FactionContractRewards.Add(sponsor, home, success, favor: 8, goodwill: 15,
            new ThingDefCount(ThingDef.Named("BookOfArcanist"), 1), new ThingDefCount(ThingDef.Named("RawMagicyte"), 40));
    }

    private bool TryFindContract(Slate slate, out Map home, out Faction sponsor, out Faction coven)
    {
        static bool Valid(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Valid(home)) home = Find.Maps.FirstOrDefault(Valid);
        sponsor = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => f.def.defName == SponsorDef && !f.defeated &&
            f.def.HasRoyalTitles && CanSponsor(f));
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => f.def.defName == DefendersDef && !f.defeated &&
            f.HostileTo(Faction.OfPlayer));
        return home != null && sponsor != null && coven != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class ImperialStolenRelicQuest : StolenArtifactQuest
{
    protected override string SponsorDef => "Empire";
    protected override string ArtifactDef => "TM_Artifact_OrbOfConviction";

    protected override void AddRewards(Faction sponsor, Map home, string success)
    {
        FactionContractRewards.AddAlternatives(sponsor, home, success, favor: 8, goodwill: 0,
            new[] { new ThingDefCount(ThingDef.Named("BookOfEmpathy"), 1) },
            new[] { new ThingDefCount(ThingDef.Named("RawMagicyte"), 75) });
    }
}

public sealed class QuestPart_ReturnFoldArtifact : QuestPart_ReturnContractItem { }

public class QuestPart_ReturnCampItem : QuestPart_ReturnContractItem
{
    public Site camp;

    public override void Cleanup()
    {
        QuestPart_DestroyWorldObject.TryRemove(camp);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref camp, "camp");
    }
}

public class QuestPart_ReturnContractItem : QuestPartActivable
{
    public Thing artifact;
    public MapParent home;

    protected virtual bool ReadyForDelivery => true;

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (artifact == null || artifact.Destroyed || home == null || home.Destroyed)
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }
        if (!ReadyForDelivery || !artifact.Spawned || artifact.Map != home.Map) return;
        artifact.Destroy();
        Complete();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref artifact, "artifact");
        Scribe_References.Look(ref home, "home");
    }
}
