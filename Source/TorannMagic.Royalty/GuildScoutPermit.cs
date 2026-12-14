using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace TorannMagic.Royalty;

public sealed class GuildScoutPermit : ContractSpecialistPermit
{
    protected override string QuestScript => "TM_Royalty_GuildFieldScout";
}

public sealed class CovenRitualistPermit : ContractSpecialistPermit
{
    protected override string QuestScript => "TM_Royalty_CovenFieldRitualist";
}

public sealed class GuildOperationSquadPermit : ContractSpecialistPermit
{
    protected override string QuestScript => "TM_Royalty_GuildOperationSquad";
}

public abstract class ContractSpecialistPermit : RoyalTitlePermitWorker
{
    protected abstract string QuestScript { get; }

    public override IEnumerable<FloatMenuOption> GetRoyalAidOptions(Map map, Pawn pawn, Faction faction)
    {
        if (!OwnsPermit(pawn, faction)) yield break;
        string label = def.LabelCap + ": ";
        var contract = ContractAt(pawn, faction, map);
        if (contract == null)
        {
            yield return new FloatMenuOption(label + "TM_Royalty_FieldSpecialistNoContract".Translate(), null);
            yield break;
        }

        Action request = FillAidOption(pawn, faction, ref label, out _) ? () => CallScout(pawn, faction, map) : null;
        yield return new FloatMenuOption(label, request, faction.def.FactionIcon, faction.Color);
    }

    private bool OwnsPermit(Pawn pawn, Faction faction)
        => pawn?.IsFreeColonist == true && faction?.def == def.faction && !faction.defeated &&
            pawn.royalty?.HasPermit(def, faction) == true &&
            pawn.royalty.GetCurrentTitle(faction)?.seniority >= def.minTitle.seniority;

    private static Quest ContractAt(Pawn pawn, Faction guild, Map map)
    {
        if (!pawn.Spawned || pawn.Downed || pawn.Map != map || map.Parent is not Site site) return null;
        if (Find.QuestManager.QuestsListForReading.Any(quest => quest.State == QuestState.Ongoing &&
                quest.PartsListForReading.OfType<QuestPart_GuildFieldScout>().Any(part => part.site == site)))
            return null;
        return GuildIntelligencePermit.ActiveTargets(guild).FirstOrDefault(target => target.Site == site).Quest;
    }

    private void CallScout(Pawn caller, Faction guild, Map map)
    {
        string label = string.Empty;
        if (!OwnsPermit(caller, guild) || ContractAt(caller, guild, map) is not Quest contract ||
            !FillAidOption(caller, guild, ref label, out bool free)) return;

        var slate = new Slate();
        slate.Set("map", map);
        slate.Set("guild", guild);
        slate.Set("contract", contract);
        slate.Set("caller", caller);
        var script = DefDatabase<QuestScriptDef>.GetNamed(QuestScript);
        var quest = QuestUtility.GenerateQuestAndMakeAvailable(script, slate);
        var aid = quest?.PartsListForReading.OfType<QuestPart_GuildFieldScout>().SingleOrDefault();
        if (aid?.scout?.Spawned != true || !aid.additionalCrew.All(member => member.Spawned))
        {
            quest?.End(QuestEndOutcome.InvalidPreAcceptance);
            return;
        }

        caller.royalty.GetPermit(def, guild).Notify_Used();
        if (!free) caller.royalty.TryRemoveFavor(guild, def.royalAid.favorCost);
    }
}

public sealed class GuildFieldScoutQuest : QuestNode
{
    public PawnKindDef pawnKind;
    public List<PawnKindDef> additionalKinds = new();
    public string arrivalLabelKey = "TM_Royalty_ScoutArrivedTitle";
    public string arrivalTextKey = "TM_Royalty_ScoutArrivedText";
    public string withdrawKey = "TM_Royalty_ScoutWithdrew";

    protected override bool TestRunInt(Slate slate) => slate.Get<Map>("map")?.Parent is Site &&
        slate.Get<Faction>("guild") != null && slate.Get<Quest>("contract")?.State == QuestState.Ongoing;

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TestRunInt(slate)) return;
        var map = slate.Get<Map>("map");
        var guild = slate.Get<Faction>("guild");
        var scout = Generate(pawnKind ?? PawnKindDef.Named("TM_GuildStalker"));
        var additionalCrew = additionalKinds.Select(Generate).ToList();
        var crew = additionalCrew.Prepend(scout).ToList();
        foreach (var member in crew) QuestGen.AddToGeneratedPawns(member);
        var quest = QuestGen.quest;
        quest.ReservePawns(crew);
        var signal = slate.Get<string>("inSignal");
        quest.AddPart(new QuestPart_ExtraFaction
        {
            affectedPawns = crew, extraFaction = new ExtraFaction(guild, ExtraFactionType.HomeFaction)
        });
        quest.AddPart(new QuestPart_SetAllApparelLocked { inSignal = signal, pawns = crew });
        quest.AddPart(new QuestPart_PawnsArrive
        {
            inSignal = signal,
            mapParent = map.Parent,
            pawns = crew,
            joinPlayer = true,
            arrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn,
            spawnNear = slate.Get<Pawn>("caller").Position,
            customLetterDef = LetterDefOf.NeutralEvent,
            customLetterLabel = arrivalLabelKey.Translate(),
            customLetterText = arrivalTextKey.Translate()
        });
        var lease = new QuestPart_GuildFieldScout
        {
            inSignalEnable = signal, site = (Site)map.Parent, scout = scout,
            guild = guild, contract = slate.Get<Quest>("contract"), withdrawKey = withdrawKey, additionalCrew = additionalCrew
        };
        quest.AddPart(lease);
        quest.End(QuestEndOutcome.Success, inSignal: lease.OutSignalCompleted, sendStandardLetter: false);

        Pawn Generate(PawnKindDef kind) => PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, guild,
            PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true, allowAddictions: false,
            biocodeWeaponChance: 1f, biocodeApparelChance: 1f));
    }
}

