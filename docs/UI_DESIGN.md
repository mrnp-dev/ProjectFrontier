# ProjectFrontier UI Design Plan (epic #197, step 2)

Status: **proposal, awaiting owner approval.** Design only; no game code, assets, fonts or text from Stardew Valley are in this repo. We copy layout patterns, flow and feel only. All art stays original or Raifer's.

Current-state screenshots were captured in the Unity Editor (Play mode, Xvfb, software GL) at 1560x720 (~20:9) and 1280x720 (16:9). Layout judgements come from vision-model descriptions of the captures, not human review. No real phone, notch or Device Simulator run yet.

## 1. Stardew research (reference links only)

Official/community sources only; nothing copied. Notes are the pattern we borrow. Wiki pages exist for the topics below; the wiki has no dedicated pages for the title screen, character creation, pause frame or dialogue box, so for those use the official store page screenshots.

| Stardew element | Source | Pattern to borrow |
|---|---|---|
| Title screen, character creation, dialogue box, shops (screenshots) | https://store.steampowered.com/app/413150/Stardew_Valley/ , https://www.stardewvalley.net | Title: big logo over a scenic backdrop, small stack of 3-4 plain buttons (New / Load / Co-op / Exit). Creation: one framed panel, name field, appearance choices as arrow pickers with a live preview of the farmer, OK button bottom-right. Dialogue: bottom-docked wide box, portrait in a framed square to one side, speaker name, text typed out, tap to advance. |
| Toolbar / hotbar | https://stardewvalleywiki.com/Inventory , https://stardewvalleywiki.com/Tools | One row of 12 slots at bottom-centre, wooden frame, icon per item, selected slot highlighted, count in corner. Ours: 5-6 slots on phone. |
| Clock, date, gold | https://stardewvalleywiki.com/Time , https://stardewvalleywiki.com/Gold | One compact box top-right: day/date, a dial or time text, gold on a separate line inside the same box. |
| Energy and health | https://stardewvalleywiki.com/Energy , https://stardewvalleywiki.com/Health | Thin vertical bars bottom-right, icon-labelled, number on press; health bar only shows when hurt. |
| Game menu with tabs (inventory, skills, social, map, options, exit) | https://stardewvalleywiki.com/Skills , https://stardewvalleywiki.com/Friendship , https://stardewvalleywiki.com/Social , https://stardewvalleywiki.com/Options , https://stardewvalleywiki.com/Collections | One big parchment frame; tab icons along the top; content swaps below; close with a button or the menu key. |
| Quests / journal | https://stardewvalleywiki.com/Quests | List page in the same frame. |
| Shops and chests | https://stardewvalleywiki.com/Pierre%27s_General_Store , https://stardewvalleywiki.com/Chest , https://stardewvalleywiki.com/Shipping | Two grids: stock above, player inventory below; tap to move. Sell-box uses the same grid. |
| Panel and button style, fonts | Store page screenshots above | Warm wood frame with a lighter parchment fill and dark brown text; buttons are the same wood with a light highlight edge and a darker pressed state; a pixel font at integer sizes. We do not reuse the font or textures. |
| Controls, tap feedback | https://stardewvalleywiki.com/Controls | Hover/pressed colour change and small sound on every button. Phone: pressed state replaces hover. |

Not verified: I did not open each wiki page for detail beyond confirming the URLs resolve; notes reflect general knowledge of the game, and the owner should confirm any specific detail they care about.

## 2. Stardew screen to our screen, with phone adaptations

| Stardew | Our screen | Adaptation |
|---|---|---|
| Title screen | Home (`HomeScreenHud`) | Logo panel plus 3 buttons: PLAY (was CONTINUE), SETTINGS, QUIT. Drop the "Online" caption into a small status chip in the corner. Solid dim scrim behind the buttons so village art does not bleed through the text. |
| Load game list | Save slots | Three slot cards (parchment) with farmer name, day, look preview, and an explicit delete. Local-only slot 4 labelled "Offline". |
| New farmer | Character creation | Left: live preview. Right: Name field, Look arrows. Bottom row: BACK left, CREATE right. Uses both sides of a 20:9 screen instead of one narrow column. |
| World/map | Map select | Three location cards; locked ones shown greyed with "Coming soon". |
| Toolbar | Hotbar | Keep at bottom-centre, 5 slots plus BAG as the 6th. Icons not text. |
| Clock/gold box | Top-right info box | Day, time, gold in one framed box; PAUSE button beside it. |
| Energy/health | Status bars | One compact cluster top-left (name chip, HP, energy). |
| Game menu with tabs | Pause menu | Tabs: Resume (default), Settings (graphics, audio, left-hand layout), Account, Quit to title. One tab visible at a time so the frame no longer needs a tall scroll of rows. |
| Quest log | Quest line plus Guild panel | Move the quest line out of the HUD into a small tracker chip; full list in Guild. |
| Dialogue box | Hybrid chatbox | Bottom-docked box with portrait square and name; quick-reply chips above the keyboard. |
| Shop / chest | Farm and guild panels | Same two-grid layout, large cells. |

