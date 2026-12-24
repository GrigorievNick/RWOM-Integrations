[English](./README.md) | **Русский**

# RWoM Integrations: Aetheric (RimWorld 1.7)

[![RimWorld 1.7](https://img.shields.io/badge/RimWorld-1.7-blue.svg)](https://rimworldgame.com/)
[![License: BSD 3-Clause](https://img.shields.io/badge/License-BSD%203--Clause-green.svg)](./LICENSE)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2.svg)](https://discord.gg/H2KPpBn4w6)
[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3833946677-1b2838.svg)](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946677)

Опциональные адаптеры совместимости со сторонними модами для **A RimWorld of Magic: Aetheric** на **RimWorld 1.7**. Это самостоятельный мод, а не дополнительная папка загрузки основного RWoM.

---

## Экосистема и репозитории

| Мод | GitHub | Steam Workshop |
| --- | --- | --- |
| **A RimWorld of Magic: Aetheric** *(Content)* | [kelnmaari/RWoM](https://github.com/kelnmaari/RWoM) | [3823345404](https://steamcommunity.com/sharedfiles/filedetails/?id=3823345404) |
| **RWoM Core: Aetheric** *(Общий API)* | [kelnmaari/RWOM-Core](https://github.com/kelnmaari/RWOM-Core) | [3833946439](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946439) |
| **RWoM Integrations: Aetheric** *(Этот репозиторий)* | [kelnmaari/RWOM-Integrations](https://github.com/kelnmaari/RWOM-Integrations) | [3833946677](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946677) |
| **RWoM: Aether Appliances** *(Аддон)* | [kelnmaari/RWOM-Aether-Appliance](https://github.com/kelnmaari/RWOM-Aether-Appliance) | [3860258171](https://steamcommunity.com/sharedfiles/filedetails/?id=3860258171) |
| **RWoM: Aether Realms** *(Аддон)* | [kelnmaari/RWOM-Aether-Realms](https://github.com/kelnmaari/RWOM-Aether-Realms) | [3860261079](https://steamcommunity.com/sharedfiles/filedetails/?id=3860261079) |
| **RWoM: Aetheric Crystalloid** *(Аддон)* | [kelnmaari/RWOM-Aether-Crystalloid](https://github.com/kelnmaari/RWOM-Aether-Crystalloid) | [3861672419](https://steamcommunity.com/sharedfiles/filedetails/?id=3861672419) |
| **RWoM: Xenotype & Race Support** *(Аддон)* | [kelnmaari/RWOM-Race-Support](https://github.com/kelnmaari/RWOM-Race-Support) | [3861877811](https://steamcommunity.com/sharedfiles/filedetails/?id=3861877811) |

---

## Что входит в Integrations

Каждый адаптер активируется только при наличии соответствующего мода (чужие ассеты и сборки не включаются):

- **Combat Extended** — боеприпасы/магазины для Engineer Weapon, техники Суперсолдата/Снайпера/Рейнджера, отражение снарядов, щиты Odyssey, броня/инструменты/формы тела големов, перехват CE-снарядов защитной сферой, пробивание болтов сфер, парирование големов ближнего боя (`CeGolemParry` с кэшированными zero-alloc `DynamicMethod`-делегатами и рипостом полого голема), бонус рунного шлема к парированию, бонусы `Brand: Melee` к парированию и криту.
- **Совместимость оружия Суперсолдата** — каталог дальнобойного оружия с поиском (`Auto / Disabled / Pistol / Rifle / Shotgun`) и предпросмотром Power 0–15.
- **Character Editor** — мгновенная синхронизация черт классов (в том числе до высадки) с сохранением опыта/кредитов и отдельных свитковых заклинаний.
- **Ability AI (`saintwacko.AbilityAI`)** — условная сборка `TorannMagic.AbilityAI`, передающая автокаст 250 заклинаний в Ability AI через Core `CastOwnership`.
- **Vanilla Gravship Expanded 1 и 2** — кислородные трубы, топливо, мощность гравдвигателя, перехват щитов и посадочные капсулы (`TorannMagic.VGE`).
- **Vanilla Achievements Expanded** — 6 достижений RWoM (EN/RU).
- **Vanilla Melee Modes** — оффсеты, тексты и логи парирования/контратаки големов, бонусы `Brand: Melee` (когда CE не активен).
- **Rules of Engagement** — големы копируют боевую стойку своего големанта.
- **Better Pawn Control (Forked)** — у големов свои приоритеты работ для каждой рабочей политики; они переключаются вместе с колонистами.
- **Numbers** — таблица големов с их энергией, настройками и приоритетами работ, включая големов, отдыхающих в мастерских.
- **Medieval Overhaul / Epochs - Golems / RimFantasy - House Doyle** — выпадение энергоядер с диких големов, средневековые станции големов, стихии сфер от самоцветов, сценарий `Exiled Golemancer` и синергия трейта скорости формирования.
- **Smart Colony Groups (`[STO]`) / `[LTO]` / Gizmo Finder / UI Rethemed / Distinct Need Bars (+ Animated) / Discord Presence** — UI, HUD, алиасы поиска, стили баров ресурсов и иконки классов.
- **Colony Manager Redux / Smithing Framework / No Job Authors / Jewelry** — расчёт добычи магицита, улучшение экипировки, общая работа на Arcane Forge и замена нефрита самоцветами в 56 рецептах.
- **Kure's Class Expansion / VEF & VPE / HAR / Pawnmorpher / Giddy-Up 2 / Simple Sidearms / Kindred / MedPod / Hellsing / Isekai Dungeons / Logging Framework / Multiplayer / RimThreaded** — целевые мосты совместимости и защиты.
- **Сохранённые legacy-хуки:** Prison Labor, Children, school and learning.

---

## Требования, порядок загрузки и совместимость версий

**Всегда устанавливайте согласованные релизы RWoM Core, Content и Integrations вместе.** Не смешивайте старый Content с новым Integrations (патчи могут примениться дважды).

1. [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)
2. [RWoM Core: Aetheric](https://github.com/kelnmaari/RWOM-Core)
3. [A RimWorld of Magic: Aetheric](https://github.com/kelnmaari/RWoM)
4. Установленные опциональные моды (CE, VGE, Kure, Ability AI и т. д.)
5. **RWoM Integrations: Aetheric** *(этот репозиторий)*
6. Если используете `RimThreaded` или `Multiplayer Compatibility`, держите их в самом конце списка.

### Сейвы и откат
Не отключайте Integrations на сейвах с его VGE-компонентами. При откате восстанавливайте весь согласованный комплект (Core + Content + Integrations) из бэкапа.

---

## Разработка и проверка

- Тестирование выполняется через `tests/run-regression-tests.ps1 -ArtifactsDir <внешняя-папка> -Filter "IntegrationPackage,StaminaPotionAddictionNeed"` в основном репозитории (или `-StagedRelease` для проверки релизного пакета).
- Безусловная сборка `TorannMagic.Integrations.dll` не должна иметь жёстких ссылок на сторонние DLL; такие адаптеры размещаются в отдельных условных корнях `LoadFolders` (`VGECompat`, `AbilityAICompat`, `AchievementsCompat`, `CECompat`, `ModernCCCompat`, `MultiplayerCompat`, `RoyaltyCompat`).
- Core остаётся без сторонних зависимостей; не переименовывайте сериализуемые пространства имён, `defName` и Scribe-ключи.

---

## Сообщество и лицензия

- **Автор:** HUGINN (`kelnmaari`) *(создатель оригинального RWoM: TorannD)*
- **Контрибьюторы:** GrigorievNick и участники PR.
- **Discord:** https://discord.gg/H2KPpBn4w6
- **Issues / PR:** [github.com/kelnmaari/RWOM-Integrations](https://github.com/kelnmaari/RWOM-Integrations/issues)
- **Лицензия:** **BSD 3-Clause** — см. [`LICENSE`](./LICENSE) (Copyright © 2026 HUGINN).
