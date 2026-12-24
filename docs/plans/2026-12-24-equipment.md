# Equipment, Coins and Shop Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Status:** approved by the owner on 2026-12-24, with one helper agent for the final check. The owner called the economy crucial: coins, stats, and what they do to players coming back.

**Goal:** Players dress their own rider from a head and three pieces of clothing, which give small advantages and are bought with coins from races.

**Architecture:** The four street riders are cut into Head, Top, Legs and Shoes on the skeleton they already share, and `RiderModel` puts any four together. A catalogue lists the twelve pieces; `Locker` keeps coins and what is owned, `EquippedSet` what is worn. `GameFlow` turns worn pieces into the `RiderStats` the simulation already takes, and pays the coins.

**Tech Stack:** Unity 6000.7.1f1, URP 17.7, UI Toolkit, C#, NUnit in batch mode, Blender with Python. No Meshy.

**Spec:** [the equipment design](../design/2026-12-24-equipment-design.md)

## The order, and where it can stop

1. **Fair numbers** (task 1): boards and stats, before anything is sold.
2. **Clothes that fit** (tasks 2 and 3). If the seams can't be made clean, stop and ask the owner; no credits are spent instead.
3. **Owning and earning** (tasks 4 and 5).
4. **Screens, checks and hand-over** (tasks 6 and 7).

## Global Constraints

- Paths are under `game/Assets/GlideZero/` unless they start with `art/`, `tools/`, `docs/` or `artifacts/`.
- **0 art credits**, no downloads.
- A piece gives +5 of its stat; 45 points are a full stat. A full stat is worth about 2.0 s in 2 minutes; a board at most 1.0 s against Allround. Clothes have no downside, and a full set has no extra bonus.
- Prices: top 400, trousers 300, shoes 300. Places pay 75/70/65/60/55/50 on Easy, 100/90/80/70/60/50 on Normal and 130/115/100/80/65/50 on Hard (changed after task 4 step 5). Medals pay once per track: bronze 50, silver 100, gold 200, and a better medal also pays those below it.
- Clothes count only in races on street tracks. In Time Attack they show but don't count. On Sky Park they do neither.
- Medals and best times stay as they are.
- Heads are free and never change how a rider rides.
- Sky Park on the Allround board plays exactly as before: same finishing ticks for the same seed.
- The menu shows the rider you race with, except while something is tried on, which is labelled. No timers, offers, red dots or empty boxes.
- The riding, the tracks, the perks and the three cameras don't change.
- New `RiderState` fields go into `RaceSimulation.AddToHash` (none is expected). Racing allocates nothing.
- Failing test first. Unity runs on one project copy never overlap. Whole suite: `par.sh`.
- Commits stay on the current branch. No merge and no push without the owner's word.

## Review Focus

1. The file with coins is missing, damaged, unreadable, from a newer version, or says -5 coins: the game starts, nothing owned is lost silently, and a damaged file is kept aside. (Task 4)
2. The buy button is pressed twice quickly, or with exactly enough coins, or the game is closed right after: one payment, one piece. (Tasks 4 and 6)
3. A piece is being tried on when the player starts a race, changes tab, or buys something else: the race uses only what is owned. (Task 6)
4. An old save, with a rider, colours, a board and only three tricks: the same rider is there, and nothing else changed. (Task 4)
5. A coat over wide trousers with another rider's boots, in a fall, a crouch and a double backflip: no gaps, no cloth through cloth from the race cameras. (Tasks 2 and 3)

## File Structure

