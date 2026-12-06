# Item, Durability, Tier and Skill Model (design, #98)

Status: design only, for review before iteration 2. No code changes. All numbers below are **starting values in data tables**, not constants in logic.

## 0. Owner decisions (#90 comment, 2026-11-30; updated 2026-12-06)
- Weapons **and armor** break for good at 0 durability and are repairable while damaged at Blacksmith Bram. Tools have **no durability**, never break, upgrade **Wood -> Stone -> Iron** at Blacksmith Bram, and spend **Energy** per use (owner decision 2026-12-06).
- Repair cost (weapons and armor) scales with tier and how worn the item is.
- Skills cost **both weapon durability and Mana** (no Mana auto-regen; restored via mana potions).
- Materials for v0.01: cloth, leather, metal only.
- No enchanting of skills or weapons in v0.01.
- Common gear and weapons can always be bought (some need recipes). Rare items drop only in dungeons and other adventure maps.
- Five tiers (Common to Legendary) with skills 1/1/2/2/3, as in section 2.2.

## 1. Today (what this extends)
- `ItemCatalog` / `ItemDef`: consumables and materials (`ItemCategory` Seed, Herb, Potion, Material), stacked by id in `InventoryState`.
- Gear is only two integers, `weaponTier` and `armorTier` (`InventorySaveData`, v2), looked up in `ForgeCatalog` (`GearTierDef`: name, `Power`, `BonusHp`, `GoldCost`, materials). Tiers 0-3 are bought at Bram's forge and replace the old piece. There is no durability, no skills, no tools as items.

## 2. One item model

### 2.1 Types
`ItemKind` = Tool | Weapon | Armor (plus the existing stackables, which stay as they are). Gear items are **instances**, not stacks: each has its own durability and tier. Definitions are data (`GearDef`), instances are small saved records (`GearInstance`).

| Kind | Examples | Slot | Has durability | Breaks permanently |
|---|---|---|---|---|
| Tool | pickaxe, shovel, scythe, axe, hoe | tool belt | no | no (upgrades Wood -> Stone -> Iron at Bram) |
| Weapon | blade, later spear/bow/staff | weapon | yes | **yes** (owner confirmed) |
| Armor | jerkin, mail, robe | armor | yes | **yes** (owner decision) |

### 2.2 Tiers and skills
| Tier | Name | Skills granted | Notes |
|---|---|---|---|
| 1 | Common | 1 | |
| 2 | Uncommon | 1 | better stats |
| 3 | Rare | 2 | |
| 4 | Epic | 2 | |
| 5 | Legendary | 3 | |

