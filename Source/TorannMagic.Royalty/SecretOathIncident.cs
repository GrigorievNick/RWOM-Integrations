using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TorannMagic.Royalty;

public sealed class SecretOathIncident : IncidentWorker
{
    private const float AmbushChance = 0.10f;

    protected override bool CanFireNowSub(IncidentParms parms)
        => base.CanFireNowSub(parms) && parms.target is Map map && map.IsPlayerHome && !map.Tile.LayerDef.isSpace
            && !map.generatorDef.isUnderground && Sponsors().Any();

    protected override bool TryExecuteWorker(IncidentParms parms)
    {
        if (!CanFireNowSub(parms) || !Sponsors().TryRandomElement(out var sponsor)) return false;
        var map = (Map)parms.target;
        if (!TileFinder.TryFindNewSiteTile(out var tile, map.Tile, minDist: 3, maxDist: 12,
                validator: CaravanIncidentUtility.CanFireIncidentWhichWantsToGenerateMapAt)) return false;

        Faction rival = null;
        if (Rand.Chance(AmbushChance))
            Find.FactionManager.AllFactionsVisible.Where(f => !f.IsPlayer && f != sponsor && !f.defeated &&
                f.def.canStageAttacks && f.HostileTo(sponsor) && f.def.pawnGroupMakers?.Any(g => g.kindDef == PawnGroupKindDefOf.Combat) == true)
                .TryRandomElement(out rival);

        var meeting = (SecretOathMeeting)WorldObjectMaker.MakeWorldObject(
            DefDatabase<WorldObjectDef>.GetNamed("TM_Royalty_SecretOathMeeting"));
        meeting.Tile = tile;
        meeting.Initialize(sponsor, rival, parms.points);
        Find.WorldObjects.Add(meeting);
        Find.LetterStack.ReceiveLetter("TM_Royalty_OathInvitationTitle".Translate(),
            "TM_Royalty_OathInvitationDesc".Translate(sponsor.Named("FACTION")), LetterDefOf.NeutralEvent, meeting, sponsor);
        return true;
    }

    private static IEnumerable<Faction> Sponsors()
    {
        var colonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists;
        var meetings = Find.WorldObjects.AllWorldObjects.OfType<SecretOathMeeting>();
        return Find.FactionManager.AllFactionsVisible.Where(f =>
            (f.def.defName == "TM_DarkCoven" || f.def.defName == "TM_AssassinGuild") && !f.defeated && f.def.HasRoyalTitles &&
            !meetings.Any(m => m.Sponsor == f) && colonists.Any(pawn => SecretOathMeeting.CanSwear(pawn, f)));
    }
}
