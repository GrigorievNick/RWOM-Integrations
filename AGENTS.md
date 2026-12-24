# AGENTS.md — RWoM Integrations: Aetheric (`RWOM-Integrations`)

Contributor and AI-agent guide for developing optional mod/DLC compatibility adapters in **RWoM Integrations** on **RimWorld 1.7 (.NET 10)**.

## 1. Multi-project layout

Each optional integration lives in its own assembly under `Source/` so missing third-party mods never break loading:

- `TorannMagic.Integrations` — shared adapters (CE, GiddyUp, Simple Sidearms, Alien Race, RimHUD, Smithing, Colony Atlas satellite clusters, VEF cast ownership, Alpha Books, etc.)
- `TorannMagic.AbilityAI` — Ability AI integration & `CastOwnership` bridge
- `TorannMagic.Achievements` — Achievements Expanded hooks
- `TorannMagic.CharacterEditor` — Character Editor grimoire & trait bridge
- `TorannMagic.ModernCC` — Modern Character Creation compatibility
- `TorannMagic.Multiplayer` — Multiplayer sync facade & registrations
- `TorannMagic.Royalty` — Royalty permits, titles & quests
- `TorannMagic.VGE` — Vanilla Gravship Expanded adapters

## 2. Isolation & compatibility rules

- **Never hard-reference optional mods** from `TorannMagic.Integrations.csproj`. Keep vendor-specific types either inside a dedicated adapter `.csproj` or isolated behind reflection / `MayRequire` / `ModsConfig.IsActive(...)` checks.
- **Separate assemblies:** always check that a cold start succeeds when the target optional mod is **not** installed.
- **Colony Atlas clusters:** register satellite clusters via `AtlasClusterBuilder` / `AtlasClusterRegistry` (`TorannMagic.Core.Atlas`). Keep `clusterId` and `localId` permanently stable because `ext_{clusterId}_{localId}` is persisted in player saves.
- **External cast ownership:** register `CastOwnership` probes with unique IDs (e.g. `VefCastOwnership.cs`, `TmAbilityAIOwnership.cs`). Probes must be O(1), side-effect-free, and game-thread-only.
- **Multiplayer:** keep all state mutations deterministic and routed through synced handlers (`TorannMagic.Multiplayer`).
- **XML patches:** always gate patches for optional mods with `PatchOperationFindMod` or `MayRequire`.

## 3. Performance rules & tips

Compatibility patches often execute on the hottest loops in *both* RWoM and the other mod (every melee swing, projectile impact, stat query, HUD repaint):

- **Compile reflection delegates once:** never call `MethodInfo.Invoke` or repeated `GetProperty`/`GetField` lookups inside combat or tick hooks. Use `DynamicMethod` or cached `Delegate.CreateDelegate` (see `CeGolemParry.cs`).
- **Cache `ThingDef` / `StatDef` / `HediffDef` lookups** in dictionaries (`Dictionary<ThingDef, ...>`) with null-guards rather than scanning lists or calling `DefDatabase.GetNamedSilentFail` repeatedly.
- **Early-exit guards:** check `pawn != null`, feature toggles, and cheap boolean checks before touching reflection, comps, or dictionaries.
- **Zero-alloc UI/HUD hooks:** avoid LINQ and string allocations inside `RimHUDWidgets`, `ScrollableResourceGizmos`, or `ColonistBarClassIconsCompat`.
- **Log once on failure:** use `Log.ErrorOnce` with `GenText.StableStringHash(...)` so a changed upstream mod version never spams `Player.log` at 60 FPS.

## 4. Building & headless testing

Build an individual adapter cleanly with output outside the repo:

```powershell
dotnet build Source/TorannMagic.Integrations/TorannMagic.Integrations.csproj -c Release `
  "-p:GameDir=<RimWorldDir>" `
  "-p:HarmonyDir=<Harmony17AssembliesDir>" `
  "-p:JecsDir=<AbilityUser17AssembliesDir>" `
  "-p:ModAssemblyPath=<TorannMagicDll>" `
  "-p:CoreAssemblyPath=<TorannMagicCoreDll>" `
  "-p:OutputPath=<OutDir>/integrations/out/" `
  "-p:BaseIntermediateOutputPath=<OutDir>/integrations/obj/" `
  -p:NuGetAudit=false
```

**Headless regression tests** run through the main repository's script (`kelnmaari/RWoM/tests/run-regression-tests.ps1`). It automatically compiles and tests `TorannMagic.Integrations`, `Royalty`, `Multiplayer`, and any optional adapters whose vendor DLLs are installed locally (missing vendors are valid tested states):

```powershell
pwsh -File <RWoMRepo>/tests/run-regression-tests.ps1 `
  -GameDir "<RimWorldDir>" `
  -JecsDir "<AbilityUser17AssembliesDir>" `
  -HarmonyDir "<Harmony17AssembliesDir>" `
  -ArtifactsDir "<OutDir>/rwom-int-test" `
  -Filter "CombatExtended|AbilityAI|CharacterEditor|Achievement|AlienRace"
```

When changing hot combat/golem/CE patches, also verify frame-time impact in-game using **Dubs Performance Analyzer**.

## 5. Repository hygiene

- `TorannMagic.Integrations` is tracked as its own repo (`kelnmaari/RWOM-Integrations`) and mirrored as ordinary files inside `kelnmaari/RWoM` (`docs/releases/repositories.json`).
- Keep `obj/` and `bin/` untracked (`.gitignore`).
- Never delete or overwrite `About/PublishedFileId.txt` (ASCII, no BOM).
- Only bump `modVersion` in `About/About.xml` when preparing a release.
