using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TorannMagic.Royalty;

public sealed class GuildExtractionPermit : RoyalTitlePermitWorker
{
    public override IEnumerable<FloatMenuOption> GetRoyalAidOptions(Map map, Pawn pawn, Faction faction)
    {
        if (!OwnsPermit(pawn, faction)) yield break;
        string label = def.LabelCap + ": ";
        if (!CanExtract(pawn, faction, map))
        {
            yield return new FloatMenuOption(label + "TM_Royalty_ExtractionNoContract".Translate(), null);
            yield break;
        }

        Action request = FillAidOption(pawn, faction, ref label, out _) ? () => Request(pawn, faction, map) : null;
        yield return new FloatMenuOption(label, request, faction.def.FactionIcon, faction.Color);
    }

    private bool OwnsPermit(Pawn pawn, Faction faction)
        => pawn?.IsFreeColonist == true && faction?.def == def.faction && !faction.defeated &&
            pawn.royalty?.HasPermit(def, faction) == true &&
            pawn.royalty.GetCurrentTitle(faction)?.seniority >= def.minTitle.seniority;

    private static bool CanExtract(Pawn caller, Faction guild, Map map)
        => caller.Spawned && !caller.Downed && caller.Map == map && !map.generatorDef.isUnderground &&
            !map.Tile.LayerDef.isSpace &&
            GuildIntelligencePermit.ActiveTargets(guild).Any(target => target.Site == map.Parent);

    private void Request(Pawn caller, Faction guild, Map map)
    {
        string label = string.Empty;
        if (!OwnsPermit(caller, guild) || !CanExtract(caller, guild, map) ||
            !FillAidOption(caller, guild, ref label, out bool free)) return;
        var shuttleDef = ThingDef.Named("TM_Royalty_GuildShuttle");
        var cell = GenRadial.RadialCellsAround(caller.Position, 25f, true)
            .Where(candidate => candidate.InBounds(map) && !candidate.Fogged(map) &&
                RoyalTitlePermitWorker_CallShuttle.ShuttleCanLandHere(candidate, map, shuttleDef).Accepted)
            .FirstOrFallback(IntVec3.Invalid);
        if (!cell.IsValid)
        {
            Messages.Message("TM_Royalty_ExtractionNoLanding".Translate(), caller, MessageTypeDefOf.RejectInput);
            return;
        }

        var shuttle = ThingMaker.MakeThing(shuttleDef);
        var controls = shuttle.TryGetComp<CompShuttle>();
        controls.permitShuttle = true;
        controls.acceptChildren = true;
        var ship = TransportShipMaker.MakeTransportShip(TransportShipDefOf.Ship_Shuttle, null, shuttle);
        ship.ArriveAt(cell, map.Parent);
        ship.AddJobs(ShipJobDefOf.WaitForever, ShipJobDefOf.Unload_Destination, ShipJobDefOf.FlyAway);
        caller.royalty.GetPermit(def, guild).Notify_Used();
        if (!free) caller.royalty.TryRemoveFavor(guild, def.royalAid.favorCost);
        Messages.Message("TM_Royalty_ExtractionDispatched".Translate(), new TargetInfo(cell, map), MessageTypeDefOf.NeutralEvent);
    }
}
