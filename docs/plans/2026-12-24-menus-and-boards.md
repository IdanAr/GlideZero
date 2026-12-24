# Menus and Boards Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Step 2 of the offline game: night-style menus around the player's own rider, who stands holding the equipped board; three new boards; and choices that are remembered.

**Architecture:** One object, `EquippedSet`, holds character, colours, board and tricks. It is saved by id, and the menus and the race both read it. The menus are one hub with four tabs over one 3D stage. The rider's standing pose is one clip, and the arm then reaches for a point that each board carries, so any rider fits any board. Track screens are built from the track list alone.

**Tech Stack:** Unity 6000.7.1f1, URP 17.7, UI Toolkit, C#, NUnit in batch mode, Blender 5.3.1 with Python. No Meshy.

**Spec:** [the approved design](../design/2026-12-24-anime-offline-game-design.md), sections 5 to 8, 10, 11 and 13. Pictures: `home-orange.png`, `home-blue.png` and `tracks.png` in `docs/design/2026-12-24-offline-game/`.

## Global Constraints

- Paths are under `game/Assets/GlideZero/` unless they start with `art/`, `tools/`, `docs/` or `artifacts/`.
- **0 art credits.** The boards are made by script.
- Fonts, only with the owner's yes to this plan: `BarlowCondensed-SemiBold.ttf` (107 KB) and `Barlow-Medium.ttf` (101 KB) with their licence files, from `github.com/google/fonts`, folders `ofl/barlowcondensed` and `ofl/barlow`, SIL Open Font License 1.1. The approved pictures used a macOS font that may not ship. Without the yes, the menus keep today's font and only its use changes.
- The menu never shows another rider or board than the one you race with **(owner's rule)**. One exception: Sky Park keeps its old rider until step 4, and its card says "old version".
- The rider stands relaxed, facing the player, board upright at their side with one hand on it. No crouching, no spinning, no podium. Riders look serious, never cute or toy-like.
- No empty boxes for things that don't exist yet: no shop, coins, events, friends or equipment slots.
- Night style: dark see-through panels `#0B0E15`, white text, one accent `#FF6A1A`, narrow capital headings. No artwork, icons, fonts or wording from any other game.
- The simulation, the camera, the race stance and the boards' handling numbers don't change. A race with the same seed and choices gives the same state hash as before.
- Everything works with keyboard, mouse and gamepad, and is readable from 1280 x 720 to 3440 x 1440.
- Failing test first. Close the Unity editor before tests and builds, and never overlap Unity runs on one project copy. Whole suite: `artifacts/fast-tools/par.sh`; art tools: `artifacts/fast-tools/art.sh`.
- Commits stay on the current branch. No merge and no push without the owner's word.

## Review Focus

1. The save is missing, cut off, from a newer version, or names a rider, board or trick that no longer exists: the game starts, keeps every choice that is still good, and uses the starting set for the rest. (Task 1)
2. The player changes rider or board quickly with keys held down, or changes tab in the middle of a trick demonstration: the picture ends on the last choice, with the board in the hand. (Tasks 3 and 7)
3. The player has picked only three tricks and goes to Play: Start must not fail or be silently dead. (Task 7)
4. A gamepad player reaches every button on every screen, and always sees which one is selected. (Tasks 4 to 8)
5. A very wide or a small window: nothing overlaps the rider or leaves the screen. (Task 10)

## File Structure

| File | Responsibility |
|---|---|
| `Game/Persistence/SafeFile.cs` (new), `MedalStore.cs` | Reading and writing a small JSON file safely, shared by medals and choices |
| `Game/Persistence/EquippedSet.cs` (new) | What the player has equipped, by id, and its save |
| `tools/art/boards.py` (new), `tools/art/run.sh`, `art/manifest.json` | The three boards, by script |
| `Game/Art/ArtLibrary.cs`, `Editor/ArtSetup.cs` | A board's hold point; the standing clip |
| `tools/art/clips.py` | The standing clip |
| `Game/Views/Riders/{RiderModel,BoardHold}.cs` | Glow in the rider's colour; the arm that reaches for the board |
| `Game/UI/Menu/MenuStage.cs` (new) | The 3D rider of the menus; replaces `RiderPreview.cs` |
| `Game/UI/Menu/{Hub,PlayTab,TrackPicker,TrackMap,RiderTab,RecordsTab,SettingsTab,NextGoal}.cs` (new) | The screens; replace `MainMenu.cs` and `Loadout.cs` |
| `Game/UI/Screens/{ScreenHost,RaceHud,HudParts,Pause,Results,Theme.uss}` | Night style |
| `Game/Boot/{GameFlow,GameBootstrap,Showcase}.cs` | Menu straight to race; menu pictures |
| `Tests/Game/{EquippedSetTests,BoardHoldTests,HubTests,TrackPickerTests,NextGoalTests}.cs` (new) | Tests |

---

### Task 1: One equipped set, remembered

**Files:** Create `Game/Persistence/{SafeFile,EquippedSet}.cs`, `Tests/Game/EquippedSetTests.cs`. Modify `MedalStore.cs`, `GameFlow.cs`, `GameBootstrap.cs`, `Tests/Game/GameFlowTests.cs`.

**Produces:**
```csharp
public sealed class EquippedSet {
    public EquippedSet(string path, IReadOnlyList<string> characters, TrickCatalog tricks); // null path: not saved
    public string Character { get; }  public int Colours { get; }
    public BoardDefinition Board { get; }  public IReadOnlyList<int> Tricks { get; }  // in key order
    public bool Ready { get; }        // four different tricks
    public event Action Changed;
    public void Wear(string character, int colours);  public void Ride(BoardDefinition board);  public void ToggleTrick(int trick);
}
```

- [ ] **Step 1:** Tests: starting set is `outfit-street-orange`, colours 0, Allround, tricks 0, 1, 2, 4; each choice is on disk at once and is there in a new object; missing, empty, cut-off and unreadable files give the starting set and no exception; a damaged file is kept as `.corrupt`; an unknown character, board or trick falls back alone while the others stay; fields it doesn't know are ignored; colours out of range become 0. Three tricks are saved, and `Ready` is false.
- [ ] **Step 2:** Run them (FAIL: no such type).
- [ ] **Step 3:** Move the safe reading and writing out of `MedalStore` into `SafeFile`, with `MedalStoreTests` unchanged and green. Write `EquippedSet` on it, saved as `equipped.json` beside the medals. Tricks and characters are stored by id, not number.
- [ ] **Step 4:** `GameFlow` takes an `EquippedSet` and loses `Board`, `StreetOutfit`, `StreetColours`, `Outfit` and `ToggleTrick`. Sky Park always gives the player the first old outfit.
- [ ] **Step 5:** Test that a race config made after each choice has exactly that rider and board, and that rivals never wear the same look. PASS. Commit `feat(menu): remember what is equipped`.

### Task 2: Three new boards

**Files:** Create `tools/art/boards.py`, `tools/art/tests/test_boards.py`. Modify `tools/art/run.sh`, `art/manifest.json`, `Game/Art/ArtLibrary.cs`, `Editor/ArtSetup.cs`, `Game/Views/Riders/RiderModel.cs`, `Tests/Game/{ArtLibraryTests,RiderModelTests,StreetRiderTests}.cs`.

**Consumes:** the sketch in `artifacts/menu-lab/stand.py` (deck, glowing edge, grip, pods). **Produces:** `BoardArt.Hold` (`Vector3`, in board space, on the edge at the hand's height); a material named `glow` on every board; `RiderModel` paints it with the worn colours' `MainColor`.

| | Allround | Rocket | Carver |
|---|---|---|---|
| Length x width, as today | 1.80 x 0.70 m | 2.25 x 0.60 m | 1.60 x 0.95 m |
| Outline | rounded | long, narrow, pointed nose | short, wide, square tail |

- [ ] **Step 1:** Art tests: the sizes above within 1 cm, thickness at most 0.16 m, at most 3,000 triangles, flat deck with its top at 0, closed mesh, the hold point on the edge, and the three outlines seen from above differ by at least 15% of their area. Game tests: glow is the worn colour for all four riders in both colours, and is never pure white for Sora.
- [ ] **Step 2:** Run (FAIL), write `boards.py`, add `run.sh boards`, replace the three manifest entries (tool "Blender script", 0 credits), rebuild the art library. PASS.
- [ ] **Step 3:** Render all three on both street tracks from the race camera and close up, and open every picture: each is told apart at racing size, feet are on the deck in every clip.
- [ ] **Step 4:** Whole suite. Commit `feat(art): three dark boards that glow in the rider's colour`.

### Task 3: A rider who stands and holds the board (OWNER STOP)

**Files:** Modify `tools/art/clips.py`, `Game/Art/ArtLibrary.cs`, `Editor/ArtSetup.cs`. Create `Game/Views/Riders/BoardHold.cs`, `Game/UI/Menu/MenuStage.cs`, `Tests/Game/BoardHoldTests.cs`.

**Produces:** `RiderClip.Stand` (last in the list; the old rig answers with `MenuIdle`); `RiderModel.Hold(bool)`; `MenuStage` with `Wear(EquippedSet)`, `ShowTrick(int)` and `Picture`.

- [ ] **Step 1:** Tests over **all 4 riders x 2 colours x 3 boards**, at 10 moments of the loop: the palm is within 3 cm of the hold point; no point of the board is inside a leg, foot or the body; the board's tail is 0 to 2 cm above the floor; the elbow doesn't bend backwards; both feet stay within 1 cm of where they stood. The board is drawn at 0.8 of its size here and at full size in a race.
- [ ] **Step 2:** Run (FAIL). Make the clip from the approved pose in `artifacts/menu-lab/stand.py` (`UP`): 6 s, breathing and one slow shift of weight, first frame equal to last. `BoardHold` places the board at the rider's side and bends upper arm and forearm to its hold point.
- [ ] **Step 3:** `MenuStage`: camera, light and floor shadow as in `home-orange.png`; hair and clothes move; no turning. `ShowTrick` puts the board down, steps on, does the trick, and takes it back to the side. A new choice at any moment ends in the standing pose with the right rider and board.
- [ ] **Step 4:** Render all 12 pairs in first colours, and one of each rider in second colours. Open them all. Fix what looks broken before showing anybody.
- [ ] **Step 5:** Repaint the skin colour on Kei's hair tips by script (test: no skin-coloured pixels on points that follow the hair bones).
- [ ] **Step 6:** Commit `feat(menu): the rider holds the board`. **Send the owner one picture with four riders and the three boards and ask whether pose and boards are right.** Go on with Tasks 4 to 6 meanwhile; Task 7 waits for the answer.

### Task 4: The night style and the hub

**Files:** Create `Game/UI/Menu/Hub.cs`, `Tests/Game/HubTests.cs`. Modify `ScreenHost.cs`, `ScreenParts.cs`, `Theme.uss`; fonts and their manifest entries. Create blurred backdrops with `tools/art/textures.py`.

**Produces:** `Hub` with `Tab { Play, Rider, Records, Settings }`, `Show(Tab)`, `Next()`, `Previous()`; `GameScreen.Loadout` is gone.

- [ ] **Step 1:** Tests: Q and E and the shoulder buttons go round the four tabs; the mouse opens a tab; every tab has a selected button when it opens; Esc or B goes from any tab to Play; the backdrop is the chosen track's; text on panels has a contrast of at least 4.5.
- [ ] **Step 2:** FAIL, build, PASS. The old purple and yellow leave `Theme.uss`. Commit `feat(menu): the night hub`.

### Task 5: Home

**Files:** Create `Game/UI/Menu/{PlayTab,NextGoal}.cs`, `Tests/Game/NextGoalTests.cs`. Modify `GameFlow.cs`, `GameBootstrap.cs`, `Tests/PlayMode/*`.

**Produces:** `NextGoal.For(IReadOnlyList<TrackDefinition>, MedalStore) → (TrackDefinition track, Medal medal, float seconds, float? best)?`; `GameFlow.Start(track, mode, level, seed) → RaceConfig`, straight from menu to race.

- [ ] **Step 1:** Tests for the goal: the medal whose time is nearest to a best time, in percent; without any time, bronze on the easiest track; null when all are gold. "Medals: n of m" counts one for each of bronze, silver and gold reached.
- [ ] **Step 2:** Play-mode tests: Start is selected when the game opens, and one press begins the race with the equipped rider and board; Time Attack rides alone; back from a race the same cards are chosen.
- [ ] **Step 3:** Build as in `home-orange.png`: Solo race, Time Attack and next goal left; track card and START right; rider in the middle; Quit in Settings. PASS. Commit `feat(menu): home`.

### Task 6: Tracks

**Files:** Create `Game/UI/Menu/{TrackPicker,TrackMap}.cs`, `Tests/Game/TrackPickerTests.cs`. Modify `Simulation/Track/TrackDefinition.cs` and the track files.

**Produces:** `TrackDefinition.Level` (`TrackLevel { Easy, Medium, Hard }`) and `World` (`Sky`, `Street`, `Neon`), neither in the state hash; `TrackMap`, drawn from the track's path with start, jumps, shortcuts and hazards.

- [ ] **Step 1:** Tests with 3, 7 and 50 made-up tracks: the chosen one is always wholly in view; filters are there only above six; a filter never leaves nothing chosen; the map keeps its shape and stays inside its box for every real track; laps, metres, jumps and best time come from the definition and the medals.
- [ ] **Step 2:** Build as in `tracks.png`. Sky Park says "old version". PASS. Commit `feat(menu): tracks`.

### Task 7: Rider

**Files:** Create `Game/UI/Menu/RiderTab.cs`. Delete `Loadout.cs`, `RiderPreview.cs`, `Sunburst.cs`. Modify `Results.cs`, `Tests/Game/ScreenTests.cs`.

**Consumes:** `EquippedSet`, `MenuStage`, `StatModel.Derive`.

- [ ] **Step 1:** Tests: choosing equips at once, and rider, picture and next race agree; the four bars (top speed, acceleration, grip, cornering) come from `StatModel.Derive` with the rider's stats and board, not from the board alone, so later equipment shows by itself; focusing a trick shows it. With three tricks, START says "Pick 4 tricks", and pressing it opens this tab at the tricks.
- [ ] **Step 2:** Build: characters and colours left, board with bars and tricks right, rider in the middle. PASS. Commit `feat(menu): rider`.

### Task 8: Records and Settings

- [ ] **Step 1:** Tests: Records lists every track in the library with best time, medal and the time of the next medal, and "No time yet"; it scrolls with 50. Settings has both volumes, the controls for keyboard and gamepad as `ControlNames` has them, and Quit, which asks first.
- [ ] **Step 2:** Create `RecordsTab.cs`, `SettingsTab.cs`. PASS. Commit `feat(menu): records and settings`.

### Task 9: Race display, pause and results

**Files:** Modify `RaceHud.cs`, `HudParts.cs`, `Pause.cs`, `Results.cs`, `Theme.uss` and their tests.

- [ ] **Step 1:** Tests: the results show the winner with the winner's own character, colours and board, and on Sky Park the old rider; the display allocates nothing while racing, as today; place, lap, time and boost are readable over the brightest and the darkest track (contrast 4.5 with their panel).
- [ ] **Step 2:** New: after the winner finishes, the display counts down the minute that is left. This was a known gap from step 1.
- [ ] **Step 3:** Night style on all three. PASS. Commit `feat(ui): race display, pause and results`.

### Task 10: Look at everything

- [ ] **Step 1:** `-showcase DIR -menu` photographs every screen and every rider and board pair at 1280 x 720, 1920 x 1080 and 3440 x 1440. Open every picture. Test over the same sizes: nothing leaves the screen, no two panels overlap, and none covers the rider's face or the board.
- [ ] **Step 2:** Put Home beside `home-orange.png` and Tracks beside `tracks.png`, and fix differences that make ours worse.
- [ ] **Step 3:** The menu holds 60 frames a second. Going through all tabs 100 times leaves no more textures or meshes than going once. Commit.

### Task 11: Hand over

- [ ] **Step 1:** `docs/playtest/menus-and-boards.md`: how to open it, what to try, five short questions. README: menus, boards, saved choices, test counts.
- [ ] **Step 2:** Whole suite, art tests, smoke run on all tracks, mac build.
- [ ] **Step 3:** One review of the whole step against Review Focus, by a helper agent only if the owner has said yes to one, else by Claude. One fix pass. Commit, open the game, ask for the owner's verdict.

## Not in this plan

Perks (step 3), equipment you wear and its inventory (its own design, see section 13), Sky ruins and the last riders (step 4), anything online.

## Decisions made while building (2026-12-24)

- **Boards.** The glow is its own part, in the rider's colour; under a white or black rider it is ice blue. Boards have no rim light, which made the dark deck grey. The old Meshy board sources stay in the repo, unused.
- **Riders.** Sora's hair was repainted as well as Kei's. Stepping on and off the board needed `Hold(share)`, not only on or off.
- **Switch-over.** Tasks 4 to 9 landed together, because one stylesheet serves every screen. Races start with `GameFlow.Choose` and then `Start(seed)`.
- **Menu.** Quit is in Settings. The game opens on Back Alleys, not on Sky Park, the old version. Words over pictures stand on dark strips. Panels are nearly solid, so that orange words can be read over a white sky. Up and Down on the row of tracks go to the other buttons, not to the rivals' level. The scrolling list is our own.
- **Pictures.** Each track has a third one, of a rider alone, for Time Attack.
- **The menu's camera** steps back for a trick, since the Rocket swings far out in Superman.
- **Save files.** Medals and choices share `SafeFile`; sound settings keep their own code.
- **Known test quirk.** `RaceSimulationTests.Step_AllocatesNothing` can fail when only a few tests run, and passes in the whole suite.

Left for later, all small: a trick is shown again only after another button was selected; Up from the track card doesn't reach the tabs (Q and E do); leaving in the middle of a trick may show a short jump; a very long row of tracks doesn't scroll back to the chosen one by itself; `tools/art/backdrops.py` isn't in `run.sh`; Sora's coat looks ragged when crouched.