Phone rules for every screen:
- Touch targets at least 48 dp (about 9 mm); at our 480x270 reference this is about 44 units on the short side. Spacing between targets at least 8 units.
- Safe area: all interactive elements and text stay inside `Screen.safeArea` (notch on the long edge, gesture bar at the bottom). Backgrounds and scrims may bleed to the edges.
- Test both 20:9 and 16:9. Anchor HUD clusters to corners with safe-area insets, never to fixed pixel offsets.
- Left-hand layout mirrors the movement/action clusters.

## 3. Style guide

**Palette.** Reuse `FrontierPalette` (already the single source). UI assignments:

| Role | Colour |
|---|---|
| Panel frame (wood) | TimberDark `#6E4B35`, highlight TimberWarm `#8C6244` |
| Panel fill (parchment) | CreamParchment `#F4ECD8` |
| Text on parchment | InkDark `#1A1F24` |
| Text on wood/dark | CreamParchment |
| Accent / titles | HearthGold `#F0B94D` |
| Primary button | FrontierTeal `#3E9B95` |
| Border / divider | BrassBorder `#9E8254` |
| Warning / destructive | DuskAlert `#D9534F` |
| Dark scrim | InkDark at 70-80% alpha |

Today panels are flat slate (`SlatePanel`) with no borders; moving to wood-and-parchment is the main visual change.

**Font.** Pixelify Sans, SIL Open Font License 1.1 (free for commercial use and embedding; keep the OFL text with the font in the repo). Source: https://fonts.google.com/specimen/Pixelify+Sans . Alternatives considered: Silkscreen (OFL 1.1, small caps only, good for headings) and Press Start 2P (OFL 1.1, hard to read in sentences). Plan: Pixelify Sans for all text, Silkscreen optional for the logo/headings. Sizes at integer multiples (16, 24, 32 reference units), no smoothing. Needs a TMP font asset generated with Latin characters. Currently the project uses TMP's default Liberation Sans, a smooth sans, which is why the UI reads inconsistent with the pixel art. Licence is taken from the Google Fonts listing; re-check the bundled OFL.txt when added.

**Panel and button kit.** 9-slice sprites, original art (Raifer if the owner agrees, otherwise procedural per the project rule):
- Panel: 2px outer dark edge, 3px wood frame, parchment fill, 1px inner shadow. Border 8 units.
- Button: wood face, light top edge, dark bottom edge; pressed = shifted 1px down, darker. Variants: primary (teal), secondary (wood), danger (red).
- Slot: inset square with dark inner border; selected = gold outline.
- Tab: wood tab on top of the panel, active tab matches the parchment.
- Bar: dark trough, coloured fill, 1px highlight; label icon at left.

**Spacing.** 4-unit grid. Panel padding 8, gap between buttons 8, section gap 16, minimum button 44 tall by 96 wide. Screen margin inside safe area: 8.

## 4. HUD declutter proposal

Current HUD (from the capture): 4 clusters; top-left is 3 stacked layers (name, quest, bar, time, rank and a GUILD button), the debug overlay sits on top of it, GFX toggle and a duplicate BAG button sit top-right, a toolbar at bottom.

| Today | Proposal |
|---|---|
| Debug perf overlay on top of the HUD (Editor/dev default) | Off by default; opt-in from Settings or a dev-only build flag |
| `GFX: HIGH` button on the HUD | Move to Pause > Settings |
| BAG button top-right and BAG slot in hotbar | Keep one: the hotbar slot |
| Quest line text + rank/XP text + day/time + HP stacked | Top-left: name, HP, energy only. Top-right: one clock/day/gold box + PAUSE. Quest becomes a small chip below; rank/XP moves into the Guild panel |
| GUILD button in HUD | Show on a context icon when near the guild, or in Pause |
| Hotbar with text labels, blank slot 4 | Icons, no blank slots, six cells max |
| Joystick and action buttons | Unchanged position; honour left-hand layout and safe area |

Result: three clusters (top-left status, top-right clock/pause, bottom hotbar + controls) instead of four-plus-overlaps.

## 5. Current screens vs proposed layout (key screens)

Current captures are on the `pr-assets` branch under `issue-197/`: `cur_home_20x9.png`, `cur_creation_20x9.png`, `cur_hud_20x9.png`, `cur_pause_20x9.png` (plus `_16x9` versions). The remaining screens (slots, map) were captured too and checked, and are not attached.

