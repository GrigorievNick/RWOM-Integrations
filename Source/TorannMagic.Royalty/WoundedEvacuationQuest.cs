using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace TorannMagic.Royalty;

public class WoundedEvacuationQuest : QuestNode
{
    protected virtual string SponsorDef => "TM_WarriorOrder";
    protected virtual string GuestKind => "TM_OrderRecruit";
    protected virtual bool Available => true;

    protected override bool TestRunInt(Slate slate) => Available && GetSponsor() != null && GetHome(slate) != null;

    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        var sponsor = GetSponsor();
        var map = GetHome(slate);
        if (!Available || sponsor == null || map == null) return;
        slate.Set("map", map);

        var casualty = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named(GuestKind), sponsor,
            PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true));
        QuestGen.AddToGeneratedPawns(casualty);
        PrepareGuest(casualty);

        var quest = QuestGen.quest;
        quest.ReservePawns(new[] { casualty });
        string accepted = slate.Get<string>("inSignal");
        int evacuationWindow = 2 * GenDate.TicksPerDay;
        string casualtyTag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID("orderCasualty");
        QuestUtility.AddQuestTag(casualty, casualtyTag);
        quest.AddPart(new QuestPart_ExtraFaction
        {
            affectedPawns = new List<Pawn> { casualty },
            extraFaction = new ExtraFaction(sponsor, ExtraFactionType.HomeFaction)
        });
        quest.AddPart(new QuestPart_SetAllApparelLocked { inSignal = accepted, pawns = new List<Pawn> { casualty } });
        quest.AddPart(new QuestPart_PawnsArrive
        {
            inSignal = accepted, mapParent = map.Parent,
            pawns = new List<Pawn> { casualty }, joinPlayer = true,
            arrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn
        });
        quest.AddPart(new QuestPart_EvacuationGuest { guest = casualty, sponsor = sponsor, inSignal = accepted });

        var shuttle = QuestGen_Shuttle.GenerateShuttle(owningFaction: sponsor, requiredPawns: new[] { casualty },
            dropEverythingIfUnsatisfied: true, hideControls: false);
        string shuttleTag = QuestGenUtility.HardcodedTargetQuestTagWithQuestID("orderEvacuationShuttle");
        QuestUtility.AddQuestTag(shuttle, shuttleTag);
        var ship = quest.GenerateTransportShip(TransportShipDefOf.Ship_Shuttle, null, shuttle).transportShip;
        quest.AddShipJob_Arrive(ship, map.Parent, startMode: ShipJobStartMode.Instant);
        quest.AddShipJob_WaitTime(ship, evacuationWindow, leaveImmediatelyWhenSatisfied: false);
        quest.AddShipJob_FlyAway(ship);
        quest.SendTransportShipAwayOnCleanup(ship, unsatisfiedDropMode: TransportShipDropMode.All);

        string complete = QuestGenUtility.QuestTagSignal(shuttleTag, "SentSatisfied");
        AddTerms(quest, sponsor, map, casualty, complete);
        quest.End(QuestEndOutcome.Success, inSignal: complete, sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.QuestTagSignal(shuttleTag, "SentUnsatisfied"), sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.QuestTagSignal(shuttleTag, "Destroyed"), sendStandardLetter: true);
        quest.End(QuestEndOutcome.Fail, inSignal: QuestGenUtility.QuestTagSignal(casualtyTag, "Killed"), sendStandardLetter: true);
    }

    protected virtual void PrepareGuest(Pawn guest)
    {
        var leg = guest.health.hediffSet.GetNotMissingParts().FirstOrDefault(record => record.def == BodyPartDefOf.Leg)
            ?? guest.RaceProps.body.corePart;
        var cut = HediffMaker.MakeHediff(HediffDefOf.Cut, guest, leg);
        cut.Severity = 9f;
        guest.health.AddHediff(cut, leg);

        var torso = guest.RaceProps.body.corePart;
        if (torso != null && torso != leg)
        {
            var bruiseDef = DefDatabase<HediffDef>.GetNamedSilentFail("Bruise") ?? HediffDefOf.Cut;
            var bruise = HediffMaker.MakeHediff(bruiseDef, guest, torso);
            bruise.Severity = 8f;
            guest.health.AddHediff(bruise, torso);
        }
        HealthUtility.AdjustSeverity(guest, HediffDefOf.BloodLoss, 0.25f);
        if (guest.playerSettings != null)
        {
            guest.playerSettings.selfTend = false;
        }
    }

    protected virtual void AddTerms(Quest quest, Faction sponsor, Map map, Pawn guest, string success)
        => FactionContractRewards.Add(sponsor, map, success, favor: 6, goodwill: 15,
            new ThingDefCount(ThingDefOf.MedicineIndustrial, 8), new ThingDefCount(ThingDefOf.MealSurvivalPack, 12));

    private Faction GetSponsor() => Find.FactionManager.AllFactionsVisible.FirstOrDefault(f =>
        f.def.defName == SponsorDef && !f.defeated && f.def.HasRoyalTitles && !f.HostileTo(Faction.OfPlayer));

    private static Map GetHome(Slate slate)
    {
        static bool Valid(Map map) => map != null && map.IsPlayerHome && !map.generatorDef.isUnderground && !map.Tile.LayerDef.isSpace;
        var preferred = slate.Get<Map>("map");
        return Valid(preferred) ? preferred : Find.Maps.FirstOrDefault(Valid);
    }
}

