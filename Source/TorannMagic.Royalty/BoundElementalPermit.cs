using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.Royalty;

public sealed class BoundElementalPermit : RoyalTitlePermitWorker
{
    private const int DurationTicks = GenDate.TicksPerDay / 2;

    public override IEnumerable<FloatMenuOption> GetRoyalAidOptions(Map map, Pawn pawn, Faction faction)
    {
        if (!OwnsPermit(pawn, faction)) yield break;
        string label = def.LabelCap + ": ";
        if (!CanSummon(pawn, map))
        {
            yield return new FloatMenuOption(label + "CommandCallRoyalAidMapUnreachable".Translate(faction.Named("FACTION")), null);
            yield break;
        }

        Action summon = FillAidOption(pawn, faction, ref label, out _) ? () => Summon(pawn, faction, map) : null;
        yield return new FloatMenuOption(label, summon, faction.def.FactionIcon, faction.Color);
    }

    private bool OwnsPermit(Pawn pawn, Faction faction)
        => pawn?.IsFreeColonist == true && faction?.def == def.faction && !faction.defeated &&
            pawn.royalty?.HasPermit(def, faction) == true &&
            pawn.royalty.GetCurrentTitle(faction)?.seniority >= def.minTitle.seniority;

    private static bool CanSummon(Pawn pawn, Map map) => pawn.Spawned && !pawn.Downed && pawn.Map == map;

    private void Summon(Pawn caller, Faction faction, Map map)
    {
        string label = string.Empty;
        if (!OwnsPermit(caller, faction) || !CanSummon(caller, map) || !FillAidOption(caller, faction, ref label, out bool free))
            return;
        if (!CellFinder.TryFindRandomCellNear(caller.Position, map, 4, cell =>
                cell.Standable(map) && !cell.Fogged(map) && cell.GetFirstPawn(map) == null, out var spot))
        {
            Messages.Message("TM_Royalty_ElementalNoRoom".Translate(), caller, MessageTypeDefOf.RejectInput);
            return;
        }

        var elemental = (TMPawnSummoned)PawnGenerator.GeneratePawn(def.royalAid.pawnKindDef, caller.Faction);
        elemental.validSummoning = true;
        elemental.Spawner = caller;
        elemental.Temporary = true;
        elemental.TicksToDestroy = DurationTicks;
        GenSpawn.Spawn(elemental, spot, map);
        if (elemental.playerSettings != null)
        {
            elemental.playerSettings.hostilityResponse = HostilityResponseMode.Attack;
            elemental.playerSettings.medCare = MedicalCareCategory.NoCare;
        }
        FleckMaker.ThrowSmoke(spot.ToVector3(), map, 2f);
        FleckMaker.ThrowMicroSparks(spot.ToVector3(), map);
        caller.royalty.GetPermit(def, faction).Notify_Used();
        if (!free) caller.royalty.TryRemoveFavor(faction, def.royalAid.favorCost);
        Messages.Message("TM_Royalty_ElementalArrived".Translate(), elemental, MessageTypeDefOf.NeutralEvent);
    }
}
