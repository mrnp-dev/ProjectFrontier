# Game Design Document (GDD) - ProjectFrontier

> **Note (v0.01 beta):** the feature list and status are in [docs/FEATURES.md](FEATURES.md). Owner decisions for items: weapons and armor break for good at 0 durability; tools stop at 0 until repaired; repair cost scales with tier and wear; skills cost durability; materials are cloth, leather and metal only; no enchanting in v0.01; common gear is always buyable (some via recipes); rare items drop only in dungeons and adventure maps. Details in [docs/ITEM_MODEL.md](ITEM_MODEL.md).

- **Working Title:** ProjectFrontier
- **Setting:** Cozy High-Fantasy Frontier (Oakhaven Village)
- **Genre:** 2D Pixel-Art Life-Sim Action-RPG with Reactive LLM NPCs
- **Perspective & Aesthetic:** Top-down 2D pixel art (`480x270 @ 16 PPU`), warm hearth-lit frontier timber & meadow palette

---

## 1. High Concept

You are a newcomer rebuilding a small homestead on the edge of **Oakhaven**, a cozy high-fantasy frontier settlement bordering monster-haunted ruins. Days flow between tending your farm, taking Adventurers Guild bounties, delving into nearby dungeons, and befriending—or antagonizing—five strong-willed villagers whose AI-driven conversations and behind-the-scenes gossip reshape the town's fate when raids strike.

---

## 2. World & Vertical Slice Map

The vertical slice compresses the full game fantasy into four walkable, interconnected zones:

