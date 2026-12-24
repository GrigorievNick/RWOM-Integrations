**English** | [Русский](./README.ru.md)

# RWoM Integrations: Aetheric (RimWorld 1.7)

[![RimWorld 1.7](https://img.shields.io/badge/RimWorld-1.7-blue.svg)](https://rimworldgame.com/)
[![License: BSD 3-Clause](https://img.shields.io/badge/License-BSD%203--Clause-green.svg)](./LICENSE)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2.svg)](https://discord.gg/H2KPpBn4w6)
[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3833946677-1b2838.svg)](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946677)

Optional third-party compatibility adapters for **A RimWorld of Magic: Aetheric** on **RimWorld 1.7**. This is an independent mod, not another load folder of the main RWoM package.

---

## Ecosystem & Repositories

| Mod | GitHub | Steam Workshop |
| --- | --- | --- |
| **A RimWorld of Magic: Aetheric** *(Content)* | [kelnmaari/RWoM](https://github.com/kelnmaari/RWoM) | [3823345404](https://steamcommunity.com/sharedfiles/filedetails/?id=3823345404) |
| **RWoM Core: Aetheric** *(Shared API)* | [kelnmaari/RWOM-Core](https://github.com/kelnmaari/RWOM-Core) | [3833946439](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946439) |
| **RWoM Integrations: Aetheric** *(This repo)* | [kelnmaari/RWOM-Integrations](https://github.com/kelnmaari/RWOM-Integrations) | [3833946677](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946677) |
| **RWoM: Aether Appliances** *(Addon)* | [kelnmaari/RWOM-Aether-Appliance](https://github.com/kelnmaari/RWOM-Aether-Appliance) | [3860258171](https://steamcommunity.com/sharedfiles/filedetails/?id=3860258171) |
| **RWoM: Aether Realms** *(Addon)* | [kelnmaari/RWOM-Aether-Realms](https://github.com/kelnmaari/RWOM-Aether-Realms) | [3860261079](https://steamcommunity.com/sharedfiles/filedetails/?id=3860261079) |
| **RWoM: Aetheric Crystalloid** *(Addon)* | [kelnmaari/RWOM-Aether-Crystalloid](https://github.com/kelnmaari/RWOM-Aether-Crystalloid) | [3861672419](https://steamcommunity.com/sharedfiles/filedetails/?id=3861672419) |
| **RWoM: Xenotype & Race Support** *(Addon)* | [kelnmaari/RWOM-Race-Support](https://github.com/kelnmaari/RWOM-Race-Support) | [3861877811](https://steamcommunity.com/sharedfiles/filedetails/?id=3861877811) |

---

## Included Integrations

Every adapter activates only when its optional target mod is installed (no target assets or assemblies are bundled):

- **Combat Extended** — CE ammo/magazines for Engineer Weapon copies, Super Soldier/Sniper/Ranger techniques, projectile reflection, Odyssey shields, golem armor/tools/body shapes, ward sphere projectile interception, CE-scale sphere bolt penetration, melee golem parry (`CeGolemParry` with cached zero-alloc `DynamicMethod` delegates & hollow golem riposte), the runeplate helm's parry bonus, and `Brand: Melee` CE parry/crit bonuses.
- **Super Soldier Weapon Compatibility** — searchable ranged-weapon catalog (`Auto / Disabled / Pistol / Rifle / Shotgun`) with live Power 0–15 preview and persistent overrides.
- **Character Editor** — live class-trait sync (before and after landing) preserving beta XP/credits and standalone scroll spells.
- **Ability AI (`saintwacko.AbilityAI`)** — conditional `TorannMagic.AbilityAI` bridge handing autocast ownership for 250 spells to Ability AI via Core `CastOwnership`.
- **Vanilla Gravship Expanded 1 & 2** — oxygen pipes, flight fuel, gravengine power, shield interception, and boarding-pod adapters (`TorannMagic.VGE`).
- **Vanilla Achievements Expanded** — six RWoM milestones (EN/RU).
- **Vanilla Melee Modes** — golem parry/counter stat offsets, texts, battle logs, and `Brand: Melee` bonuses (when CE is not active).
- **Rules of Engagement** — golems following their golemancer mirror combat stances.
- **Better Pawn Control (Forked)** — golems keep their own work priorities for each work policy and switch together with the colonists.
- **Numbers** — a golem table with golem energy, settings and work priorities, including golems at rest in their workstations.
- **Medieval Overhaul / Epochs - Golems / RimFantasy - House Doyle** — wild golem energy core drops, MO golem workstations, gem-element magic spheres, Exiled Golemancer MO scenario, and forming-speed trait synergy.
- **Smart Colony Groups (`[STO]`) / `[LTO]` / Gizmo Finder / UI Rethemed / Distinct Need Bars (+ Animated) / Discord Presence** — UI, HUD, search aliases, custom resource bar styles, and class icon integration.
- **Colony Manager Redux / Smithing Framework / No Job Authors / Jewelry** — magicyte mining estimates, weapon/apparel refinement, shared Arcane Forge work, and gem-for-jade recipe substitution (56 recipes).
- **Kure's Class Expansion / VEF & VPE / HAR / Pawnmorpher / Giddy-Up 2 / Simple Sidearms / Kindred / MedPod / Hellsing / Isekai Dungeons / Logging Framework / Multiplayer / RimThreaded** — focused compatibility bridges and safeguards.
- **Retained legacy hooks:** Prison Labor, Children, school and learning.

---

## Requirements, Load Order & Pairing

**Always install matching releases of RWoM Core, Content, and Integrations together.** Never mix an older Content package with newer Integrations (patches could apply twice).

1. [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)
2. [RWoM Core: Aetheric](https://github.com/kelnmaari/RWOM-Core)
3. [A RimWorld of Magic: Aetheric](https://github.com/kelnmaari/RWoM)
4. Installed optional target mods (CE, VGE, Kure, Ability AI, etc.)
5. **RWoM Integrations: Aetheric** *(this repository)*
6. Keep `RimThreaded` and `Multiplayer Compatibility` last if used.

### Saves & Rollback
Keep Integrations enabled on saves using its VGE components (oxygen mode, pending paid oxygen, and pod ownership remain saved on Content components). To roll back, restore the entire matched set (Core + Content + Integrations) from backup.

---

## Development & Verification

- Test through the parent repository's `tests/run-regression-tests.ps1 -ArtifactsDir <external-dir> -Filter "IntegrationPackage,StaminaPotionAddictionNeed"` (or `-StagedRelease` for release checks).
- Unconditional `TorannMagic.Integrations.dll` must remain free of hard references to optional vendor assemblies; hard-referenced adapters live in separate conditional `LoadFolders` roots (`VGECompat`, `AbilityAICompat`, `AchievementsCompat`, `CECompat`, `ModernCCCompat`, `MultiplayerCompat`, `RoyaltyCompat`).
- Core stays free of third-party types; do not rename serialized namespaces, defNames, or Scribe keys.

---

## Community & License

- **Author:** HUGINN (`kelnmaari`) *(original RWoM author: TorannD)*
- **Contributors:** GrigorievNick and community PR contributors.
- **Discord:** https://discord.gg/H2KPpBn4w6
- **Issues / PRs:** [github.com/kelnmaari/RWOM-Integrations](https://github.com/kelnmaari/RWOM-Integrations/issues)
- **License:** **BSD 3-Clause** — see [`LICENSE`](./LICENSE) (Copyright © 2026 HUGINN).
