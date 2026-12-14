using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace TorannMagic.Royalty;

public sealed class GuildDefectorQuest : QuestNode
{
    private const int RequiredSeniority = 4;

    protected override bool TestRunInt(Slate slate) => TryFindContract(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TryFindContract(slate, out var home, out var guild, out var coven) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 15)) return;
        slate.Set("map", home);

        var prisonDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_CovenDefectorPrison");
        var site = SiteMaker.MakeSite(new[] { DefDatabase<SitePartDef>.GetNamed("BanditCamp"), prisonDef }, tile, coven,
            ifHostileThenMustRemainHostile: true, threatPoints: slate.Get("points", 500f));
        var prisoner = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("TM_CovenAcolyte"), coven,
            PawnGenerationContext.NonPlayer, tile, forceGenerateNewPawn: true));
        prisoner.guest.SetGuestStatus(coven, GuestStatus.Prisoner);
        var prison = site.parts.Single(part => part.def == prisonDef);
        prison.things = new ThingOwner<Thing>(prison, oneStackOnly: true) { dontTickContents = true };
        prison.things.TryAdd(prisoner);
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("guildDefector", prisoner.LabelShort) });

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = guild, minimumTitle = guild.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        quest.SpawnWorldObject(site);
        var objective = new QuestPart_GuildDefector
        {
            inSignalEnable = slate.Get<string>("inSignal"), prisoner = prisoner, site = site, home = home.Parent, sponsor = guild
        };
        quest.AddPart(objective);
        FactionContractRewards.Add(guild, home, objective.OutSignalCompleted, favor: 12, goodwill: 18,
            new ThingDefCount(ThingDef.Named("MedicineIndustrial"), 12), new ThingDefCount(ThingDef.Named("TM_CastScroll_Blink"), 1));
        quest.End(QuestEndOutcome.Success, inSignal: objective.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: objective.OutSignalCompleted + ".Lost", sendStandardLetter: true);
        quest.AddDeadline(10 * GenDate.TicksPerDay);
    }

    private static bool TryFindContract(Slate slate, out Map home, out Faction guild, out Faction coven)
    {
        static bool Valid(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Valid(home)) home = Find.Maps.FirstOrDefault(Valid);
        guild = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_AssassinGuild" &&
            !faction.defeated && faction.def.HasRoyalTitles && FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority));
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction =>
            faction.def.defName == "TM_DarkCoven" && !faction.defeated && faction.HostileTo(Faction.OfPlayer));
        return home != null && guild != null && coven != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class QuestPart_GuildDefector : QuestPartActivable
{
    public Pawn prisoner;
    public Site site;
    public MapParent home;
    public Faction sponsor;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (prisoner is { Dead: false, Destroyed: false } && prisoner.MapHeld != null)
                yield return new GlobalTargetInfo(prisoner);
        }
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (prisoner is not { Dead: false, Destroyed: false } || home is not { Destroyed: false } ||
            (prisoner.Faction != Faction.OfPlayer && (site is not { Destroyed: false } ||
                (site.Map != null && prisoner.MapHeld != site.Map))))
        {
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Lost"));
            return;
        }

        if (prisoner.Faction == Faction.OfPlayer && prisoner.Spawned && prisoner.Map == home.Map)
            Complete();
    }

    public override void Cleanup()
    {
        FactionAidWithdrawal.Schedule(prisoner, sponsor, quest);
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref prisoner, "prisoner");
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref home, "home");
        Scribe_References.Look(ref sponsor, "sponsor");
    }
}
