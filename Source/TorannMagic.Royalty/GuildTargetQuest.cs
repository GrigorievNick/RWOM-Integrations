using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace TorannMagic.Royalty;

public sealed class GuildTargetQuest : QuestNode
{
    protected override bool TestRunInt(Slate slate) => TryFindContract(slate, out _, out _, out _);

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TryFindContract(slate, out var home, out var guild, out var coven) ||
            !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, minDist: 5, maxDist: 15)) return;
        slate.Set("map", home);

        var targetSiteDef = DefDatabase<SitePartDef>.GetNamed("TM_Royalty_CovenGuildTarget");
        var banditCamp = DefDatabase<SitePartDef>.GetNamed("BanditCamp");
        var site = SiteMaker.MakeSite(new[] { banditCamp, targetSiteDef }, tile, coven,
            ifHostileThenMustRemainHostile: true, threatPoints: slate.Get("points", 450f));
        var targetPart = site.parts.Single(part => part.def == targetSiteDef);
        var target = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("TM_CovenInvoker"), coven,
            PawnGenerationContext.NonPlayer, tile, forceGenerateNewPawn: true));
        QuestGen.AddQuestDescriptionRules(new System.Collections.Generic.List<Rule> { new Rule_String("guildTarget", target.LabelShort) });
        targetPart.things = new ThingOwner<Thing>(targetPart, oneStackOnly: true) { dontTickContents = true };
        targetPart.things.TryAdd(target);

        var quest = QuestGen.quest;
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = guild, minimumTitle = guild.def.RoyalTitlesAwardableInSeniorityOrderForReading[3]
        });
        quest.SpawnWorldObject(site);
        var objective = new QuestPart_GuildTarget
        {
            inSignalEnable = slate.Get<string>("inSignal"), target = target, site = site
        };
        quest.AddPart(objective);
        FactionContractRewards.Add(guild, home, objective.OutSignalCompleted, favor: 10, goodwill: 16,
            new ThingDefCount(ThingDef.Named("BookOfShadow"), 1), FactionContractRewards.SmokeEquipmentReward());
        quest.End(QuestEndOutcome.Success, inSignal: objective.OutSignalCompleted, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: objective.OutSignalCompleted + ".Escaped", sendStandardLetter: true);
        quest.AddDeadline(8 * GenDate.TicksPerDay);
    }

    private static bool TryFindContract(Slate slate, out Map home, out Faction guild, out Faction coven)
    {
        static bool Valid(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        home = slate.Get<Map>("map");
        if (!Valid(home)) home = Find.Maps.FirstOrDefault(Valid);
        guild = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction => faction.def.defName == "TM_AssassinGuild" &&
            !faction.defeated && faction.def.HasRoyalTitles && FactionContractRewards.HasColonistWithTitleTier(faction, 3));
        coven = Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction =>
            faction.def.defName == "TM_DarkCoven" && !faction.defeated && faction.HostileTo(Faction.OfPlayer));
        return home != null && guild != null && coven != null && Find.Storyteller.difficulty.allowViolentQuests;
    }
}

public sealed class QuestPart_GuildTarget : QuestPartActivable
{
    public Pawn target;
    public Site site;
    private bool reachedCamp;

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (target is { Dead: true })
        {
            Complete();
            return;
        }
        if (site?.Map is Map map)
        {
            reachedCamp = true;
            if (target?.MapHeld == map) return;
        }
        if (target == null || site == null || site.Destroyed || reachedCamp)
            Find.SignalManager.SendSignal(new Signal(OutSignalCompleted + ".Escaped"));
    }

    public override void Cleanup()
    {
        QuestPart_DestroyWorldObject.TryRemove(site);
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref target, "target");
        Scribe_References.Look(ref site, "site");
        Scribe_Values.Look(ref reachedCamp, "reachedCamp");
    }
}
