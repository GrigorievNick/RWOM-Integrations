using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace TorannMagic.Royalty;

public sealed class SecretOathMeeting : WorldObject
{
    internal Faction Sponsor => Faction;
    private Faction attackerFaction;
    private Caravan arrivedCaravan;
    private MapParent encounter;
    private Pawn envoy;
    private List<Pawn> attackers;
    private SecretOathLetter choice;
    private int expiresAt;
    private float threat;

    internal void Initialize(Faction sponsor, Faction rival, float threatPoints)
    {
        SetFaction(sponsor);
        attackerFaction = rival;
        threat = System.Math.Max(125f, threatPoints * .65f);
        expiresAt = Find.TickManager.TicksGame + GenDate.TicksPerDay * 6;
    }

    internal static bool CanSwear(Pawn pawn, Faction sponsor)
        => sponsor != null && !sponsor.defeated && pawn.IsFreeColonist && !pawn.Dead && !pawn.Downed &&
            pawn.royalty != null && pawn.royalty.GetCurrentTitle(sponsor) == null;

    internal FloatMenuAcceptanceReport CanVisit(Caravan caravan)
        => Spawned && encounter == null && arrivedCaravan == null && caravan != null &&
            caravan.PawnsListForReading.Any(p => CanSwear(p, Sponsor));

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan)
    {
        foreach (var option in base.GetFloatMenuOptions(caravan)) yield return option;
        foreach (var option in CaravanArrivalActionUtility.GetFloatMenuOptions(() => CanVisit(caravan),
            () => new VisitSecretOath(this), "TM_Royalty_OathVisit".Translate(), caravan, Tile, this)) yield return option;
    }

    internal void Arrive(Caravan caravan)
    {
        if (caravan.Tile != Tile || !CanVisit(caravan)) return;
        arrivedCaravan = caravan;
        if (attackerFaction == null || attackerFaction.defeated)
        {
            OfferChoice(caravan);
            return;
        }

        LongEventHandler.QueueLongEvent(() => OpenAmbush(caravan), "GeneratingMapForNewEncounter", false, null);
    }

    private void OpenAmbush(Caravan caravan)
    {
        var parms = new IncidentParms { target = caravan, faction = attackerFaction, points = threat };
        attackers = PawnGroupMakerUtility.GeneratePawns(IncidentParmsUtility.GetDefaultPawnGroupMakerParms(
            PawnGroupKindDefOf.Combat, parms, ensureCanGenerateAtLeastOnePawn: true)).ToList();
        if (attackers.Count == 0)
        {
            OfferChoice(caravan);
            return;
        }

        var map = CaravanIncidentUtility.SetupCaravanAttackMap(caravan, attackers, sendLetterIfRelatedPawns: false);
        encounter = map.Parent;
        arrivedCaravan = null;
        envoy = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Villager, null,
            PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true));
        var anchor = map.mapPawns.FreeColonistsSpawned.FirstOrDefault()?.Position ?? map.Center;
        GenSpawn.Spawn(envoy, CellFinder.RandomSpawnCellForPawnNear(anchor, map), map);
        LordMaker.MakeNewLord(attackerFaction, new LordJob_EnvoyAmbush(envoy), map, attackers);
        Find.TickManager.Notify_GeneratedPotentiallyHostileMap();
        Find.LetterStack.ReceiveLetter("TM_Royalty_OathAmbushTitle".Translate(),
            "TM_Royalty_OathAmbushDesc".Translate(attackerFaction.Named("RIVAL")), LetterDefOf.ThreatBig, envoy, attackerFaction);
    }

    protected override void TickInterval(int delta)
    {
        base.TickInterval(delta);
        if (!Spawned) return;
        if (encounter != null)
        {
            if (!encounter.HasMap || envoy == null || envoy.Dead || envoy.Destroyed || !envoy.Spawned || envoy.IsPrisoner ||
                !Candidates().Any())
            {
                Fail();
                return;
            }
            if (choice == null && !AttackInProgress()) OfferChoice(envoy);
        }
        else if ((arrivedCaravan != null && (!arrivedCaravan.Spawned || arrivedCaravan.Tile != Tile)) ||
            Find.TickManager.TicksGame >= expiresAt) Fail();
    }

    private bool AttackInProgress() => attackers?.Any(p => p != null && p.Spawned && !p.Dead && !p.Downed && !p.IsPrisoner) == true;

    internal IEnumerable<Pawn> Candidates()
    {
        if (!Spawned) return Enumerable.Empty<Pawn>();
        IEnumerable<Pawn> group = encounter?.Map?.mapPawns.FreeColonistsSpawned;
        if (group == null && arrivedCaravan?.Spawned == true && arrivedCaravan.Tile == Tile)
            group = arrivedCaravan.PawnsListForReading;
        return (group ?? Enumerable.Empty<Pawn>()).Where(p => CanSwear(p, Sponsor));
    }

    private void OfferChoice(LookTargets target)
    {
        var def = DefDatabase<LetterDef>.GetNamed("TM_Royalty_SecretOathChoice");
        choice = (SecretOathLetter)LetterMaker.MakeLetter("TM_Royalty_OathChoiceTitle".Translate(),
            "TM_Royalty_OathChoiceDesc".Translate(Sponsor.Named("FACTION")), def, target, Sponsor);
        choice.Meeting = this;
        Find.LetterStack.ReceiveLetter(choice);
    }

    internal void Accept(Pawn candidate)
    {
        if (AttackInProgress() || !Candidates().Contains(candidate) ||
            (encounter != null && (envoy?.Spawned != true || envoy.Dead || envoy.IsPrisoner))) return;
        var firstTitle = Sponsor.def.RoyalTitlesAwardableInSeniorityOrderForReading.FirstOrDefault();
        if (firstTitle == null) return;
        candidate.royalty.SetTitle(Sponsor, firstTitle, grantRewards: true, sendLetter: true);
        if (candidate.royalty.GetCurrentTitle(Sponsor) == firstTitle) Destroy();
    }

    internal void Fail()
    {
        if (!Spawned) return;
        Messages.Message("TM_Royalty_OathFailed".Translate(), MessageTypeDefOf.NeutralEvent);
        Destroy();
    }

    public override void Destroy()
    {
        if (choice != null) Find.LetterStack.RemoveLetter(choice);
        if (attackers != null)
            foreach (var lord in attackers.Where(p => p?.Spawned == true).Select(p => p.GetLord()).Where(lord => lord != null).Distinct())
                lord.ReceiveMemo(LordJob_EnvoyAmbush.EndMemo);
        if (envoy?.Spawned == true && !envoy.IsPrisoner && !envoy.IsColonist && !AttackInProgress())
        {
            envoy.DeSpawn();
            Find.WorldPawns.PassToWorld(envoy);
        }
        base.Destroy();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref attackerFaction, "attackerFaction");
        Scribe_References.Look(ref arrivedCaravan, "arrivedCaravan");
        Scribe_References.Look(ref encounter, "encounter");
        Scribe_References.Look(ref envoy, "envoy");
        Scribe_References.Look(ref choice, "choice");
        Scribe_Collections.Look(ref attackers, "attackers", LookMode.Reference);
        Scribe_Values.Look(ref expiresAt, "expiresAt");
        Scribe_Values.Look(ref threat, "threat");
    }
}

