# Features document: ProjectFrontier v0.01 beta

Status key: HAVE = built and merged, NEW = not built, EXT = extends an existing system. Iter = dev iteration (see #90). Size S/M/L is a rough PM guess. Raid is on hold (#86). Art needs are in #89. Original brainstorm: #88.

## 1. Core loop
Cozy, low-pressure, Stardew-inspired, online-only with AI villagers, for low-end Android. Players can be cozy, adventure, or action; one shared save. Farm and fight both earn money.
- Farm loop: plant, grow (grows offline via timestamp catch-up), sell, buy seeds. HAVE (#19).
- Energy bar: drains on farming/fighting, slows at zero, sleep refills. HAVE (#69).
- Day cycle, NPC schedules. HAVE.

## 2. Economy
| Feature | Status | Iter | Size | Notes |
|---|---|---|---|---|
| Regular market (crops, everyday goods) | HAVE | - | - | |
| Black market (buys dungeon/adventure loot) | NEW | 4 | S-M | Plain shop; no crime/reputation system for now |
| Blacksmith Bram: craft gear from ore, monster parts, relics | EXT | 2 | M | Already upgrades gear |
| Blacksmith repair (tools and gear) | NEW | 2 | M | Tools at 0 stop working until repaired; repair cost scales with tier and wear |
| Build homes/structures (barn etc.) | NEW | 5 | M-L | NPCs take build and chore jobs for pay; money sink |
| Adventure/guild quests pay money | EXT | 4 | S | Guild exists (#20); new targets |

## 3. Combat and gear
| Feature | Status | Iter | Size | Notes |
|---|---|---|---|---|
| Touch combat, enemies, loot, ally Lyra | HAVE | - | - | #22 |
| Combat buttons that do not block the view | NEW | 1 | S-M | Bottom-right currently blocks view; layout proposal by dev, owner checks on phone |
| Attack button multi-function: pick up, use held tool, attack | NEW | 1 | S-M | Context-based |
| Dodge button | EXT | 1 | S | |
| Skill buttons (max 4) shown only for equipped weapon's skills | NEW | 3 | M | |
| Weapon tiers common to legendary; common 1 skill, legendary 3 | NEW | 3 | L | |
| Weapon types: sword, bow, one magic first; dagger, crossbow later | NEW | 3 | L | |
| Durability on weapons, armor, tools | NEW | 2 | M | Tools: stop working at 0 until repaired at blacksmith. Weapons and armor break for good at 0 (owner decision) |
| Armor in leather, metal, cloth; each boosts different stats (durability, attack, magic/skill output) | NEW | 2 | M | Exact numbers later |
| Equipment drops, duplicates common | NEW | 2-4 | S | |
Save rule: new state as optional fields, no version bump, old saves load with defaults.

## 4. World
| Feature | Status | Iter | Size | Notes |
|---|---|---|---|---|
| Hand-built 3-floor dungeon with mini-boss | HAVE | - | - | #21 |
| Procedural dungeons, unique each run, bosses, deeper = better loot | NEW | 4 | L | Tile-based generator |
| Dungeon biomes by depth (Stardew-mines style) | NEW | 4 | L | Own tileset, monsters, boss each |
| Extra overworld biome (Black Forest) | NEW | 6 | L | At most one for v0.01 |
| World maps as full artwork on the tile grid | NEW | 6 | M | Collision from tile data |

## 5. Cozy side
- Pets. HAVE (#23).
- Tree cutting, wood. NEW, iter 5, S-M.
- Animals: barn, feeding, products; chickens give eggs, can be butchered for meat. NEW, iter 5, M-L.
- Food and potions (link cozy and action). NEW, iter 5, M.
- Cozy players may skip hardcore content (daily dungeon run, then home).

## 6. Villagers and story
- NPC schedules, persona-driven AI dialogue, memory, gossip. HAVE (#41, #42, #44, #16).
- Multi-NPC stories, Stardew style. NEW, iter 6, L. One small arc first to prove the story/event system.

## 7. UI and look
- Top-left module: player icon, name, HP, energy. EXT (HP/energy HAVE), iter 1, S.
- Bottom toolbar for tools, toggle to open inventory. NEW, iter 1, M.
- Icon-based inventory (not text). NEW, iter 1-2, M. Icons by the owner or Raifer; placeholders until then.
- Environment effects per area (leaves/wind in town, creepy in dungeon, per-biome). NEW, iter 6, S-M each. High/medium quality only, off on low-end.

## 8. Art
Stardew-style cozy look mixed with medieval, adventure, fantasy. 16 px tiles, warm shared palette. See #89.

## 9. Constraints and blockers
- Early access before end of Dec 2026, built iteratively (#90).
- Online-only. AI provider/cost deferred by owner decision. #38 (move LLM key to secure server) must be done before any external release.
- #51 save edge cases; #46 embeddings blocked on provider decision.
- Low-end Android performance budgets apply to every feature.

## 10. Open decisions
- Decided: weapons break for good; art is delivered via repo PR.
- Armor numbers, skill lists per weapon, biome names: later.