public sealed class FoldWitnessEvacuationQuest : WoundedEvacuationQuest
{
    protected override string SponsorDef => "Seers";
    protected override string GuestKind => "SeerDefender";
    protected override bool Available => Find.Storyteller.difficulty.allowViolentQuests && HostileGuild != null;

    private static Faction HostileGuild => Find.FactionManager.AllFactionsVisible.FirstOrDefault(faction =>
        faction.def.defName == "TM_AssassinGuild" && !faction.defeated && faction.HostileTo(Faction.OfPlayer));

    protected override void PrepareGuest(Pawn guest) { }

    protected override void AddTerms(Quest quest, Faction sponsor, Map map, Pawn guest, string success)
    {
        quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = sponsor, minimumTitle = sponsor.def.RoyalTitlesAwardableInSeniorityOrderForReading[2]
        });
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("foldWitness", guest.LabelShort) });
        var raidTimer = quest.Delay(8 * GenDate.TicksPerHour, null);
        var encounter = new QuestPart_Incident { incident = IncidentDefOf.RaidEnemy, inSignal = raidTimer.OutSignalCompleted };
        encounter.SetIncidentParmsAndRemoveTarget(new IncidentParms
        {
            target = map, faction = HostileGuild, points = QuestGen.slate.Get("points", 380f), forced = true,
            raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn, raidStrategy = RaidStrategyDefOf.ImmediateAttack
        });
        quest.AddPart(encounter);
        FactionContractRewards.Add(sponsor, map, success, favor: 8, goodwill: 15,
            new ThingDefCount(ThingDef.Named("TM_CastScroll_Blink"), 2), new ThingDefCount(ThingDef.Named("RawMagicyte"), 45));
    }
}

public sealed class QuestPart_EvacuationGuest : QuestPart
{
    public Pawn guest;
    public Faction sponsor;
    public string inSignal;

    public override void Notify_QuestSignalReceived(Signal signal)
    {
        base.Notify_QuestSignalReceived(signal);
        if (signal.tag != inSignal || guest == null) return;
        Faction playerFaction = Current.Game?.World?.factionManager != null ? Faction.OfPlayerSilentFail : null;
        if (playerFaction != null && guest.Faction != playerFaction)
        {
            guest.SetFaction(playerFaction);
        }
        if (guest.playerSettings != null)
        {
            guest.playerSettings.selfTend = false;
        }
    }

    public override void Cleanup()
    {
        if (guest is { Dead: false, Destroyed: false })
        {
            Faction playerFaction = Current.Game?.World?.factionManager != null ? Faction.OfPlayerSilentFail : null;
            if (playerFaction != null && guest.guest?.HostFaction == playerFaction && guest.guest.GuestStatus == GuestStatus.Guest)
            {
                guest.guest.SetGuestStatus(null);
            }
            Faction returnFaction = sponsor ?? guest.GetExtraHomeFaction();
            if (returnFaction != null && playerFaction != null && guest.Faction == playerFaction)
            {
                FactionAidWithdrawal.Schedule(guest, returnFaction, quest);
            }
        }
        base.Cleanup();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref guest, "guest");
        Scribe_References.Look(ref sponsor, "sponsor");
        Scribe_Values.Look(ref inSignal, "inSignal");
    }
}
