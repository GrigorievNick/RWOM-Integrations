using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace TorannMagic.Royalty;

public sealed class OrderEscortPermit : RoyalTitlePermitWorker
{
    public override IEnumerable<Gizmo> GetCaravanGizmos(Pawn pawn, Faction faction)
    {
        if (!OwnsPermit(pawn, faction) || !FillCaravanAidOption(pawn, faction, out string text, out _, out bool unaffordable))
            yield break;
        var command = new Command_Action
        {
            defaultLabel = def.LabelCap + " (" + pawn.LabelShort + ")",
            defaultDesc = text,
            icon = faction.def.FactionIcon,
            action = () => Request(pawn, faction)
        };
        if (!CanStart(pawn.GetCaravan(), faction))
            command.Disable("TM_Royalty_EscortNeedsRoute".Translate());
        else if (unaffordable)
            command.Disable("CommandCallRoyalAidNotEnoughFavor".Translate());
        yield return command;
    }

    private bool OwnsPermit(Pawn pawn, Faction faction)
        => pawn?.IsFreeColonist == true && faction?.def == def.faction && !faction.defeated &&
            pawn.royalty.HasPermit(def, faction) && pawn.royalty.GetCurrentTitle(faction)?.seniority >= def.minTitle.seniority;

    private static bool CanStart(Caravan caravan, Faction order)
        => caravan is { Spawned: true, IsPlayerControlled: true } && !order.HostileTo(Faction.OfPlayer) &&
            caravan.pather.Moving && caravan.pather.Destination.Valid && caravan.Tile != caravan.pather.Destination &&
            !Find.QuestManager.QuestsListForReading.Any(quest => quest.State == QuestState.Ongoing && quest.PartsListForReading
                .OfType<QuestPart_OrderEscort>().Any(part => part.caller?.GetCaravan() == caravan));

    private void Request(Pawn pawn, Faction order)
    {
        var caravan = pawn.GetCaravan();
        if (!OwnsPermit(pawn, order) || !CanStart(caravan, order) ||
            !FillCaravanAidOption(pawn, order, out _, out bool free, out bool unaffordable) || unaffordable) return;
        var script = DefDatabase<QuestScriptDef>.GetNamed("TM_Royalty_OrderEscort");
        var slate = new Slate();
        slate.Set("caravan", caravan);
        slate.Set("caller", pawn);
        slate.Set("order", order);
        var quest = QuestUtility.GenerateQuestAndMakeAvailable(script, slate);
        var escort = quest?.PartsListForReading.OfType<QuestPart_OrderEscort>().SingleOrDefault();
        if (escort == null || !escort.guards.All(caravan.ContainsPawn))
        {
            quest?.End(QuestEndOutcome.InvalidPreAcceptance);
            return;
        }
        pawn.royalty.GetPermit(def, order).Notify_Used();
        if (!free) pawn.royalty.TryRemoveFavor(order, def.royalAid.favorCost);
        Messages.Message("TM_Royalty_EscortJoined".Translate(), caravan, MessageTypeDefOf.NeutralEvent);
    }
}

public sealed class OrderEscortQuest : QuestNode
{
    protected override bool TestRunInt(Slate slate) => slate.Get<Caravan>("caravan")?.pather.Moving == true &&
        slate.Get<Pawn>("caller") != null && slate.Get<Faction>("order") != null;

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        if (!TestRunInt(slate)) return;
        var caravan = slate.Get<Caravan>("caravan");
        var order = slate.Get<Faction>("order");
        var guards = new List<Pawn>();
        for (int i = 0; i < 2; i++)
        {
            var guard = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("TM_OrderKnight"), order,
                PawnGenerationContext.NonPlayer, caravan.Tile, forceGenerateNewPawn: true, allowAddictions: false,
                biocodeWeaponChance: 1f, biocodeApparelChance: 1f));
            QuestGen.AddToGeneratedPawns(guard);
            guards.Add(guard);
        }
        var quest = QuestGen.quest;
        var signal = slate.Get<string>("inSignal");
        quest.ReservePawns(guards);
        quest.AddPart(new QuestPart_ExtraFaction { affectedPawns = guards, extraFaction = new ExtraFaction(order, ExtraFactionType.HomeFaction) });
        quest.AddPart(new QuestPart_SetAllApparelLocked { inSignal = signal, pawns = guards });
        quest.AddPart(new QuestPart_GiveToCaravan { inSignal = signal, caravan = caravan, Things = guards });
        var escort = new QuestPart_OrderEscort
        {
            inSignalEnable = signal, caller = slate.Get<Pawn>("caller"), order = order,
            guards = new List<Pawn>(guards), destination = caravan.pather.Destination
        };
        quest.AddPart(escort);
        quest.End(QuestEndOutcome.Success, inSignal: escort.OutSignalCompleted, sendStandardLetter: false);
    }
}

public sealed class QuestPart_OrderEscort : QuestPartActivable
{
    public Pawn caller;
    public Faction order;
    public List<Pawn> guards;
    public PlanetTile destination;
    private const int Duration = GenDate.TicksPerDay * 7;

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        int now = Find.TickManager.TicksGame;
        if (now % 60 != 0) return;
        var route = caller?.GetCaravan();
        var map = caller?.MapHeld;
        if (caller is not { Dead: false, Destroyed: false } || order == null || order.defeated ||
            order.HostileTo(Faction.OfPlayer) || now - enableTick >= Duration ||
            route?.Tile == destination || map?.Tile == destination || map?.IsPlayerHome == true ||
            (route == null && map == null) || (route?.pather.Moving == true && route.pather.Destination != destination))
        {
            Complete();
            return;
        }

        for (int i = guards.Count - 1; i >= 0; i--)
        {
            var guard = guards[i];
            if (guard != null && !guard.Dead && (route != null ? guard.GetCaravan() == route : guard.MapHeld == map))
                continue;
            FactionAidWithdrawal.Schedule(guard, order, quest);
            guards.RemoveAt(i);
        }
        if (guards.Count == 0) Complete();
    }

    public override void Cleanup()
    {
        foreach (var guard in guards) FactionAidWithdrawal.Schedule(guard, order, quest);
        if (guards.Count > 0) Messages.Message("TM_Royalty_EscortDeparted".Translate(), MessageTypeDefOf.NeutralEvent);
        guards.Clear();
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref caller, "caller");
        Scribe_References.Look(ref order, "order");
        Scribe_Collections.Look(ref guards, "guards", LookMode.Reference);
        guards ??= new List<Pawn>();
        Scribe_Values.Look(ref destination, "destination");
    }
}
