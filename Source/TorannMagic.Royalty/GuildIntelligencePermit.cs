using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TorannMagic.Royalty;

public sealed class GuildIntelligencePermit : RoyalTitlePermitWorker
{
    public override IEnumerable<FloatMenuOption> GetRoyalAidOptions(Map map, Pawn pawn, Faction faction)
    {
        if (!CanRequest(pawn, faction)) yield break;
        string label = def.LabelCap + ": ";
        var targets = ActiveTargets(faction).ToList();
        if (targets.Count == 0)
        {
            yield return new FloatMenuOption(label + "TM_Royalty_IntelligenceNoTarget".Translate(), null);
            yield break;
        }

        Action request = FillAidOption(pawn, faction, ref label, out _) ? () => ChooseTarget(pawn, faction, targets) : null;
        yield return new FloatMenuOption(label, request, faction.def.FactionIcon, faction.Color);
    }

    private bool CanRequest(Pawn pawn, Faction faction)
        => pawn?.IsFreeColonist == true && faction != null && faction.def == def.faction && !faction.defeated &&
            pawn.royalty?.HasPermit(def, faction) == true &&
            pawn.royalty.GetCurrentTitle(faction)?.seniority >= def.minTitle.seniority;

    internal static IEnumerable<(Quest Quest, Site Site)> ActiveTargets(Faction guild)
    {
        foreach (var quest in Find.QuestManager.QuestsListForReading)
        {
            if (quest.State != QuestState.Ongoing || !quest.PartsListForReading
                    .OfType<QuestPart_RequirementsToAcceptColonistWithTitle>().Any(part => part.faction == guild))
                continue;
            foreach (var part in quest.PartsListForReading.OfType<QuestPart_SpawnWorldObject>())
                if (part.worldObject is Site { Spawned: true, Faction: not null } site && site.Faction != guild)
                    yield return (quest, site);
        }
    }

    private void ChooseTarget(Pawn pawn, Faction guild, List<(Quest Quest, Site Site)> targets)
    {
        if (targets.Count == 1)
        {
            Deliver(pawn, guild, targets[0].Site);
            return;
        }

        Find.WindowStack.Add(new FloatMenu(targets.Select(target => new FloatMenuOption(
            target.Quest.name + " — " + target.Site.LabelCap, () => Deliver(pawn, guild, target.Site))).ToList()));
    }

    private void Deliver(Pawn pawn, Faction guild, Site site)
    {
        string label = string.Empty;
        if (!CanRequest(pawn, guild) || !ActiveTargets(guild).Any(target => target.Site == site) ||
            !FillAidOption(pawn, guild, ref label, out bool free))
            return;

        TaggedString protection;
        if (site.Map is Map map)
        {
            var guards = map.mapPawns.AllPawnsSpawned.Where(guard => guard.Faction == site.Faction && !guard.Downed).ToList();
            protection = "TM_Royalty_IntelligenceCount".Translate(guards.Count,
                string.Join(", ", guards.Select(guard => guard.kindDef.LabelCap.ToString()).Distinct()));
        }
        else
        {
            float strength = site.parts.Max(part => part.parms?.threatPoints ?? 0f);
            var groups = site.Faction.def.pawnGroupMakers.Where(group => group.kindDef == PawnGroupKindDefOf.Settlement)
                .SelectMany(group => group.options).OrderByDescending(option => option.selectionWeight).Take(3);
            protection = "TM_Royalty_IntelligenceEstimate".Translate(strength.ToString("0"),
                string.Join(", ", groups.Select(option => option.kind.LabelCap.ToString())));
        }

        Find.LetterStack.ReceiveLetter("TM_Royalty_IntelligenceTitle".Translate(),
            "TM_Royalty_IntelligenceReport".Translate(site.LabelCap, site.Faction.Name, protection),
            LetterDefOf.NeutralEvent, site, guild);
        pawn.royalty.GetPermit(def, guild).Notify_Used();
        if (!free) pawn.royalty.TryRemoveFavor(guild, def.royalAid.favorCost);
    }
}
