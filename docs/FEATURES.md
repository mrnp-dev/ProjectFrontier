# Features document: ProjectFrontier (2026-12-06 Early Access)

Status key: HAVE = built and merged, NEW = not built, EXT = extends an existing system. Iter = dev iteration (see #90). Size S/M/L is a rough PM guess. Raid is on hold (#86). Art needs are in #89. Original brainstorm: #88.

## 1. Core loop
Cozy, low-pressure, Stardew-inspired, online-only with AI villagers, for low-end Android. Players can be cozy, adventure, or action; one shared save. Farm and fight both earn money.
- Farm loop: plant, grow (grows offline via timestamp catch-up), sell, buy seeds. HAVE (#19).
- Energy bar: drains on farming/tool use/standard attacks, slows at zero, sleep refills. HAVE (#69).
- Day cycle, NPC schedules. HAVE.

## 2. Economy & Crafting
### 2.1 Economy
| Feature | Status | Iter | Size | Notes |
|---|---|---|---|---|
| 3-tier currency (100 Copper = 1 Silver, 1,000 Silver = 1 Gold) | NEW | 1-2 | S | #240 |
| Normal Market (crops, essentials, food, seeds) | HAVE/EXT | - | - | Everyday goods |
| Black Market (adventure gear, weapons, potions, T1/T2 armor, rare crafting materials) | NEW | 4 | S-M | #110 |
| Wandering Trader (random 1-2x/month, once/season, or dangerous map spots; sells rare items, buys artifacts/treasures) | NEW | 5 | M | #246 |
| Town Museum (donate/display collected artifacts for special rewards) | NEW | 5 | M | #247 |
| Paid Item Store (cosmetic-only town shop for character/weapon skins; zero gameplay advantage; account-bound across characters) | NEW | 7 | M | #250 |
| Build homes/structures (barn etc.) | NEW | 5 | M-L | NPCs take build and chore jobs for pay; money sink |

### 2.2 Crafting & Services
No player self-crafting of gear; town NPCs own crafting and maintenance:
| Feature | Status | Iter | Size | Notes |
|---|---|---|---|---|
| Blacksmith Bram: craft Common/Uncommon gear from metals/materials | EXT | 2 | M | #102 |
| Blacksmith Bram: repair damaged weapons and armor | HAVE | - | - | #101 (PRs #229/#233/#237) |
| Blacksmith Bram: upgrade tools Wood -> Stone -> Iron | NEW | 2 | M | #241 |
| Alchemist NPC: brews/crafts all potions | NEW | 3 | M | #243 |

## 3. Farming & Tools
| Feature | Status | Iter | Size | Notes |
|---|---|---|---|---|
| 5 core tools: pickaxe, shovel, scythe (clear grass), axe (HAVE #112/#235), hoe | HAVE/EXT | 2 | M | 
| NO durability on tools (never break; upgrade Wood -> Stone -> Iron at Blacksmith) | NEW | 2 | M | #238, #241 |
| Resource gating (iron/diamonds/harder nodes require upgraded tools) | NEW | 2 | S-M | 
| Tool use costs Energy | HAVE/EXT | - | - | 

## 4. Weapons & Combat
| Feature | Status | Iter | Size | Notes |
|---|---|---|---|---|
| Touch combat, enemies, loot, ally Lyra | HAVE | - | - | #22 |
| Combat buttons that do not block the view | NEW | 1 | S-M | Bottom-right layout proposal by dev, owner checks on phone |
| Attack button multi-function: pick up, use held tool, attack | NEW | 1 | S-M | Context-based |
| Dodge button | EXT | 1 | S | |
| Skill buttons (max 4) shown only for equipped weapon's skills | NEW | 3 | M | |
| Weapon tiers common to legendary; common 1 skill, legendary 3 | NEW | 3 | L | |
| Early Access weapon types: swords, bows, magic staves | NEW | 3 | L | #105; staves cast elemental attacks (fire, water, lightning) using Mana, fall back to weak melee hits at 0 Mana |
| Standard attacks cost Energy; skills and spells cost BOTH weapon durability AND Mana | NEW | 3 | M | #106, #242 |
| Mana system: NO auto-regen (restored via mana potions; artifact rings boost max Mana capacity) | NEW | 3 | M | #242 |
| No mid-combat weapon switching | NEW | 2 | S | Swap out of combat via inventory |
| Durability on weapons and armor ONLY (both break permanently at 0, repairable while damaged at Bram) | HAVE/EXT | 2 | M | #100, #101 |
| Armor in leather, metal, cloth; each boosts different stats (durability, attack, magic/skill output) | NEW | 2 | M | Exact numbers later |
| Equipment drops, duplicates common | NEW | 2-4 | S | |
Save rule: new state as optional fields, no version bump, old saves load with defaults.

## 5. Adventurers' Guild & Quests (#111, #245)
- Adventurers' Hall main storyline unlocks adventure/combat zones. NEW, iter 4.
- Adventurer Card with quest stats and 7 named ranks (replacing F-S and old 4 ranks; final rank names TBD pending owner pick). EXT, iter 4.
- Scripted NPC companion quests. NEW, iter 5.

## 6. Deep Dungeon & World (#108, #109, #244)
| Feature | Status | Iter | Size | Notes |
|---|---|---|---|---|
| Hand-built 3-floor dungeon with mini-boss | HAVE | - | - | #21 |
| Deep Dungeon: 20 procedural floors across 2 distinct biomes for Early Access | NEW | 4 | L | Defeat target monster/boss to spawn descent ladder |
| Mini-boss every 5th floor, main boss every 10th floor | NEW | 4 | M | Boss-locked reward chests |
| Functional elevators unlocked every 5 or 10 floors | NEW | 4 | S-M | |
| Ore/metal/gem mining nodes inside dungeon | NEW | 4 | S-M | Resource-gated by tool tier |
| Extra overworld biome (Black Forest) | NEW | 6 | L | At most one for v0.01 |
| World maps as full artwork on the tile grid | NEW | 6 | M | Collision from tile data |

## 7. Character, Cozy & Online
- Character customization: hair style/color, facial hair, skin tones, eyes (NEW, iter 6, #249; base creation HAVE #149).
- Pets. HAVE (#23).
- Tree cutting, wood. HAVE (#112/#235).
- Animals: barn, feeding, products; chickens give eggs, can be butchered for meat. NEW, iter 5, M-L.
- Food and potions (link cozy and action): food recovers HP and Energy plus low chance of hidden secondary buffs like speed boosts (EXT, iter 5, #248); potions brewed by Alchemist NPC (NEW, iter 3, #243).
- Cozy players may skip hardcore content (daily dungeon run, then home).
- Online-only game with OPTIONAL Google Play Games sign-in (#188; local-first save with cloud backup, link without silently overwriting).

## 8. Villagers and story
- NPC schedules, persona-driven AI dialogue, memory, gossip. HAVE (#41, #42, #44, #16).
- Multi-NPC stories, Stardew style. NEW, iter 6, L. One small arc first to prove the story/event system.

## 9. UI and look
- Top-left module: player icon, name, HP, energy. EXT (HP/energy HAVE), iter 1, S.
- Bottom toolbar for tools, toggle to open inventory. NEW, iter 1, M.
- Icon-based inventory (not text). NEW, iter 1-2, M. Icons by the owner or Raifer; placeholders until then.
- Environment effects per area (leaves/wind in town, creepy in dungeon, per-biome). NEW, iter 6, S-M each. High/medium quality only, off on low-end.

## 10. Art / Work split (#89)
Stardew-style cozy look mixed with medieval, adventure, fantasy. 16 px tiles, warm shared palette. See #89.
- Raifer owns Farming art/design.
- Owner (mrnp-dev) owns Market, Adventures, Combat, and the World Map sketch.

## 11. Constraints and blockers
- Early access before end of Dec 2026, built iteratively (#90).
- Online-only. AI provider/cost deferred by owner decision. #38 (move LLM key to secure server) must be done before any external release.
- #51 save edge cases; #46 embeddings blocked on provider decision.
- Low-end Android performance budgets apply to every feature.

## 12. Open decisions
- Decided (2026-12-06): weapons and armor break permanently at 0 (repairable while damaged at Bram); tools have NO durability (never break, upgrade Wood -> Stone -> Iron at Bram, cost Energy); skills/spells cost BOTH weapon durability AND Mana (no Mana auto-regen); art is delivered via repo PR.
- Final 7-rank Adventurer Card names (TBD pending owner pick), armor numbers, skill lists per weapon, biome names: later.