public sealed class QuestPart_GuildFieldScout : QuestPartActivable
{
    public Site site;
    public Pawn scout;
    public List<Pawn> additionalCrew = new();
    public Faction guild;
    public Quest contract;
    public string withdrawKey = "TM_Royalty_ScoutWithdrew";
    private int withdrawAt;

    protected override void Enable(SignalArgs args)
    {
        base.Enable(args);
        withdrawAt = Find.TickManager.TicksGame + GenDate.TicksPerDay;
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % 60 != 0) return;
        if (Find.TickManager.TicksGame >= withdrawAt || contract?.State != QuestState.Ongoing || site?.Map == null)
        {
            Complete();
            return;
        }

        var active = additionalCrew.Prepend(scout).Where(member => member is { Dead: false, Destroyed: false });
        if (!active.Any() || active.Any(member => member.MapHeld != site.Map)) Complete();
    }

    public override void Cleanup()
    {
        string message = withdrawKey;
        foreach (var member in additionalCrew.Prepend(scout).Where(member => member is { Dead: false, Destroyed: false } && member.Faction == Faction.OfPlayer))
        {
            FactionAidWithdrawal.Schedule(member, guild, quest, message);
            message = null;
        }
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref scout, "scout");
        Scribe_Collections.Look(ref additionalCrew, "additionalCrew", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) additionalCrew ??= new();
        Scribe_References.Look(ref guild, "guild");
        Scribe_References.Look(ref contract, "contract");
        Scribe_Values.Look(ref withdrawAt, "withdrawAt");
        Scribe_Values.Look(ref withdrawKey, "withdrawKey", "TM_Royalty_ScoutWithdrew");
    }
}

public sealed class FactionAidWithdrawal : GameComponent
{
    private List<Pending> pending = new();

    public FactionAidWithdrawal(Game game) { }

    internal static void Schedule(Pawn helper, Faction sponsor, Quest quest, string message = null)
    {
        if (helper is not { Dead: false, Destroyed: false } || helper.Faction != Faction.OfPlayer) return;
        Current.Game.GetComponent<FactionAidWithdrawal>().pending.Add(new Pending
        {
            helper = helper, sponsor = sponsor, quest = quest, message = message
        });
    }

    public override void GameComponentTick()
    {
        // QuestManagerTick leaves null slots while moving ended quests to history.
        // Changing faction must wait until its active quest list is compacted.
        if (pending.Count == 0) return;
        var batch = pending;
        pending = new List<Pending>();
        foreach (var entry in batch)
            if (Return(entry.helper, entry.sponsor, entry.quest) && entry.message != null)
                Messages.Message(entry.message.Translate(), MessageTypeDefOf.NeutralEvent);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref pending, "rwomFactionAidWithdrawals", LookMode.Deep);
        pending ??= new List<Pending>();
    }

    private static bool Return(Pawn helper, Faction sponsor, Quest quest)
    {
        if (helper is not { Dead: false, Destroyed: false } || helper.Faction != Faction.OfPlayer)
            return false;
        if (helper.Spawned)
        {
            helper.inventory?.DropAllNearPawn(helper.Position);
            if (helper.carryTracker?.CarriedThing != null)
                helper.carryTracker.TryDropCarriedThing(helper.Position, ThingPlaceMode.Near, out _);
            helper.DeSpawn();
        }
        LeaveQuestPartUtility.MakePawnLeave(helper, quest);
        helper.holdingOwner?.Remove(helper);
        if (helper.Faction != sponsor) helper.SetFaction(sponsor);
        if (!Find.WorldPawns.Contains(helper)) Find.WorldPawns.PassToWorld(helper);
        return true;
    }

    private sealed class Pending : IExposable
    {
        public Pending() { }

        public Pawn helper;
        public Faction sponsor;
        public Quest quest;
        public string message;

        public void ExposeData()
        {
            Scribe_References.Look(ref helper, "helper");
            Scribe_References.Look(ref sponsor, "sponsor");
            Scribe_References.Look(ref quest, "quest");
            Scribe_Values.Look(ref message, "message");
        }
    }
}