| File | Responsibility |
|---|---|
| `Simulation/TuningSet.cs`, `Simulation/Riders/{StatModel,RiderTuning,SlideRules,HitRules,BoardDefinition}.cs`, `Simulation/Race/{RiderContact,RaceSimulation,ObstacleSystem}.cs`, `Simulation/Riders/RiderMotor.cs`, `Simulation/Items/ItemSystem.cs`, `Simulation/Tricks/TrickSystem.cs`, `Game/Views/Riders/RiderPoseMath.cs` | What cornering and balance do, and fairer boards |
| `Tests/Simulation/{ClumsyDriver,StatWorthTests}.cs` (new) | Measuring what each stat and board is worth |
| `tools/art/street_cut.py` (new), `fit_outfit.py`, `art/manifest.json` | Cutting street riders into four pieces |
| `Simulation/Race/RiderLook.cs` (new), `RaceConfig.cs` | Which head and pieces a rider shows |
| `Game/Art/ArtLibrary.cs`, `Editor/{ArtSetup,ArtManifest}.cs`, `Game/Views/Riders/RiderModel.cs`, `Game/Views/RiderView.cs` | One rider from four pieces |
| `Game/Equipment/{PieceCatalog,Coins}.cs` (new) | The twelve pieces; what a race and a medal pay |
| `Game/Persistence/Locker.cs` (new), `EquippedSet.cs` | Coins and what is owned; what is worn |
| `Game/Boot/{GameFlow,GameBootstrap,SmokeRun,Showcase}.cs`, `Game/Race/StreetLooks.cs`, `Game/UI/StatDebugPanel.cs` | Stats and coins in races, dressed rivals |
| `Game/UI/Menu/{PieceList,StatBars,FirstRider}.cs` (new), `RiderTab.cs`, `MenuStage.cs`, `Hub.cs`, `PlayTab.cs`, `Game/UI/Screens/{Results.cs,Theme.uss}` | The screens |

---

### Task 1: Stats worth having, and fairer boards

**Files:** the first two rows above. Tests also in `StatModelTests.cs`, `BalanceTests.cs`.

**Produces:**
```csharp
// TuningSet: starting values, settled by measuring
public float DriftLossCutAtFullStat = 0.4f;   // Cornering: the share of DriftSpeedLoss it removes
public float RecoveryCutAtFullStat = 0.4f;    // Balance: the share of StumbleSeconds and CrashSeconds
public float ShoveCutAtFullStat = 0.4f;       // Balance: the share of the sideways speed of a shove
// RiderTuning
public float DriftSpeedLoss, StumbleSeconds, CrashSeconds, ShoveShare;
SlideRules.SpeedShare(in RiderState r, TuningSet t, in RiderTuning tune)
HitRules.Hit(ref RiderState r, float angle, TuningSet t, in RiderTuning tune)   // Stumble the same
RiderContact.Resolve(ref a, ref b, side, t, in RiderTuning tuneA, in RiderTuning tuneB, out loser)
```

- [ ] **Step 1:** Before any change, write down finishing ticks and hash of 3 seeds on each of the three tracks, six riders, no stats. Test `NoStats_RideAsBefore` holds them. It passes now and must keep passing.
- [ ] **Step 2:** Failing tests: `Cornering_CutsWhatADriftCosts` (0.25 to 0.15 at full), `Balance_GetsUpSooner` (stumble 0.4 to 0.24 s, fall 1.0 to 0.6 s, after a failed trick too), `Balance_WeakensAShove` (from a rider and from a shockwave), `Balance_StillFalls` (a 60 degree hit is a fall at full balance too), and in `RiderPoseMathTests` `ShortFall_StillGetsUpWhole`: `RiderPoseMath` counts on every fall lasting `TuningSet.Street().CrashSeconds`, so it must take the rider's own `CrashSeconds`, or the getting up is cut off. Implement, PASS. Commit `feat(stats): cornering and balance matter`.
- [ ] **Step 3:** `ClumsyDriver.Think(sim)` wraps `BotBrain` at Normal: it acts on what it saw 0.2 s ago, adds up to 10% wrong steering from its own seeded random numbers, and brakes 15% earlier. Test: over 50 races on each street track it is slower than the Hard driver, stumbles more, and always finishes.
- [ ] **Step 4:** `StatWorthTests`: each value is the mean over both street tracks and both drivers, without perks, in seconds per 2 minutes. In the usual suite, 100 races each: every full stat 1.4 to 2.6; every board within 1.2 of Allround; no board best on both tracks. An `[Explicit]` one with 300 races: 1.7 to 2.3, a stat at 15 points 0.3 to 1.0, and boards within 1.0. Expected: FAIL for cornering, balance and both boards.
- [ ] **Step 5:** Tune `...AtFullStat` numbers and the multipliers of Rocket and Carver only. Rocket stays the fastest and the worst in bends, Carver the reverse. `Boards_NoBoardBeatsAnotherOnEveryMultiplier` and Sky Park's 1.5% stay green. If cornering can't reach 1.4 within a cut of 0.8, ledger what it reaches and lower the other three to match, so that sets stay equal.
- [ ] **Step 6:** PASS, write the table of measured values into this plan, commit `balance: four equal stats, three fair boards`.