1. **Homestead / Farmstead (West):** Small tillable crop plot, storage/crafting bench, and pet pen.
2. **Oakhaven Village Square (Center):** Central hearth brazier, four timber cottages, Bram's Forge, Mira's Tavern, and Pip's Herb Stall. *(Implemented: hearth square ringed by Mira's Tavern (NW), the Guild Hall (NE, standing in for the North/East hall until that zone exists), Bram's Forge (SW), and Pip's cottage + herb stall (SE); Lyra holds the square.)*
3. **Adventurers Guild Hall (North/East):** Quest board, rank ledger, and Captain Aldric's briefing desk.
4. **Frontier Ruins Entrance (East/South):** Portal into **1 Dungeon Biome (3 procedural floors + 1 mini-boss)**. *(Implemented in #21: a mossy stone gate at the east end of the village road leads to the Frontier Ruins: three seeded floors per day (BSP rooms + drunkard-walk passages + flood-fill check), stairs down on floors 1-2, and on floor 3 the Sunken Hall arena of the Mossback Warden. A waystone home stands at every arrival point; leaving for any reason, including a knockout or nightfall, keeps all progress. Combat and loot arrive with #22.)*
   *(#22: real-time sword combat — a three-swing chain (the third hits harder), a dodge roll with invulnerability frames, Moonmint Salves as heals, light hitstop and screen shake. Enemies: **Mossling** (melee lunge), **Rubble Beetle** (telegraphed charge) and **Sporecap** (keeps its distance, lobs slow spores); every attack has a visible wind-up and no enemy follows far from where it spawned. The **Mossback Warden** slams when you're close (a ring marks where) and fans spores when you keep away, getting a little quicker below 40% HP. Loot (Ruin Iron, Moss Hide, Beetle Shell, Spore Sac, Ruin Idol, Warden Heartstone, gold) and two chests per floor go straight into your bag, so a knockout only sends you home to bed — nothing is lost. Lyra comes along as an ally when she's a Friend or Lover (toggle at the ruins gate).)*

---

## 3. Core Gameplay Loops

### A. Milestone 1 Technical-Floor Harness *(Implemented in `c0f4cfb`)*
Used to validate controls, feel, UI, audio, and mobile rendering before layering full RPG systems:
- **Objective:** Collect **5 Lantern Shards** scattered around Oakhaven Square before the **90-second dusk timer** expires to light the village hearth.
- **Villagers:** Originally two placeholders (`Elder Rowan`, `Scout Mira`); replaced in #11 by the 5-NPC cast below, with proximity speech-bubble indicators and a scripted greeting chatbox (Mira awards a bonus shard).
- **State Flow:** `Title -> Running -> Paused / Settings -> Won or Lost -> Instant Restart`.

### B. Target Daily Loop *(Milestone 2 & 3)*
```text
Morning (Farm & Town) -> Midday (Guild Quests / Dungeon Delve) -> Evening (Tavern & Gossip Exchange) -> Night (Sleep & Day Summary)
```
- **Morning:** Water/harvest crops, feed pets, craft potions with Pip, upgrade gear with Bram, check Guild bounties with Aldric.
- **Midday:** Explore dungeon floors, fight enemies in snappy 2D real-time combat, collect ore/relics/monster drops.
- **Evening:** Visit the tavern or town square; chat with NPCs through the hybrid chatbox. NPCs sharing schedule spots exchange their top active rumors.
- **Day 5 Climax (Town Raid):** Frontier raiders assault Oakhaven. Your combat preparation, farm/potion supplies, and **social standing with the cast** determine how the town defends itself.

---

## 4. The Frontier NPCs (Vertical Slice Cast)

Depth over breadth: every villager is anchored to a gameplay system AND a web of social trust/rivalry.

> **Cast size (user-approved exception, #36):** the vertical slice originally capped the cast at 5 NPCs. It now has **8**: the original five plus three raid adventurers (Tobin, Cassian, Greta) whose personalities change how they fight in the town raid (#24).

| NPC | Role | Gameplay System Tie-In | Personality & Arc Hooks |
|---|---|---|---|
| **Bram** | Blacksmith | Weapon/armor forging & dungeon-ore upgrades *(#22: the FORGE counter in front of his forge — blade tiers Rusty → Ruin-Iron → Mossbane → Warden's Edge, armour Padded → Shellback → Ruinforged; gold + ruins loot, cheaper as a friend; he also buys loot)* | Proud, blunt craftsman. Deeply offended if his work is mocked; fiercely loyal once respected. |
| **Mira** | Tavern Keeper | Social hub, rumor broker, meals/morale buffs | Warm, observant gossip central. High trust from most villagers; what Mira believes spreads fast. |
| **Captain Aldric** | Guild Master | Adventurers Guild bounties, rank progression, raid defense | Disciplined veteran balancing frontier safety against scarce supplies. Values reliability and courage. |
| **Lyra** | Rival Adventurer | Competitive quests, dungeon co-op partner, romance/rivalry arc | Arrogant, sharp-tongued rival. Can evolve into your worst enemy, strongest dungeon ally, or lover. |
| **Pip** | Herbalist & Beast-Keeper | Farming seeds, alchemy/potions, tameable pets | Gentle, eccentric caretaker who notices kindness to creatures and brings sustainable buffs to the homestead. |
| **Tobin** | Jittery Crossbowman (the Coward) | Raid adventurer | Capable shot who scares easily; panics without encouragement, steadies when someone believes in him. Remembers who mocked his fear. |
| **Cassian** | Glory-Seeking Duelist (the Show-off) | Raid adventurer | Vain, reckless duelist who lives for an audience; overextends to look good and ignores orders unless flattered. Rival to Lyra. |
| **Greta** | Old Shieldbearer (the Steady Veteran) | Raid adventurer | Calm veteran of thirty raids; hard to rattle and never reckless, but her old arm hits soft. Steadies frightened fighters. |

**Persona cards** live as `NpcPersona` ScriptableObjects in `Assets/Data/Personas/` (`Bram`, `Mira`, `Aldric`, `Lyra`, `Pip`, `Tobin`, `Cassian`, `Greta`): id, name, role, home spot, gameplay tie-in, personality, speech style, hooks, and 2 scripted greeting lines. `NpcPersona.ToPromptCard()` (via `PersonaCardFormatter`) renders the persona block for the LLM turn (#13); every shipped card is checked by an EditMode test to stay under 180 estimated tokens and the full turn under the 500-token input budget. The scene builder seeds missing cards from `NpcPersonaSeeds` and never overwrites Inspector edits.

| NPC | Home spot | Signature look | Speech style |
|---|---|---|---|
| Bram | Forge (SW) | Bald, ember-ginger beard, leather apron | Short, gruff, forge metaphors |
| Mira | Tavern (NW) | Auburn bun, wine dress, cream apron | Warm, teasing, calls you "love" |
| Captain Aldric | Guild Hall (NE) | Crested steel helm, navy cape, breastplate | Clipped, military, "recruit" |
| Lyra | Village square | Platinum ponytail, violet jerkin, bandolier | Smug, turns everything into a bet |
| Pip | Herb stall (SE) | Leaf hat, olive robe, satchel | Soft, rambling, talks to herbs |
| Tobin | Guild Hall | Oversized dented pot helm, mustard gambeson, crossbow | Nervous, stammering, asks if it's safe |
| Cassian | Village square | Plumed crimson hat, golden curls, doublet and rapier | Grand, theatrical, "my admirer" |
| Greta | Guild Hall | Grey side braid, eyepatch, moss cloak, round shield | Dry, few words, "young one" |

### Raid adventurer schedules (#36)

| NPC | Morning | Midday | Evening | Night |
|---|---|---|---|---|
| Tobin | Guild Hall | Herb Garden (salves) | Tavern | Guild Hall |
| Cassian | Square (duels for a crowd) | Guild Hall (quest board) | Square | Tavern |
| Greta | Guild Hall (drills) | Forge (shield repairs) | Square (keeps watch) | Guild Hall |

Evening hubs for gossip are now Tavern (Bram, Mira, Aldric, Tobin) and Square (Lyra, Pip, Cassian, Greta); no spot ever holds more than its 4 standing slots.

### Raid personality profiles (#36, consumed by the raid in #24)

Data rows in `AdventurerRoster` (`Assets/Scripts/Raid/`), rules in `RaidMoraleRules`. Morale runs 0-100; frightening events (ally down -12, heavy hit -8, big enemy -10) scale by the fear multiplier, glory events (enemy slain +6, wave cleared +8) by the pride multiplier. Below the panic line an adventurer flees or freezes, ignores orders and deals half damage; above the reckless line they deal 1.3x damage but take 1.25x. Starting morale gets a small bonus from the player's standing: ±5 at most (trust + respect, plus 1 for Friend/Lover or -1 for Enemy), so gossip that moved those axes counts too.

| Adventurer | Start | Fear x | Pride x | Encourage | Taunt | Flatter | Panic below | Reckless above | Orders | Damage |
|---|---|---|---|---|---|---|---|---|---|---|
| Tobin (Coward) | 40 | 1.8 | 0.8 | +18 | -12 | +6 | 30 | never | follows | 1.0 |
| Cassian (Show-off) | 75 | 0.6 | 1.6 | +4 | +8 | +15 | 15 | 80 | only after flattery | 1.2 |
| Greta (Steady Veteran) | 70 | 0.5 | 0.5 | +5 | 0 | 0 | 10 | never | follows | 0.75 |
| Aldric (Captain) | 80 | 0.5 | 0.7 | +5 | -2 | -2 | 10 | never | follows | 1.1 |
| Lyra (Rival) | 70 | 0.8 | 1.3 | +6 | +5 | +8 | 20 | 90 | follows | 1.15 |

In practice: one fallen ally sends Tobin into a panic and one encouragement brings him back; one kill makes Cassian reckless; Greta stays steady through a whole bad wave. Bram, Mira and Pip support the defense and don't fight.

---

## 5. LLM Conversation & Relationship Design

### Hybrid Chatbox UX
To stay effortless on touchscreens while preserving open-ended expression:
- **2-3 Quick-Reply Chips** generated dynamically with each NPC turn (e.g., *Apologize sincerely*, *Tease about the blade*, *Ask about the ruins*).
- **Free-Text Input Bar** always available for custom player messages.
- **Brevity Rule:** Every NPC reply is strictly **1-2 short sentences (~25 words)** to keep reading snappy on mobile screens and minimize token usage.

### Multi-Axis Relationships
Instead of a single flat affection bar, C# tracks bounded relationship axes per NPC (e.g., **Trust**, **Affection**, **Respect/Rivalry**) that resolve into clear relational states:
- **Enemy:** Refuses discounts/quests, spreads hostile rumors, may hide or actively sabotage/betray during a raid.
- **Neutral:** Standard shop rates and guarded dialogue.
- **Friend:** Discounts, rare crafting/quest unlocks, fights alongside you during town raids.
- **Lover:** Deep personal arc, unique home/raid support moments, high mutual defense priority.

**Implemented tuning (`Social/RelationshipRules.cs`):** each axis is an int in `[-100, 100]`, starting at 0.

| State | Enter when | Notes |
|---|---|---|
| Enemy | Trust <= -40 **or** Affection <= -50 | Hostility overrides everything else |
| Friend | Trust >= 35 **and** Affection >= 25 **and** Respect >= -30 | No friendship without at least grudging respect |
| Lover | Affection >= 75 **and** Trust >= 60 **and** Respect >= -30 | |
| Neutral | otherwise | |

- **Hysteresis:** an NPC keeps their current state until the axes fall 8 points past its entry line, so values near a threshold don't flicker.
- **One rank per update:** state moves at most one step along Enemy -> Neutral -> Friend -> Lover per change.
- **Per-update caps:** LLM turn ±5 per axis, gossip ±5, scripted game rules ±25. With these caps, LLM turns alone take at least 7 turns to move a stranger to Friend.
- **First meeting:** the first time you finish a villager's greeting gives Trust +2 and Affection +1, once per save.

### Online-only (#37)
The villagers' voices come from the AI, so ProjectFrontier needs the internet to play. On launch the game checks the
connection, sign-in and the AI before the title can start ("Connect to the internet to play" + Retry). A brief blip
mid-conversation is invisible: the villager answers with one of their built-in lines and the next turn is live again.
If the connection is gone for more than ~12 seconds, the game pauses behind "Reconnecting..." (the day clock and
timers stop) and resumes on its own when the connection is back. There is no offline mode.

### C# Authority Over Game Rules
The LLM generates **personality, dialogue, mood, and suggested small deltas**, while **C# enforces all state rules, clamps per-turn deltas, checks inventory/gold/quest state, and triggers unlocks**. An LLM cannot hallucinate free legendary weapons or jump an NPC from Enemy to Lover in one turn.

---

## 6. Gossip & Bias Engine (Zero-Token Social Simulation)

NPC-to-NPC gossip runs deterministically in C# so the village feels alive between conversations at **zero LLM token cost**:

1. **Hidden Trust Matrix:** Every ordered pair `(Listener, Speaker)` has a trust weight in `[0.0, 1.0]`. Example: Bram trusts Mira (`0.8`), distrusts Lyra (`0.2`).
2. **Rumor Generation:** Notable player actions (insulting Bram's craft, saving Pip's beast, outscoring Lyra on a bounty, failing a Guild contract) instantiate a `Rumor`:
   ```json
   { "source": "Bram", "tag": "insulted_craft", "valence": -0.6, "strength": 0.8, "expiresDay": 6 }
   ```
3. **Daily Co-Location Exchange:** At the end of each day (or evening tavern overlap), NPCs sharing a schedule spot exchange their highest-strength active rumor.
4. **Deterministic Bias Shift:**
   ```text
   biasDelta = rumor.valence * listenerTrustInSpeaker * rumor.strength
   ```
   The listener's Trust/Affection toward the player shifts immediately in C#, and the rumor is stored in the listener's active rumor slot until `expiresDay`.
5. **Single-Line Prompt Injection:** The next time the player talks to that listener, one compact line is injected into their prompt:
   > `RUMOR: Bram says player mocked his smithing (you mostly believe Bram).`

Result: The player visibly experiences consequences across town—like Mira questioning why you picked a fight with Bram—within ~15 extra input tokens.

---

## 7. Interconnected Systems (Milestone 3)

| System | Feeds Into | Fed By |
|---|---|---|
| **Farming & Crafting** | Herbs, healing/buff potions, town raid supplies | Seeds & tips from Pip, gold from Guild quests |
| **Dungeon Combat** | Ore, monster drops, relics, combat XP | Potions from Farm, weapons from Bram, companions (Pets / Lyra) |
| **Adventurers Guild** | Gold, rank unlocks, raid intel, structured goals | Dungeon clears, town reputation with Aldric |
| **Pets** | Combat assist, gathering perks, cozy charm | Care & taming items via Pip, farm crops |
| **Town Raids (Day 5)** | Town survival, major reputation swings, endgame test | Gear (Bram), potions (Farm/Pip), NPC loyalty (Gossip & Chat) |

### Pets (#23)

- **Taming via Pip.** At the herb stall, Pip offers two beasts: the **Fernfox** (Guardian: 60G + 3 Moonmint, favourite Sunpetal) and the **Thistlehog** (Forager: 45G + 2 Sunpetal, favourite Emberroot). The fee uses Pip's standing price (friends pay less). Pip refuses while she's an Enemy. You can have one companion at a time, and taming is all or nothing.
- **Care at the homestead pen.** Herbs from the farm add fullness (Moonmint 30, Sunpetal 40, Emberroot 60). Fullness drops by 35 per in-game day, including offline catch-up, capped at 10 days. Feeding gives bond once per day (+6, or +10 with the favourite herb), and a ruins run together gives +3 once per day. **Cozy rule:** hunger never hurts, kills or drives the pet away, and bond never drops. A hungry pet (under 25) just naps in the pen until you feed it. Bond level is LV1 at 0, LV2 at 40 and LV3 at 80.
- **Follow and assist.** A fed pet that's set to follow trails you through the homestead and village. It paths with the shared `FrameBudgetedNavQueue`/A* nav grid and steers directly in the open meadow. Each day it digs up 2 finds (+1 for Foragers, + upgrade bonus) from seeded dig spots: seeds and herbs, and rarely ruin iron for Foragers. In the ruins it fights with the #22 ally AI (Guardian → Fight, Forager → Hold; low HP → back off) on the spatial hash Ally layer. If it's knocked out, it trots home to the pen for the rest of the run with no penalty.
- **Upgrades** come from ruins loot and need bond: Woven Collar (LV1, 2 Moss Hide, 40G), Iron-Studded Collar (LV2, 4 Ruin Iron + 2 Beetle Shell, 90G) and Heartstone Charm (LV3, Warden Heartstone + Ruin Idol, 160G). Each adds damage, HP and forage finds.
- **Saves.** Pet state is stored in the farm save (local + Cloud Save). Older saves load as "no pet yet".

---

## 8. Art & Audio Direction

### Visual Style (`480x270 @ 16 PPU`)
- **Crisp Pixel World:** 16 pixels per unit, `FilterMode.Point`, Mipmaps OFF, MSAA OFF, pixel snapping enabled (`UnityEngine.Rendering.Universal.PixelPerfectCamera`, `CropFrame.None` so every Android aspect ratio fills cleanly without black bars).
- **Native-Resolution UI:** `Screen Space - Overlay` uGUI Canvas so dialogue text, quick-reply chips, and buttons stay razor-sharp on 1080p+ phones.
- **Cozy Frontier Palette (`FrontierPalette.cs`):** Warm Hearth Gold, Cream Parchment, Meadow Moss, Frontier Teal, Timber Dark, Terracotta roofs, Slate UI panels, and Brass borders.
- **Character Presentation:** Procedural squash/stretch, walk bob, foot stride, scarf sway, and idle breathing (`CharacterMotion2D`), plus crisp pixel-art talk bubbles rather than blurry low-res world text.

### Audio Direction
- Cozy acoustic/folk-inspired ambience and snappy tactile feedback (shard chimes, UI clicks, milestone triads, combat hits).
- Milestone 1 uses lightweight **22,050 Hz procedural PCM synthesis (`SynthAudioManager`)** with pause-menu volume ducking; production assets will follow mobile audio budgets (mono 22.05 kHz SFX, Vorbis-streamed ambience/music, <= 3 AudioMixer levels, no Master Reverb).
