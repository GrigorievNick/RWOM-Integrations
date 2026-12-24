# RWoM Integrations

This directory is an independent RimWorld 1.7 mod, not another load folder of the parent RWoM mod.

## Current contents

- Combat Extended: Engineer Weapon creates a separate copy with an empty magazine and supports CE reloads, fire modes and ammunition. Suppressing Fire, Buckshot and compatible Sniper and Ranger shots use CE ammunition. Mk203 uses its own grenade and retains its cooldown across saves. The adapter also handles RWoM projectile reflection, Odyssey shields, golem armor, magic apparel and faction ammunition. Tested with [Combat Extended 17.0.0.0 for RimWorld 1.7](https://steamcommunity.com/sharedfiles/filedetails/?id=3822862833). Load Integrations after CE and use the matching RWoM Content release.

- Super Soldier weapon compatibility: **RWoM Integrations → Weapon compatibility** opens a searchable ranged-weapon catalog with mod filtering. Set Auto, Disabled, Pistol, Rifle or Shotgun per weapon; explicit choices override name/XML rules, while Auto restores existing matching (including literal `*`). Overrides are stored in mod settings, not weapon XML or pawn saves, and missing weapon mods retain their entries. The same window previews Power 0–15 using Content's actual enhancement formulas, showing baseline/enhanced/delta and integer-rounding explanations. This is a definition-based forecast, not final projectile damage or DPS; custom attack mechanics may be unknown. It does not grant specializations or ranks. Search/preview work during Multiplayer sessions, but category/reset edits are locked then; all peers must configure matching overrides before starting, with no automatic settings sync promised. Requires the matching Content build exposing `SuperSoldierWeapons`; Core is unchanged.

- Character Editor: editing a class trait in its normal trait list synchronizes RWoM immediately, including before landing. The former floating class-grant picker is removed. Replacing a classic class resets its experience, levels and upgrades. Replacing an enrolled beta class within the same domain preserves XP and level, resets upgrades and grants one unspent point per retained level; changing between magic and might starts at zero. Removing a beta class retains a saved experience credit until the next class selection, so remove-then-add also works across a save. Independently learned standalone scroll spells remain learned with their upgrades reset. Ordinary trait edits do not respec the pawn. Spirit transformations, gene-owned classes and unsupported beta foundations are refused without replacing the saved owners. Requires the matching Content release containing `EditorClassChange`; Core is unchanged.

- Gizmo Finder: optional RWoM spell-name and internal-ID search aliases. Settings under **RWoM Integrations → Gizmo Finder** independently control additional search names and button captions (original, spell name, or spell name + ID). Defaults preserve captions and enable both aliases. Existing and displayed captions remain searchable. Changes apply immediately and settings persist across restarts; no spells are granted or removed. Only RWoM `Command_PawnAbility` buttons are adapted. Without a compatible Gizmo Finder search interface the adapter stays inactive. This does not claim to fix the unresolved report of missing learned spells or compact-grid clipping.

- MedPod: excludes Arcane Weakness from treatment, when the original MedPod name gate matches.
- Hellsing ARMS Ultimate: retains the original holy/decay damage integrations and original name gate.
- Kure: connects the stamina-potion addiction to its chemical need when the relevant definitions exist and no link is already present. A fixed Kure version remains authoritative. Chef's three local support carriers (food, coffee and spice) can apply effects beneath thick roofs; their overhead flight and ordinary target/interception checks are retained. This does not change Satiated into a food-bar refill: it slows hunger loss.
- Kindred: the optional `tanyavonhart.kindred` load root allows only RWoM mana and stamina through the risen servant's need whitelist. Class resource enablers are still required; food, rest, mood and other needs remain disabled. Kindred itself is not modified or bundled.

- VGE 1/2: conditional XML, fuel providers/refunds, gravengine power, oxygen pipe output, beam interception and boarding-pod landing adapters. The assembly identity remains `TorannMagic.VGE`.

- Ability AI: with `saintwacko.AbilityAI` present, the conditional `TorannMagic.AbilityAI` assembly hands RWoM autocast ownership to Ability AI. A Core CastOwnership provider makes every RWoM automatic casting path (colonist autocast, NPC AI casting, the aggressive decision tree, travel autocast) stand down for pawns whose bridged spells Ability AI handles; a claim hook keeps NPC casts working with "Also use abilities no mod claims" off; the bridge gizmo gains Ability AI's right-click autocast menu and mode badge, and the classic autocast toggle writes are suppressed for spells Ability AI rules. Without Ability AI the assembly does not load and classic RWoM autocast is untouched. Rule XML lives in the conditional `v1.7/AbilityAICompat/Patches` root, generated by `scripts/generate-abilityai-rules.py` from the bridge defs: 250 spells ruled across two batches — single-target and area damage (radii from the projectile defs), movement/teleport, creature summons (Deploy), pain/bleeding heals, firefighting, smoke cover, and NPC gates for instant-kill and base-wrecking casts. Deliberately unruled: management/utility spell families (dismissals, identity changes, social and world-utility, upkeep auras without hediff gates) stay player-decided, and golems plus the animal/demon direct-projectile controllers stay with RWoM.

- RoM golems (needs the matching Content build with `TorannMagic.Golems.Extended`):
  - Rules of Engagement (`asunib.RulesOfEngagement`, uses Content's `GolemStanceUtil`): golems following their golemancer copy the golemancer's stance (escort/guard, engage/brawl/hunt, breach), and a drafted golemancer in an attack stance keeps pace with its golems. XML in the conditional `v1.7/RoECompat` root; C# in `Source/TorannMagic.Integrations/Golems/RulesOfEngagement`, which reads RoE's `CompArsenal` by reflection.
  - Vanilla Melee Modes (`Aliza.VanillaMeleeModes`): the golem parry (every golem that can melee) uses VMM's parry/counter stat offsets, texts and battle log entries. `Source/TorannMagic.Integrations/Golems/VanillaMeleeModes` registers `GolemHooks.Parry` only when VMM is active. Brand: Melee also raises VMM's `VMM_MeleeParryChance` and `VMM_MeleeCounterChance` (default cap +70%, like hit and dodge); XML only, in the conditional `v1.7/VanillaMeleeModesCompat` root (loaded only without Combat Extended, see below), which adds the two stats to Content's `MeleeBrandExtension` list.
  - Combat Extended (`CETeam.CombatExtended`): the bone golem, ghost, crab hauler and magic, ward and mana spheres get CE armor, tools and body shapes in `GolemCombat.xml`, like the stock golems. Every golem that can melee parries with CE's own parry (canParry; `CeGolemParry` lets golems parry at Melee 0 and the hollow golem riposte) and RoM's parry steps aside through `GolemHooks.Parry`; Brand: Melee raises CE's `MeleeParryChance` and `MeleeCritChance` instead of VMM's stats (VMM's own CE patch handles its modes); the crab hauler capacity setting sets its CE `CarryWeight`; ward spheres also shoot down CE rounds (CE `BlockerRegistry` callback); ice and earth sphere bolts get CE-scale penetration. C# in `Source/TorannMagic.Integrations/Golems/CombatExtended`, by reflection only.
  - Medieval Overhaul (`DankPyon.Medieval.Overhaul`): wild golems drop golem energy cores. XML only, in the conditional `v1.7/MedievalOverhaulCompat` root; it tags MO golem races with Content's `GolemEnergyCoreDropExtension`.
  - Medieval Overhaul (`DankPyon.Medieval.Overhaul`): the silk golem workstation is made only at the hand tailor bench; the mecha-golem workstation at MO's anvil, also needing MO Engineering, with 150 raw magicyte instead of 4 advanced components and MO basic components instead of components. XML only, in the conditional `v1.7/MedievalOverhaulCompat` root.
  - Medieval Overhaul (`DankPyon.Medieval.Overhaul`): the magic sphere is carved from 20 MO gems, and the gem sets its starting element (ruby fire, sapphire ice, amber lightning, emerald earth, onyx death, citrine arcane). XML only, in the conditional `v1.7/MedievalOverhaulCompat` root; it gives the sphere workstation the `DankPyon_Gems` stuff category and tags the gems with Content's `SphereGemExtension`.
  - Medieval Overhaul (`DankPyon.Medieval.Overhaul`): the Exiled Golemancer scenario (Content's `TM_ExiledGolemancer`) starts as MO's Lone Wolf faction with a two-handed wooden mallet, smoked meat, an emerald magic sphere, MO Alchemy and Steel research and a matching start text; with Arcane Archaeologists the cloak becomes light caster plate armor. XML only, in the conditional `v1.7/MedievalOverhaulCompat` root; every swap is skipped when the Content build has no such scenario.
  - Epochs - Golems (`det.epochsgolems`): the scenario's love of creation trait also gives +25% golem forming speed. XML only, in the conditional `v1.7/EpochsGolemsCompat` root.
  - RimFantasy - House Doyle (`Sierra.RF.HouseDoyle`): its amethyst (already an MO gem stuff) makes an arcane sphere. XML only, in the conditional `v1.7/RimFantasyHouseDoyleCompat` root.

- HAR: existing RWoM race/backstory trait restrictions, with actual race-type detection.
- Pawnmorpher: retain progression components during race reconciliation.
- Giddy-Up / Simple Sidearms: mounting and remembered-weapon bridges, including the installed 1.7 forks.
- Colony Manager Redux: optional magicyte deposit estimates and saved mining-order ownership repair. Ordinary magofuel production uses the manager's refinery bills; stock targets count physical items, not tank reserves or virtual mana. Verified with Colony Manager Redux 0.24.1 and Laboratory 0.28.0 on RimWorld 1.7.
- Smithing Framework: preserves source spell-knowledge requirements when creating charged staves, excludes temporary technomancer weapon copies, and enables the framework's native refinement path for craftable RWoM weapons/apparel while retaining their original components. Rank costs, manual outcomes and failure/destruction remain owned by Smithing. Refit/refinement does not refill charges or change learned spells. Tested provider is 0.2.0 (its Workshop package lists 1.6) on RimWorld 1.7; this is not a guarantee for other provider versions.
- No Job Authors (`doug.nojobauthors`): enable RWoM Integrations to resume shared unfinished Arcane Forge items. The bridge follows the provider's per-recipe quality exclusion and retains bill, skill, mana, reservation and ritual participant requirements. Without Integrations, the provider hides the author while RWoM retains its ordinary author check.
- Legacy policies: existing Prison Labor and Children hooks; legacy name gates retained.
- Multiplayer: conditional synchronization adapter, with the original public Content facades retained.
- Isekai Dungeons: conditional RWoM dungeon definitions; no duplicate leveling bonuses.
- Logging Framework: optional provider backend with safe Content-owned fallback.
- RimThreaded (kazenokizu's 1.6/1.7 port, Workshop 3823807930): prepares Odyssey magic fields before the port releases its worker threads, rather than repeating field preparation concurrently from normal/rare/long tick lists. This narrowly scoped adapter is not a declaration that all RWoM gameplay is thread-safe. Keep RimThreaded last as its author requests.

These adapters have focused verification. Multiplayer has also passed a live two-process, two-map Blink check with matching payment, cooldown and destination on both peers. This is not a claim that every ability or combination of third-party mods is multiplayer-safe. Official DLC support, general ability safety and class-progression data remain in RWoM. Detailed release evidence and known exclusions are recorded in the repository's integration plan and external verification artifacts.

## Installation status and version pairing

**Install matching releases of all three packages together.** Do not combine this directory with an older RWoM version that still owns the extracted adapters: patches can apply twice. Package version 0.1 alone is not a compatibility guarantee.

For a matched source installation, the main package must no longer contain `v1.7/Patches/MedPodx.xml`, `Hellsing_DamageTypex.xml`, `KureStaminaPotion.xml` or the old `v1.7/VGECompat` and `v1.7/IsekaiCompat` roots. The matching main DLL must omit the extracted external adapters and startup registrations. Do not leave old TorannMagic.VGE or TorannMagic.Multiplayer binaries under a Content load root. The migration installer verifies the reviewed removal manifest and backs up changed files before delivery. Do not copy the nested directory into the game's mod list while retaining an old main package.

Requires matching RWoM Core (including the CastOwnership API) and A RimWorld of Magic (Continued). Load this package after Core, RWoM, Kure and VGE 1/2 (if present). Other integration targets are optional; no target code or assets are bundled. The VGE assembly is built from `Source/TorannMagic.VGE` and delivered only under the conditional `v1.7/VGECompat/Assemblies` root. It must never be copied into the unconditional Assemblies folder. Core stays free of third-party references.

## Saves and rollback

VGE component names and the `TorannMagic.VGE` assembly identity are retained. Oxygen mode, pending paid oxygen and pulse time remain saved on the original RWoM pump. The new output comp has no saved state. Boarding-pod Scribe keys and VGE passenger-container ownership are unchanged. Keep Integrations enabled on saves that use its VGE components; disabling it is not a supported uninstall procedure.

Keep matched main/integration versions. Roll back both from the installation backup. Never roll back only one package and leave two patch owners active.

## Development

### Discord Presence

With `neko.discordpresence`, an optional XML root supplies research-based state text for arcane fundamentals, arcane forging and portals. It describes unlocked research, not a claim that a pawn is currently crafting or teleporting. Priorities 10–12 yield to the host's world-map and threat messages. The host controls private mode and "mod texts"; this package adds no Discord sender or background callback. English defaults and Russian translations are included. Delivered in Integrations 1.7.2.2; see `../docs/integrations/CHANGELOG.md` for verification scope.

### Distinct Need Bars and Animated

Optional styles cover mana, stamina, spirit, travel, golem energy/rage and mana-potion/syrrium dependencies. Existing RWoM icons are reused. A scoped drawing adapter connects the three custom resource bars to the provider's layout and fill extension points, retaining RWoM's threshold calculations, instant markers and tooltips. The remaining needs use the provider's vanilla drawing integration.

Animated remains optional: smoothing and low-resource wiggle/glow use its settings and RWoM's native threshold markers. Low golem rage is not treated as depletion. No alternate low/empty icon artwork is added. Resource values, capacity, regeneration and saves are unchanged. The 1.6-targeted vendor assemblies need RimWorld 1.7's compatibility loader; native graphical checks are used instead of claiming a raw headless DLL load is representative.

The active plan is `../docs/integrations/plan.md`. Test through the parent repository's `tests/run-regression-tests.ps1` with an external artifacts directory and filter `IntegrationPackage,StaminaPotionAddictionNeed`. Test target absence and presence and preserve existing patch semantics. New compatibility features are separate tasks from extraction.

Do not move persisted C# types without native save/load proof. Keep third-party types out of Core contracts. Do not automatically modify the player's ModsConfig.

### Content extension boundaries

`IMagicalOxygenOutput` lives beside the Content-owned oxygen pump: one attached output comp owns a pulse and obtains paid supply through `SupplyPulse`. It must retain undelivered paid credit. `IMagicalShieldProjectileAdapter` creates a landing plan before shield payment; `Commit` runs only after successful payment. Register once per adapter type, without capturing maps in the registry. These are gameplay-specific contracts and intentionally do not introduce a Core dependency on Content. Native Odyssey beam handling stays in Content.

### Kure and VEF/VPE

The unconditional `TorannMagic.Integrations.dll` contains name-based optional probes and Harmony fixes, with no reference to Kure, VEF or VPE assemblies. Kure trait degree repair preserves saved owners and supports roster previews. VEF/VPE active-job/warmup detection registers with Core's CastOwnership API. General custom-class definitions, classic progression and grimoire display stay in Content. Removing Integrations removes these compatibility safeguards, not the underlying general custom-class system.

### Pawnmorpher

The optional race-comp pruning patch belongs to Integrations. It preserves the original magic, might, knowledge and progression component instances through Pawnmorpher's reconciliation, including an exceptional exit. It does not replace Pawnmorpher's race change, port the entire mod to 1.7 or reconstruct already discarded data. The implementation references the existing JecsLite AbilityUser base classes, not a Pawnmorpher assembly; detection of the target method remains optional. Keep Integrations enabled when using this compatibility safeguard.

### Isekai Dungeons

The existing RWoM dungeon definitions belong to the conditional `v1.7/IsekaiCompat` root, enabled only by `Poupun.IsekaiDungeonsAddon`. Definitions and names are unchanged; this package adds no second bonus implementation. Since Integrations 1.7.2.13, an early name alias lets exact-name XML checks for `A RimWorld of Magic` recognize the active `A RimWorld of Magic (Continued)` package with ID `Torann.ARimworldOfMagic`. It is installed before XML patches; inactive packages and unrelated names retain native results. Content's visible name and the external Workshop files are unchanged. General grimoire drawing helpers remain in Content. Keep matching package versions so the old Content copy and this copy cannot load together.

### Logging Framework

Integrations owns discovery and calls to the optional RimWorks Logging Framework. It only examines already-loaded assemblies and checks provider readiness on each event; it does not bootstrap the framework or bundle it. Content retains `TM_Log`, its public message methods, reentrancy guards and `Verse.Log` fallback. Without this package, before adapter startup, or when the provider is unavailable or throws, warnings and errors still reach the game log. Developer-only trace events intentionally have no normal-log fallback.

The Content `TM_Log.TryWriteExternal` hook returns false unless an adapter accepts the event. It is an integration boundary, not a replacement for the public safe logging methods. No new Core API or saved state is introduced by this extraction.

## Guide for add-on developers and coding agents

### Choose the owner before writing code

- Core is the stable, vendor-neutral API. Read the shipped Core `Docs/API.md` and `Docs/AGENTS.md`; do not copy its saved data into another mod. Use non-copy-local references to Core and RimWorld.
- Content owns RWoM gameplay, class progression, pawn ownership, spell effects and official DLC behavior. General correctness fixes belong there even when a third-party mod exposed the bug.
- Integrations owns third-party detection, reflected vendor APIs, XML patches and vendor-specific Harmony interception. A filename containing a mod name is not sufficient reason to move shared gameplay or UI.
- Require matching Core and Content builds. `loadAfter` is only ordering; it neither installs a dependency nor prevents the loader from resolving a hard assembly reference.

### Add an optional adapter

1. Identify the installed package ID, assembly identity and actual API. Do not rely on a Workshop title, an old namespace or an API-only DLL copied by another mod.
2. Use the unconditional Integrations assembly only when the adapter can load with the vendor absent. Do not put vendor types in static fields, method signatures, attributes or compiler-generated delegate caches there.
3. Put hard references in a separate project and a conditional LoadFolders root. Keep external DLLs non-copy-local. Do not bundle vendor assemblies. Check root selection with the native loader, including either supported fork ID and no provider.
4. Preserve existing public Content entry points as thin neutral facades when add-ons may call them. Non-inlined facade hooks let the adapter supply optional behavior; the default must remain usable without Integrations.
5. Install patches from the owning assembly once. Use a unique Harmony owner and preserve ordering/priority. Do not patch the same gameplay action in both Content and Integrations.
6. Keep callbacks read-only unless the contract explicitly grants mutation. For cast admission, Core CastOwnership providers must not cast, spend resources or alter registrations during a query.

### Persistence and resource ownership

Vanilla Achievements Expanded (`vanillaexpanded.achievements`): optional RWoM tab with six milestones for class dedication, mastery, ascension, Warrior-Mage mastery, paid Spirit rebirth and magical gravship departure. Class milestones use the new progression's committed gameplay transactions. Existing classes, imports and Character Editor grants do not retroactively award achievements; the debug class roster may award them when it invokes normal enrollment. VAE owns points and unlocked cards, shared across all maps in the save. English and Russian card text is included. Without VAE, neither its optional definitions nor the separate `TorannMagic.Achievements` assembly loads.

Jewelry (`kikohi.jewelry`): diamonds, rubies and sapphires can replace jade 1:1 in the 56 scoped RWoM recipes (including Arcane Inspiration and the 12 Jade-using arcane prosthetics and implanters), and grant the jade spell-success bonus when used as circle material. New bills offer all four materials. Existing bills retain jade-only behavior until the player enables gems; a saved per-bill marker preserves later filter choices. This does not change Enchanter Stone, meteor resources or other mods' recipes.

Do not rename serialized namespaces, assembly identities, defNames or Scribe keys during extraction. The VGE assembly remains `TorannMagic.VGE`; its components continue to derive from the same Content gameplay classes. Saved oxygen payment remains on the Content pump. A successful adapter move must not pay again, duplicate projectiles, lose passengers or reconstruct pawn progression from default values.

For oxygen output use the existing `IMagicalOxygenOutput` contract and preserve undelivered paid credit. For shield interception, prepare a valid landing plan before paying; commit only after payment. Neither interface makes the adapter the owner of the pawn or its saved inventory.

### Verification and delivery

Use the repository `tests/run-regression-tests.ps1` through pwsh with ArtifactsDir outside the repository. Use `-StagedRelease` for install-candidate checks so runtime loads the packaged binaries. Test absence, native provider presence, startup twice, scoped patch removal, save/load and payment ownership. Keep full-game, headless Scribe, serializer and live two-peer results separate. Do not describe a registration or byte-stream test as multiplayer-session acceptance.

Never mix old Content with new Integrations: old releases still contain the moved adapters. Upgrade Core, Content and Integrations together, back up changed and removed files, and verify installed hashes. Preserve v1.6 and user settings. Do not edit ModsConfig automatically. The player enables `RWoM Integrations` after Core, Content and the installed optional targets; Multiplayer Compatibility stays after it.

To roll back, close the game and restore every preexisting file from the installation backup manifest; remove only files recorded as newly created. Restore the entire matched set, not one DLL. If a restore fails, retain the backup and report the precise paths instead of continuing with a mixed release.