- Rule: skills = `TierTable[tier].skillCount`, 1 for Common up to 3 for Legendary. The skill **buttons shown never exceed 4** (the HUD has 4 slots, #92). The model allows up to 4 so a later "bonus skill" (e.g. an enchant) fits; nothing in v0.01 grants a fourth.
- Skills belong to the weapon (a weapon definition lists `skillIds` in unlock order; tier decides how many are active). Armor and tools have no skill buttons.
- Mapping from today: forge tiers 0-3 become weapon tiers 1-4 (Rusty Blade = Common). Armor tiers likewise. Migration is a read-time mapping, see section 6.

### 2.3 Stats (all data)
Per `GearDef` base values, scaled by tier through a table:
- Weapon: `power` (attack damage), `skillPower` (multiplier for skill damage/effect), `durabilityMax`.
- Armor: `bonusHp`, `damageReduction`, `skillBonus` (adds to skill output), `durabilityMax`.
- Tool: `upgradeTier` (Wood/Stone/Iron) and `efficiency` / resource-gating tier (no `durabilityMax`).
- Final combat numbers stay in C# pure functions (as `CombatMath` today); the LLM never decides numbers.

### 2.4 Armor materials
Material is a property of the armor def and is a multiplier set on top of tier stats:

| Material | Durability | Attack | Skill/magic output | Role |
|---|---|---|---|---|
| Cloth | x0.8 | x1.00 | x1.20 | casters |
| Leather | x1.0 | x1.05 | x1.00 | balanced, mobile |
| Metal | x1.3 | x0.95 | x0.90 | tanks |

Starting numbers only (`ArmorMaterialTable`). "Boosting durability, attack, magic/skill" is read as: each material tilts those three; open question Q4.

## 3. Durability rules
- Each weapon and armor instance has `durability` 0..`durabilityMax`. Lost per use event, not per frame: weapon -1 per hit that lands, skill use costs **both** weapon durability (`skillDurabilityCost`, default 2) **and Mana** (no Mana auto-regen; restored via mana potions), armor -1 per hit taken.
- **Weapons:** at 0 the weapon **breaks permanently** and is removed. The player always keeps a fallback starter weapon (Common tier, effectively cheap to re-buy at Bram) so a fight can never soft-lock. Warning toast at 20% and at 5%.
- **Tools:** tools have **no durability** and never break; they spend **Energy** per use and upgrade **Wood -> Stone -> Iron** at Blacksmith Bram (no tool repair).
- **Armor:** at 0 it **breaks permanently** and is removed (owner decision, same as weapons). The same fallback applies: the Common starter armor can be re-bought at Bram, so the player is never left unarmored by a broken piece with no way back.
- No durability loss while idle, walking or talking. Raid is off and unaffected.
- Repair (weapons and armor while damaged) uses `repairCost = ceil(missing * costPerPoint[tier])`, never exceeds max, and Bram's repair UI shows the cost before confirming.

## 4. Save fields (optional only, no version bump)
Added to the existing farm/inventory save as optional fields; missing means "derive from today's tiers at full durability".
```
InventorySaveData (existing, unchanged fields kept)
  + List<GearInstanceData> gear      // null/empty on old saves
  + string equippedWeaponId, equippedArmorId   // empty on old saves
GearInstanceData { string id; string defId; int tier; int durability; int rolledSeed; }
```
- Old save with `weaponTier`/`armorTier` and no `gear`: on load, create instances from `ForgeCatalog` tier N at full durability; keep writing `weaponTier`/`armorTier` too so an older build still loads the save.
- Out-of-range values clamp (durability 0..max, unknown `defId` falls back to the starter piece). Same read-time clamping style as the energy field.
- Cloud copy carries the same optional fields; `AdoptCloud` reads them like the other optional fields.

## 5. How the HUD reads it (#93, #94)
Both read one pure API, no knowledge of save or catalog internals:
- `EquippedLoadout.Weapon` gives `GearInstance`; `GearRules.ActiveSkills(weapon)` returns up to 4 `SkillDef` (id, label, cooldown, cost, effect key) in slot order. The count is `TierTable[tier].skillCount`.
- **#94 skill buttons** bind slot i to `SkillSlots[i]` (the reserved anchors from #92). Slots beyond the active count stay hidden. Pressing calls `CombatManager.UseSkill(skillId)`; damage = `CombatMath.SkillDamage(weapon, armor, skill)`. Cooldowns are timestamps, no per-frame allocation (cached labels and arrays, refreshed on equip/durability change events only).
- **#93 multifunction Attack button** asks `GearRules.AttackAction(weapon)` for its mode (melee swing, later ranged/charge by weapon type) and stays in the Attack corner slot.
- Dodge is a fixed slot, not gear-dependent.
- Events: `Loadout.Changed` and `Durability.Changed` drive HUD refresh; nothing polls.

## 6. Migration and tuning
- Tables live in one data file per kind (`GearDefs`, `TierTable`, `ArmorMaterialTable`, `SkillDefs`); balance is edited there, logic is unchanged.
- No scene regeneration needed for data changes. Placeholder art and names are fine.

## 7. Open questions for the owner
1. **Tier names and count:** DECIDED (owner): five tiers, skills 1/1/2/2/3 as in section 2.2.
2. **Fallback weapon:** when a weapon breaks permanently, may the player always re-buy the Common one at Bram (cheap), or should a broken weapon really leave them weaponless until they craft one?
3. **Armor at 0 durability:** DECIDED (owner): breaks permanently, like weapons (section 3).
4. **Armor materials:** DECIDED for v0.01: only cloth, leather, metal (no ruin-iron or others). Open: are the proposed durability/attack/magic tilts what was meant by "boosting durability, attack, magic/skill output"?
5. **Tools at 0:** DECIDED (owner, 2026-12-06): tools have no durability, never break, upgrade Wood -> Stone -> Iron at Bram, and spend Energy per use.
6. **Repair price:** per missing point at Bram, scaled by tier (proposed), or flat per item? Can the player repair without going to Bram (kit item)?
7. **Skills:** DECIDED (owner, 2026-12-06): skills cost **both weapon durability and Mana** (no Mana auto-regen; restored via mana potions). Open: which skills per weapon type for v0.01, and the exact durability/Mana cost per use (durability proposed 2).
8. **Drops and enchants:** DECIDED: rare items drop only in dungeons and other adventure maps; no enchanting of skills or weapons in v0.01. Open: whether tiers come from drops, the forge, or both.
