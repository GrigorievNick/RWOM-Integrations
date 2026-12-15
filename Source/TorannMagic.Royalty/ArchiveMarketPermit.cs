using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.Royalty;

public sealed class ArchiveMarketPermit : RoyalTitlePermitWorker
{
    public override IEnumerable<FloatMenuOption> GetRoyalAidOptions(Map map, Pawn pawn, Faction faction)
    {
        if (!ArchiveTradeShip.CanNegotiate(pawn, faction, def)) yield break;
        string label = def.LabelCap + ": ";
        if (map == null || !map.IsPlayerHome || map.generatorDef.isUnderground || pawn.Map != map)
        {
            yield return new FloatMenuOption(label + "CommandCallRoyalAidMapUnreachable".Translate(faction.Named("FACTION")), null);
            yield break;
        }

        var existing = ShipOn(map, faction);
        if (existing != null)
        {
            yield return new FloatMenuOption(label + "TM_Royalty_ArchiveMarketOpen".Translate(), () => existing.TryOpenComms(pawn));
            yield break;
        }
        Action request = FillAidOption(pawn, faction, ref label, out _) ? () => OpenMarket(map, pawn, faction) : null;
        yield return new FloatMenuOption(label, request, faction.def.FactionIcon, faction.Color);
    }

    private static ArchiveTradeShip ShipOn(Map map, Faction faction)
        => map.passingShipManager.passingShips.OfType<ArchiveTradeShip>().FirstOrDefault(ship => ship.Faction == faction && ship.CanTradeNow);

    private void OpenMarket(Map map, Pawn negotiator, Faction faction)
    {
        if (!ArchiveTradeShip.CanNegotiate(negotiator, faction, def) || negotiator.Map != map ||
            !map.IsPlayerHome || map.generatorDef.isUnderground) return;
        if (ShipOn(map, faction) is ArchiveTradeShip existing)
        {
            existing.TryOpenComms(negotiator);
            return;
        }

        string label = string.Empty;
        if (!FillAidOption(negotiator, faction, ref label, out bool free)) return;
        var stock = DefDatabase<TraderKindDef>.GetNamed("TM_Royalty_ArchiveMarket");
        var ship = new ArchiveTradeShip(stock, faction);
        map.passingShipManager.AddShip(ship);
        ship.GenerateThings();
        negotiator.royalty.GetPermit(def, faction).Notify_Used();
        if (!free) negotiator.royalty.TryRemoveFavor(faction, def.royalAid.favorCost);
        ship.TryOpenComms(negotiator);
    }
}

public sealed class ArchiveTradeShip : TradeShip
{
    public const string ArchivePermitDefName = "TM_Permit_ArcaneFold_ArchiveMarket";

    public ArchiveTradeShip() { }
    internal ArchiveTradeShip(TraderKindDef stock, Faction sponsor) : base(stock, sponsor) { }

    internal RoyalTitlePermitDef RequiredPermit =>
        def?.permitRequiredForTrading ?? DefDatabase<RoyalTitlePermitDef>.GetNamedSilentFail(ArchivePermitDefName);

    internal static bool CanNegotiate(Pawn pawn, Faction faction, RoyalTitlePermitDef permit)
        => permit != null && pawn?.IsFreeColonist == true && faction?.def == permit.faction &&
            !faction.defeated && !faction.HostileTo(Faction.OfPlayer) &&
            pawn.royalty?.HasPermit(permit, faction) == true &&
            (permit.minTitle == null || pawn.royalty.GetCurrentTitle(faction)?.seniority >= permit.minTitle.seniority);

    private static string RestrictedMessage()
        => LanguageDatabase.activeLanguage != null && "TM_Royalty_ArchiveMarketRestricted".CanTranslate()
            ? "TM_Royalty_ArchiveMarketRestricted".Translate().ToString()
            : "Only a colonist with the Fold's archive privilege can use this market.";

    protected override AcceptanceReport CanCommunicateWith(Pawn negotiator)
    {
        AcceptanceReport baseReport = base.CanCommunicateWith(negotiator);
        if (!baseReport.Accepted)
            return baseReport;
        if (!CanNegotiate(negotiator, Faction, RequiredPermit))
            return new AcceptanceReport(RestrictedMessage());
        return AcceptanceReport.WasAccepted;
    }

    public override void TryOpenComms(Pawn negotiator)
    {
        if (!CanNegotiate(negotiator, Faction, RequiredPermit))
        {
            Messages.Message(RestrictedMessage(), negotiator, MessageTypeDefOf.RejectInput);
            return;
        }
        base.TryOpenComms(negotiator);
    }
}