**Measured** (seconds gained in 2 minutes against no stats on Allround; no perks, no shortcuts; stats 300 races, boards 1,000 races for each number; "good" and "learner" are the two test riders):

| | Back Alleys good / learner | Neon city good / learner | Mean |
|---|---|---|---|
| Speed 45 | +2.1 / +2.0 | +1.7 / +1.9 | **+1.9** |
| Acceleration 45 | -0.2 / +1.9 | +1.2 / +3.6 | **+1.6** |
| Cornering 45 | +0.2 / +1.7 | +2.9 / +1.9 | **+1.7** |
| Balance 45 | +0.6 / +2.8 | +0.7 / +3.9 | **+2.0** |
| Speed 15 (a first set) | +0.8 / +1.1 | +0.6 / +1.2 | **+0.9** |
| Acceleration 15 | +0.6 / +1.0 | +0.5 / +1.3 | **+0.8** |
| Cornering 15 | +0.6 / +1.0 | +0.8 / +1.0 | **+0.8** |
| Balance 15 | +0.3 / +0.8 | +0.2 / +1.9 | **+0.8** |
| Rocket | -0.7 / +0.7 | +1.1 / -0.3 | alleys 0.0, neon +0.4 |
| Carver | -1.1 / +0.3 | -0.1 / +0.5 | alleys -0.4, neon +0.2 |

Balance helps whoever still falls: a learner gets three to six times as much from it as a good rider. On Back Alleys a good rider gets next to nothing from *full* acceleration or cornering; look at that again before sets stronger than 15 points are made.

---

### Task 2: The riders, cut into clothes

**Files:** Create `tools/art/street_cut.py`. Modify `fit_outfit.py`, `art/manifest.json`, `tools/art/tests/test_street.py`, the four `Art/Riders/outfit-street-*.fbx`.

**Produces:** `street_cut.cut(body, made, rig, item) -> [Head, Top, Legs, Shoes]`, called by `fit_outfit.main` for `street_rig`; each file keeps its id and holds four meshes. Materials: `cloth`, and `skin` on Head and Top. Manifest per street outfit: `"cut": {"hem": 0.44}` where the default of 0.50 is wrong, and `"skinColour"`.

`artifacts/equip-lab/cut.py` shows what works, but is a throwaway: write it anew, test first. What it taught:
- Pieces must be allowed to follow the `Loose` bones, and a top `UpLeg` too, or Sora's coat tears.
- Hems: Rin 0.44, Taro 0.46 of the height. Islands under 250 faces go to what surrounds them.
- Trousers run up under the top to 0.60 of the height and are 16% narrower from 0.42 up.
- Faces made by cutting take their texture point from the cloth beside them, so that they follow both colours of a piece.

- [ ] **Step 1:** Failing tests in `test_street.py`: `test_each_has_four_pieces_on_the_rig` (instead of one mesh; together at most 30,000 triangles), `test_bones_are_the_same_in_every_piece_file`, `test_shoes_have_no_trouser_colour`, `test_no_small_islands`, `test_trousers_stay_inside_every_top` (all 16 pairs, standing), `test_no_gap_between_any_two_pieces` (every neighbour pair overlaps by 2 cm or more at neck, waist and ankles). The colour and hair tests stay.
- [ ] **Step 2:** Implement and run `fit-outfit` for the four riders at the same time. `tools/test.sh art`: PASS.
- [ ] **Step 3:** Render every piece alone, front and back, and look: clean hems, cuffs with the trousers, no specks. Fix, repeat. Commit `art: street riders in four pieces`.

---

### Task 3: One rider from four pieces

