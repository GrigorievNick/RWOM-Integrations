using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.Royalty;

public sealed class CovenVaultQuest : StolenArtifactQuest
{
    private const int RequiredSeniority = 5;
    protected override string SponsorDef => "TM_DarkCoven";
    protected override string DefendersDef => "TM_WarriorOrder";
    protected override string ArtifactDef => "TM_Royalty_CovenVaultRelic";
    protected override string CachePartDef => "TM_Royalty_OrderSealedVault";

    protected override bool CanSponsor(Faction faction)
        => FactionContractRewards.HasColonistWithTitleTier(faction, RequiredSeniority);

    protected override QuestPart_ReturnCampItem CreateObjective(RimWorld.Planet.Site site) => new() { camp = site };

    protected override void AddRewards(Faction sponsor, Map home, string success)
    {
        RimWorld.QuestGen.QuestGen.quest.AddPart(new QuestPart_RequirementsToAcceptColonistWithTitle
        {
            faction = sponsor, minimumTitle = sponsor.def.RoyalTitlesAwardableInSeniorityOrderForReading[RequiredSeniority]
        });
        FactionContractRewards.Add(sponsor, home, success, favor: 12, goodwill: 18,
            new ThingDefCount(ThingDef.Named("BookOfNecromancer"), 1), new ThingDefCount(ThingDef.Named("RawMagicyte"), 60));
    }
}

public sealed class GenStep_OrderSealedVault : GenStep_Scatterer
{
    public override int SeedPart => 413478227;
    private static IntVec3 Left(IntVec3 cell) => cell + IntVec3.West * 3;
    private static IntVec3 Right(IntVec3 cell) => cell + IntVec3.East * 3;

    protected override bool CanScatterAt(IntVec3 cell, Map map)
        => base.CanScatterAt(cell, map) && new[] { cell, Left(cell), Right(cell) }
            .All(spot => spot.InBounds(map) && spot.Standable(map) && spot.GetThingList(map).Count == 0 &&
                map.reachability.CanReachMapEdge(spot, TraverseParms.For(TraverseMode.PassDoors)));

    protected override void ScatterAt(IntVec3 cell, Map map, GenStepParams parms, int count = 1)
    {
        var contents = parms.sitePart?.things;
        if (contents?.FirstOrDefault() is not Thing relic) return;
        var vault = (Building_OrderSealedVault)ThingMaker.MakeThing(ThingDef.Named("TM_Royalty_OrderSealedVault"));
        if (contents.TryTransferToContainer(relic, vault.GetDirectlyHeldThings(), relic.stackCount) != 1) return;

        var sealDef = ThingDef.Named("TM_Royalty_OrderVaultSeal");
        foreach (var position in new[] { Left(cell), Right(cell) })
        {
            var seal = (Building_OrderVaultSeal)GenSpawn.Spawn(sealDef, position, map);
            seal.Vault = vault;
            vault.Seals.Add(seal);
        }
        foreach (var position in CellRect.CenteredOn(cell, 4, 2).Cells)
            if (position.InBounds(map) && position.Standable(map))
                map.terrainGrid.SetTerrain(position, TerrainDefOf.FlagstoneSandstone);
        GenSpawn.Spawn(vault, cell, map);
    }
}

public sealed class Building_OrderSealedVault : Building_Casket
{
    internal List<Building_OrderVaultSeal> Seals = new();
    public override bool CanOpen => base.CanOpen && Seals.Count == 2 && Seals.All(seal => seal is { Released: true, Spawned: true });
    public override int OpenTicks => 360;

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        GetDirectlyHeldThings().ClearAndDestroyContents();
        base.Destroy(mode);
    }

    public override string GetInspectString()
        => base.GetInspectString() + "\n" + "TM_Royalty_CovenVaultStatus".Translate(Seals.Count(seal => seal?.Released == true));

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref Seals, "seals", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) Seals ??= new();
    }
}

public sealed class Building_OrderVaultSeal : Building
{
    internal Building_OrderSealedVault Vault;
    private bool released;
    public bool Released => released;
    public override UnityEngine.Color DrawColor => released ? new UnityEngine.Color(.40f, .75f, .65f) : base.DrawColor;

    internal bool CanRelease(Pawn pawn)
        => !released && Vault is { Spawned: true, HasAnyContents: true } &&
            pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);

    internal void Release()
    {
        released = true;
        Notify_ColorChanged();
        Map.mapDrawer.MapMeshDirty(Position, MapMeshFlagDefOf.Things);
    }

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
    {
        foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
        if (CanRelease(pawn) && pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly))
            yield return new FloatMenuOption("TM_Royalty_CovenVaultRelease".Translate(), () =>
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_Royalty_OrderReleaseVaultSeal"), this), JobTag.Misc));
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        if (Vault is { Spawned: true, HasAnyContents: true }) Vault.GetDirectlyHeldThings().ClearAndDestroyContents();
        base.Destroy(mode);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref Vault, "vault");
        Scribe_Values.Look(ref released, "released");
    }
}

public sealed class JobDriver_ReleaseOrderVaultSeal : JobDriver
{
    private Building_OrderVaultSeal Seal => job.targetA.Thing as Building_OrderVaultSeal;
    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Seal?.CanRelease(pawn) != true);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_General.WaitWith(TargetIndex.A, 600, useProgressBar: true, face: TargetIndex.A);
        yield return Toils_General.DoAtomic(() => Seal.Release());
    }
}
