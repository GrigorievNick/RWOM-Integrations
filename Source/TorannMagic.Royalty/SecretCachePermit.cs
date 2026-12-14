using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.Royalty;

public sealed class SecretCachePermit : FactionDeliveryPermit
{
    protected override bool AllowHostileDelivery => true;
}

public sealed class PermitDeliveryChoices : DefModExtension
{
    public List<ThingDef> items;
}

public class FactionDeliveryPermit : RoyalTitlePermitWorker
{
    protected virtual bool AllowHostileDelivery => false;

    public override IEnumerable<FloatMenuOption> GetRoyalAidOptions(Map map, Pawn pawn, Faction faction)
    {
        string label = def.LabelCap + ": ";
        if (!OwnsPermit(pawn, faction)) yield break;
        if (!AllowHostileDelivery && faction.HostileTo(Faction.OfPlayer))
        {
            yield return new FloatMenuOption(label + "CommandCallRoyalAidFactionHostile".Translate(faction.Named("FACTION")), null);
            yield break;
        }
        if (!CanReceiveCache(pawn, map))
        {
            yield return new FloatMenuOption(label + "CommandCallRoyalAidMapUnreachable".Translate(faction.Named("FACTION")), null);
            yield break;
        }

        Action request = FillAidOption(pawn, faction, ref label, out _) ? () => RequestDelivery(pawn, faction, map) : null;
        yield return new FloatMenuOption(label, request, faction.def.FactionIcon, faction.Color);
    }

    private bool OwnsPermit(Pawn pawn, Faction faction)
        => faction != null && faction.def == def.faction && !faction.defeated &&
            pawn?.royalty?.HasPermit(def, faction) == true &&
            pawn.royalty.GetCurrentTitle(faction)?.seniority >= def.minTitle.seniority;

    private static bool CanReceiveCache(Pawn pawn, Map map)
        => pawn.Spawned && pawn.Map == map && !map.generatorDef.isUnderground;

    private void RequestDelivery(Pawn pawn, Faction faction, Map map)
    {
        var choices = def.GetModExtension<PermitDeliveryChoices>()?.items;
        if (choices == null)
        {
            Deliver(pawn, faction, map, def.royalAid.itemsToDrop);
            return;
        }

        var options = new List<FloatMenuOption>(choices.Count);
        foreach (var item in choices)
            options.Add(new FloatMenuOption(item.LabelCap, () => Deliver(pawn, faction, map,
                new[] { new ThingDefCountClass(item, 1) })));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void Deliver(Pawn pawn, Faction faction, Map map, IReadOnlyList<ThingDefCountClass> items)
    {
        string label = string.Empty;
        if (!OwnsPermit(pawn, faction) || !CanReceiveCache(pawn, map) ||
            (!AllowHostileDelivery && faction.HostileTo(Faction.OfPlayer)) ||
            !FillAidOption(pawn, faction, ref label, out bool free))
            return;

        if (!DropCellFinder.TryFindDropSpotNear(pawn.Position, map, out IntVec3 cell, allowFogged: false,
                canRoofPunch: false, allowIndoors: false))
        {
            Messages.Message("TM_Royalty_CacheNoLandingSpot".Translate(), pawn, MessageTypeDefOf.RejectInput);
            return;
        }

        var cache = new ActiveTransporterInfo();
        foreach (ThingDefCountClass entry in items)
        {
            var itemDef = entry.thingDef;
            Thing item = ThingMaker.MakeThing(itemDef, itemDef.MadeFromStuff ? GenStuff.DefaultStuffFor(itemDef) : null);
            item.stackCount = entry.count;
            cache.innerContainer.TryAdd(item);
        }

        DropPodUtility.MakeDropPodAt(cell, map, cache);
        pawn.royalty.GetPermit(def, faction).Notify_Used();
        if (!free)
            pawn.royalty.TryRemoveFavor(faction, def.royalAid.favorCost);
        Messages.Message("MessagePermitTransportDrop".Translate(faction.Named("FACTION")),
            new LookTargets(cell, map), MessageTypeDefOf.NeutralEvent);
    }
}