**Files:** `RiderLook.cs`, `RaceConfig.cs`, `ArtLibrary.cs`, `ArtSetup.cs`, `ArtManifest.cs`, `RiderModel.cs`, `RiderView.cs`, `MenuStage.cs`, `Results.cs`, `Showcase.cs`, and their tests.

**Produces:**
```csharp
public readonly struct Worn : IEquatable<Worn> { public int Outfit { get; } public int Colours { get; } }
public readonly struct RiderLook : IEquatable<RiderLook>
{
    public int Head { get; }  public Worn Top { get; }  public Worn Legs { get; }  public Worn Shoes { get; }
    public static RiderLook Whole(int outfit, int colours);
}
RiderEntry.Look                       // instead of Outfit and Colours; only the presentation uses it
OutfitArt.SkinColour
RiderModel.Create(Transform pose, ArtLibrary art, RiderLook look, string boardId, RidingRules rules, GeneratedAssets assets)
MenuStage.Wear(string boardId, RiderLook look, RidingRules rules)
```

- [ ] **Step 1:** Failing tests: `Mix_ShowsEachPieceFromItsOwnRider`, `AnyMix_BindsToOneSkeleton` (all 256), `Mix_MovesInEveryClip`, `Hands_HaveTheColourOfTheHead`, `Board_GlowsLikeTheTop`, `Whole_LooksLikeTheRiderBefore`, `SkyPark_KeepsItsOldRiders`, `Mix_LeavesNothingBehind` (100 changes on the stage, no more meshes or materials than after one).
- [ ] **Step 2:** Implement: make the head's model, then give its Top, Legs and Shoes the mesh, texture and bones (by name) of the chosen ones. The head always has its own first colours. PASS.
- [ ] **Step 3:** `-showcase DIR -clothes`: all 64 mixes of clothes, standing from the menu's distance, and one sheet of the 64 for every move from the distance of camera A. Open every sheet. Gaps, or cloth through cloth, go back to task 2.
- [ ] **Step 4:** Smoke run, six mixed riders on Neon city: the slowest 1% at least 60 frames a second, and at most 10% below today's build at the same size. If not, join the four meshes into one when a rider is made.
- [ ] **Step 5:** Commit `feat(riders): any head with any clothes`. **Send the owner one picture of six mixed riders.** Go on meanwhile, and change what they don't like.

---

### Task 4: The catalogue, the locker and what is worn

**Files:** Create `PieceCatalog.cs`, `Locker.cs`, `Tests/Game/{PieceCatalogTests,LockerTests}.cs`. Modify `EquippedSet.cs`, `EquippedSetTests.cs`, `GameBootstrap.cs`.

**Produces:**
```csharp
public enum Slot { Top, Legs, Shoes }
public enum Stat { Speed, Acceleration, Cornering, Balance }
public sealed class Piece { string Id, Name, Set, Outfit; Slot Slot; Stat Stat; int Points, Price; }
public sealed class PieceCatalog
{
    public const int FullStat = 45;
    public static PieceCatalog Default { get; }
    public IReadOnlyList<Piece> All { get; }       // sets in the order Slipstream, Kickstart, Switchback, Counterweight
    public Piece Find(string id);                  // null for an unknown one
    public RiderStats StatsOf(IEnumerable<Piece> worn);
}
public sealed class Locker                         // locker.json, on SafeFile
{
    public int Coins { get; }  public bool Started { get; }  public event Action Changed;
    public bool Owns(Piece piece);
    public void Start(string set);                 // the free set, once
    public void Earn(int coins);
    public bool TryBuy(Piece piece);               // false if owned or too dear
    public int PayMedals(string trackId, Medal medal);   // pays what wasn't paid yet, and says how much
}
EquippedSet(string path, IReadOnlyList<string> heads, PieceCatalog pieces, Locker locker, TrickCatalog tricks)
EquippedSet.Head, .WearHead(string id), .Piece(Slot), .Colours(Slot), .Wear(Piece piece, int colours), .Look, .Stats
```

Ids are `slipstream-top`, `kickstart-legs`, `counterweight-shoes` and so on. Names say what they are, like "Slipstream jacket".