public sealed class VisitSecretOath : CaravanArrivalAction
{
    private SecretOathMeeting meeting;
    public VisitSecretOath() { }
    internal VisitSecretOath(SecretOathMeeting destination) => meeting = destination;
    public override string Label => "TM_Royalty_OathVisit".Translate();
    public override string ReportString => Label;
    public override void Arrived(Caravan caravan) => meeting?.Arrive(caravan);
    public override FloatMenuAcceptanceReport StillValid(Caravan caravan, PlanetTile destinationTile)
    {
        var valid = base.StillValid(caravan, destinationTile);
        if (!valid) return valid;
        if (meeting == null || meeting.Tile != destinationTile) return false;
        return meeting.CanVisit(caravan);
    }
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref meeting, "meeting");
    }
}

public sealed class SecretOathLetter : ChoiceLetter
{
    internal SecretOathMeeting Meeting;
    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            if (Meeting?.Spawned != true)
            {
                yield return Option_Close;
                yield break;
            }
            foreach (var pawn in Meeting.Candidates())
                yield return new DiaOption("TM_Royalty_OathSwear".Translate(pawn.Named("PAWN")))
                {
                    action = () => Meeting.Accept(pawn), resolveTree = true
                };
            yield return new DiaOption("TM_Royalty_OathDecline".Translate()) { action = Meeting.Fail, resolveTree = true };
            yield return Option_Postpone;
        }
    }
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref Meeting, "meeting");
    }
}