Current screens (20:9 / 16:9): Home [20:9](https://github.com/mrnp-dev/ProjectFrontier/blob/pr-assets/issue-197/cur_home_20x9.png?raw=true) [16:9](https://github.com/mrnp-dev/ProjectFrontier/blob/pr-assets/issue-197/cur_home_16x9.png?raw=true), Creation [20:9](https://github.com/mrnp-dev/ProjectFrontier/blob/pr-assets/issue-197/cur_creation_20x9.png?raw=true) [16:9](https://github.com/mrnp-dev/ProjectFrontier/blob/pr-assets/issue-197/cur_creation_16x9.png?raw=true), HUD [20:9](https://github.com/mrnp-dev/ProjectFrontier/blob/pr-assets/issue-197/cur_hud_20x9.png?raw=true) [16:9](https://github.com/mrnp-dev/ProjectFrontier/blob/pr-assets/issue-197/cur_hud_16x9.png?raw=true), Pause [20:9](https://github.com/mrnp-dev/ProjectFrontier/blob/pr-assets/issue-197/cur_pause_20x9.png?raw=true) [16:9](https://github.com/mrnp-dev/ProjectFrontier/blob/pr-assets/issue-197/cur_pause_16x9.png?raw=true)

Proposed layouts (wireframes, not final art):

```
HOME (20:9)                                   CREATION
+----------------------------------------+    +----------------------------------------+
| [status chip]                  v1.0    |    |  CREATE YOUR FARMER                    |
|                                        |    |  +---------+   Name [ Tap to type... ]  |
|            P R O J E C T               |    |  | preview |   Look  <  [tan]  >        |
|             FRONTIER                   |    |  |  (live) |                            |
|        [   PLAY       ]                |    |  +---------+                            |
|        [   SETTINGS   ]                |    |  [ BACK ]                    [ CREATE ] |
|        [   QUIT       ]                |    +----------------------------------------+
+----------------------------------------+

HUD (20:9, inside safe area)                  PAUSE (tabbed)
+----------------------------------------+    +----------------------------------------+
| [Farmer] HP === EN ===     [Day3 07:10 |    |  [Resume][Settings][Account][Quit]     |
| [quest chip]               115G  PAUSE]|    |  +-----------------------------------+ |
|                                        |    |  | active tab content (one screen)   | |
| (joystick)                  (actions)  |    |  | e.g. Settings: preset row,        | |
|           [hotbar x5][bag]             |    |  | music, sfx, left-hand toggle      | |
+----------------------------------------+    |  +-----------------------------------+ |
                                               |                      [ RESUME ]        |
                                               +----------------------------------------+
```

## 6. Proposed build order (one screen per PR)

Each PR: run the game, before/after screenshots at 20:9 and 16:9, `pf-compile-check`, EditMode tests for pure logic.

0. **UI kit** (no screen migrated): TMP pixel font asset + OFL file, 9-slice panel/button/slot/tab/bar sprites, `UiKit` style helpers, safe-area root component. Carry-over (3): add the EditMode test for `MenuPages.GameplayHudVisible` here.
1. **Home**: new panel/buttons/font, scrim, status chip.
2. **Save slots + Character creation + Map** (kept as one PR only if small; otherwise slots, then creation, then map). Includes the live preview and arrow pickers.
3. **HUD declutter**: three clusters, icons, perf overlay off by default, GFX moved. Carry-over (4): confirm with the owner whether the "Loading..." hint card should be skipped the first time the HUD appears (hint timers only run while the HUD is active).
4. **Pause as tabbed game menu**: fold in carry-overs (1) account conflict view LOAD overlap (`AccountSection.Build` top-68f to top-64f, or drop it with the tab redesign) and (2) the Pause card height (about 640, set in the scene builder, not at runtime; the tabbed design removes the need for the 700 high card).
5. **Dialogue/chatbox** with portrait.
6. **Guild and farm panels** (shop/chest grid style).
7. **Dialogs and overlays** (sign-out, link conflict, loading).

Hotbar icons and portraits depend on art (Raifer or procedural); order 3 and 5 can start with placeholder procedural icons.

## 7. Product questions for the owner: decisions (2026-12-02)

All eight questions are answered; the plan above is amended as follows.

1. Art: **procedural placeholders first**; Raifer's art is swapped in later through the same sprite slots (`UiKit`).
2. Font: **Pixelify Sans OK** (OFL 1.1). Silkscreen for the logo is optional and not part of step 0.
3. Hotbar: **keeps 8 tools** (replaces "six cells max" in section 4); must be verified to fit phone widths. Step 0 adds `UiKitMetrics.HotbarFits` with EditMode tests for 16:9 and ~20:9 with notch insets (8 tools + BAG = 9 cells; each cell stays at least the 48 dp touch size).
4. Debug perf overlay: **hidden by default** (it is already opt-in via PlayerPrefs `frontier_perf_overlay`; the HUD step verifies it is off on fresh installs).
5. Quest line and rank/XP: **move to Guild/Pause**.
6. Character creation: **name and colour only** for now.
7. GFX quality: **only in Settings** (removed from the HUD).
8. First-time Loading hint card: **must NOT be skipped**; the HUD step fixes the hint timers so it shows the first time the HUD appears.

## 8. Not verified

- Real phone, notch and Device Simulator behaviour; only Editor captures at 1560x720 and 1280x720.
- Visual judgements come from vision-model descriptions of screenshots.
- Stardew detail beyond URL existence (see section 1).
- Font licence text re-check on bundle.