- [ ] **Step 1:** Failing tests, catalogue: 12 pieces, one per set and slot, prices 400/300/300, +5 each; each set's outfit exists in the art with two colours; a whole set is 15/45 of its one stat; a mix of three sets is 5/45 of three; more than 45 points stay at 1.
- [ ] **Step 2:** Failing tests, locker: starts empty and not started; `Start` gives one set, a second call throws; `TryBuy` with 299 and with exactly 300 coins; buying twice pays once; coins and piece are in the file after one single save; missing, damaged, unreadable and negative files; an unknown piece survives a save but isn't shown; coins stop at 999,999; bronze then gold pays 50 then 300; the same medal never pays twice.
- [ ] **Step 3:** Failing tests, what is worn: an old file with `character` and `colours` becomes that head and that whole set, with board and tricks as they were; before `Start` the set of that rider is worn; a piece that isn't owned or known gives way to the owned one of the free set; wearing something not owned throws; every choice is saved at once.
- [ ] **Step 4:** Implement, PASS. With no path, for tests and tools, the locker is started with Kickstart. The file also counts races finished and all coins ever earned, so that levels, when they come, can credit what was played before. Commit `feat(equipment): pieces, coins and a locker`.

- [ ] **Step 5:** `EconomyTests` plays whole player lives with the real `Coins`, `PieceCatalog` and `Locker`: a beginner (Easy, mostly 4th to 6th), an average player (Normal, mostly 2nd to 4th), an expert (Hard, mostly 1st to 3rd), 500 lives each, medals included. Wanted: the first purchase after 2 to 6 races for everybody; never more than 8 races between two purchases; everything owned after 20 to 60 races; an expert at most 2.5 times as fast as a beginner; Easy never pays better than the harder level a player can hold their own on. Print the table into this plan. Change prices or payouts if it fails, and tell the owner. Say plainly when players run out of things to want.

**Measured on 2026-12-24.** Places and medals come from 200 real races for each player, level and street track (`PlayerPlacesTests`). The approved payouts failed five of the six checks: a beginner waited up to 13 races, an average player got 99 coins a race on Easy but 56 against Normal rivals, and an expert earned more on Normal than on Hard. The payouts were changed, the prices were not. Each cell is lowest / average / highest of 500 lives:

| Player | Races until something can be bought | Longest wait between two purchases | Races and Time Attacks until everything is owned | Coins a race on Easy / Normal / Hard |
|---|---|---|---|---|
| Beginner, Easy | 4 / 5.3 / 6 | 6 / 7.4 / 8 | 54 / 57.7 / 61 | 57 / 50 / 50 |
| Average, Normal | 3 / 4.1 / 5 | 5 / 6.7 / 8 | 43 / 48.7 / 54 | 75 / 62 / 53 |
| Expert, Hard | 3 / 3.5 / 4 | 3 / 4.1 / 6 | 21 / 24.4 / 29 | 75 / 96 / 100 |

- **Players run out of things to want** after about 25 plays (an expert, roughly an hour) to 60 plays (a beginner, two to three hours). Until levels and stronger sets come, coins then buy nothing. The locker counts races and all coins ever earned, so levels can credit them.
- One gap is left: the average player here wins almost every Easy race and comes fourth or fifth on Normal, so Easy still pays them a little more. That is the step between the two levels of rivals, not the coins. It ends as soon as they reach third place on Normal.

---

### Task 5: Racing with it

**Files:** Create `Game/Equipment/Coins.cs`, `Tests/Game/CoinsTests.cs`. Modify `GameFlow.cs`, `GameBootstrap.cs`, `StreetLooks.cs`, `StatDebugPanel.cs`, `SmokeRun.cs` and their tests.

**Produces:**
```csharp
Coins.ForPlace(int place, BotDifficulty level) -> int     // place from 1
Coins.ForMedals(Medal before, Medal now) -> int
StreetLooks.Rivals(RiderLook player, int heads, uint seed, int count) -> RiderLook[]
GameFlow.Locker;  GameFlow.CoinsEarned -> (int race, int medals)
GameFlow.TestStats   // RiderStats?, instead of PlayerStats: set only by the debug panel, null otherwise
```

- [ ] **Step 1:** Failing tests, coins: as in the constraints. A finished race pays once; leaving, restarting early, not finishing, tuned physics and test stats pay nothing; Sky Park pays; Time Attack pays only for new medals.
- [ ] **Step 2:** Failing tests, stats: on street tracks in Solo the player's entry has the stats of what is worn; in Time Attack and on Sky Park it has none; test stats replace them and save no medal.
- [ ] **Step 3:** Failing tests, rivals, for 1,000 seeds: every rival wears three known pieces, so 15 points; no two of the six share a top in the same colours; no head more than twice; the same seed gives the same clothes; choosing clothes takes nothing from the race's own random numbers.
- [ ] **Step 4:** Implement. At start, medals already held are paid for the tracks in the game. PASS. Then 64 races of six on each street track: with everybody at 15 points, falls and finishing order stay within what they are today (falls at most 10% more), and `Medals_FollowTheHardRival` is unchanged. Commit `feat(equipment): clothes count and races pay`.

---

### Task 6: The Rider tab, the shop and the first start

**Files:** the last row of the table, plus `Tests/Game/{HubTests,MenuStageTests,ScreenTests}.cs`, `Tests/PlayMode/MenuTests.cs`. Pictures to match: `docs/design/2026-12-24-equipment/{outfit,shop}.png`.

- [ ] **Step 1:** Failing tests, tab: six lines (Head, Top, Trousers, Shoes, Board, Tricks), each naming what is worn; a line opens its list on the right; "Yours" and "Shop" only for clothes; each piece shows its colours and "+5 Speed"; keyboard, mouse and controller reach everything; 50 pieces scroll with the chosen one in view; "You own them all" when a slot is sold out.
- [ ] **Step 2:** Failing tests, bars: Speed, Acceleration, Cornering, Balance, from the numbers `StatModel` gives. The middle is Allround without clothes, and one full stat moves every bar equally far. Every board with 45 points fits. While trying on, the change is marked in a second colour.
- [ ] **Step 3:** Failing tests, trying on and buying: a chosen shop piece is on the rider under "TRYING ON, NOT YOURS YET"; leaving the list, the tab or the menu takes it off; a race started meanwhile has only owned pieces; the first press asks "Buy for 300?", the second buys and wears it; moving away cancels; too few coins reads "120 more coins needed"; two presses in one frame buy once.
- [ ] **Step 4:** Failing tests, first start: with a locker not started, "Your rider" lies over the menu with four heads and four sets, the current rider picked, and one button; back and Escape don't skip it; it says what old medals paid, if anything; afterwards it never comes back.
- [ ] **Step 5:** Implement, PASS. Photograph all of it at 1280x720, 1920x1080 and 3440x1440 and look at each. Commit `feat(menu): your rider, and the shop`.

---

### Task 7: Results, checks and hand-over (OWNER STOP)

- [ ] **Step 1:** Failing tests: the results show the coins of the race with place and level, and the total, as in `results.png`; a new medal's coins in Time Attack; no coin line when nothing was paid; "Next goal" says Time Attack. Implement, PASS. Commit `feat(results): coins`.
- [ ] **Step 2:** Play it through in the real game: a new save, and a copy of an old one, never the owner's own files. First start, race, coins, purchase, restart of the game, Time Attack, Sky Park.
- [ ] **Step 3:** Whole suite, art tests, manifest check, mac build, smoke run on three tracks: 0 exceptions, frame rate as in task 3.
- [ ] **Step 4:** One review of the whole step against Review Focus, by a helper agent only if the owner has said yes to one, else by Claude. One fix pass.
- [ ] **Step 5:** `docs/playtest/equipment.md`: what to try, and the design's three questions (did the first purchase come too soon or too late, can a piece be felt, do the boards still ride well). Update README and test counts. Commit, open the game, ask for the owner's verdict.

## Not in this plan

Levels, stronger sets, stat points, drops, upgrades, selling, new heads, gloves as a piece of their own, clothes on Sky Park, anything online, Sky ruins.
