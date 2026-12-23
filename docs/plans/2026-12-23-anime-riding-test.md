# Anime Riding Test Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One small playable race (one track, one rival, one new anime rider in two colours) that settles how the game looks and rides.

**Architecture:** The new riding, hits and obstacles are rules inside the existing fixed-tick simulation, switched on by tuning values that are off by default. A track names the rules it is ridden by, so Sky Park and Neon District stay exactly as they are. The view reads the new state and events, and never decides anything.

**Tech Stack:** Unity 6000.7.1f1, URP 17.7, C#, HLSL, NUnit in batch mode, Blender 5.3.1 with Python for models, Meshy for pictures and raw models.

**Spec:** [the approved design](../design/2026-12-23-anime-riding-test-design.md), with its [riding measurements](../research/hoverboard-asdf-riding.md)

**How it is run:** in this session, without subagents, in task order. Task 1 ends in a stop. No 3D model is paid for before the owner approves the pictures.

## Global Constraints

- Paths below are under `game/Assets/GlideZero/` unless they start with `art/`, `tools/` or `docs/`.
- With default tuning nothing changes: every existing test stays green without being edited, except tests that list all tracks.
- The simulation allocates nothing per tick, uses `SimConstants.Dt`, and every new state value goes into `RaceSimulation.ComputeHash`.
- Meshy: at most 400 credits for this test (1,786 of 2,700 used before it). Raw files are saved in `art/source/` in the same session. Every asset gets a manifest entry.
- Prompts name no artist, studio, game, show, brand or person. Nothing is copied from the original.
- Never use the old prompt core ("Bold chunky cartoon style"). The rider is about seven heads tall and never cute or toy-like.
- Camera B is the default. Nothing stands above the road. The road is the calmest surface. Sign text is never bloomed.
- Any download needs the owner's yes first: name, source, size.
- Unity commands never overlap. Tests: `tools/test.sh editmode -testFilter "Name"`, then `tools/test.sh all`.
- No merge and no push without the owner's word.

## Review Focus

1. A tipped barrel is due to stand up while a rider is on top of it: it waits until nobody is within 3 m. (Task 5)
2. A rider falls next to a wall or in front of a block and gets up facing it: they can ride away and aren't knocked down again. (Task 4)
3. Brake is held from the straight into the corner, not tapped: it brakes, and no drift starts. (Task 3)
4. The race is paused, restarted or finished in the middle of a drift, fall or flash: the next race starts clean, and a finished rider coasts without drifting. (Tasks 3, 9)
5. A light touch of the steering keys during a drift: a centred tick or two while changing fingers doesn't end it. (Task 3)

## File Structure

| File | Responsibility |
|---|---|
| `Simulation/Riders/SlideRules.cs` (new) | Nose against travel, kick drift, charge |
| `Simulation/Riders/HitRules.cs` (new) | What a hit does: scrape, stumble, fall, protection |
| `Simulation/Track/TrackObstacle.cs` (new) | One obstacle's kind, place and size |
| `Simulation/Race/ObstacleSystem.cs` (new) | Rider against obstacle; tipped barrels |
| `Simulation/Race/RiderContact.cs` (new) | Leaning and shoving, taken out of `RaceSimulation.Bump` for the new rules only |
| `Simulation/Content/BackAlleys.cs` (new) | The track |
| `Simulation/Bots/RivalBrain.cs`, `RivalProfile.cs` (new) | The rival |
| `Simulation/TuningSet.cs`, `Riders/RiderState.cs`, `Riders/RiderMotor.cs`, `Race/RaceSimulation.cs`, `Race/SimEvent.cs`, `Track/TrackDefinition.cs`, `Content/TrackLayout.cs` | Hooks for the above |
| `Game/Views/Riders/LooseParts.cs` (new) | Hair, jacket and trousers that swing |
| `Game/Views/Effects/DriftSparks.cs`, `ImpactFlash.cs`, `Game/Camera/CameraShake.cs` (new) | Drift and hit effects |
| `Game/Views/World/ObstacleView.cs` (new) | Obstacles on the road |
| `tools/art/loose_parts.py` (new) | Bones for hair and clothes |

---

### Task 1: Rider pictures — OWNER STOP 1

**Files:** Create `art/source/outfit-street-{orange,blue}/sheet.png` (front and back side by side), `art/concepts/anime/street-rider.png`, `art/concepts/anime/street-rider-drift.png`. Modify `art/style-guide.md`, `art/manifest.json`.

**Produces:** the approved pictures Task 7 turns into a model.

- [x] **Step 1:** Add an "Anime direction" section on top of `art/style-guide.md` and mark the old rider rules as belonging to stage 1b. It fixes: about seven heads tall, long legs, sharp face, normal hands and shoes, layered hair, open street jacket, loose trousers, two-tone shading, thin ink lines; orange `#FF7A1A` against blue `#2F6BFF`.
- [x] **Step 2:** Draw the orange rider, front and back, in an A-pose on a plain background, legs apart, hair and clothes clear of the arms. Redraw the same rider in blue with other hair and another jacket cut, so the two differ in outline as well as colour.
- [x] **Step 3:** Open each picture. Reject any with fewer than 6.5 heads, a childish face, hidden hands or feet, letters, or front and back that don't match.
- [x] **Step 4:** Make the sheet `art/concepts/anime/street-rider.png`, record every picture in the manifest, run `tools/art/run.sh check` (expected: `0 problems`) and commit `art: the anime rider, for approval`.
- [x] **Step 5:** Send the owner the sheet, the credits used and an honest list of flaws. **Stop until the owner approves.**
- [x] **Step 6:** The owner likes the characters, and wants the riders and boards themselves bigger in the race. **The camera does not move** (they turned a closer camera down). Measured in the video, rider plus board take about 13% of the screen's height, and ours about 6%, so on Street tracks riders and boards are drawn and collide at **twice** their size: `TrackDefinition.RiderScale` (Street 2, Classic 1), read by `RiderView`; `TuningSet.Street()` has `RiderHalfWidth` 1.0 and `BumpRadius` 1.6. The shield bubble does not double, or it covers the road. Before and after: `art/concepts/anime/rider-size.png`. **Stop until the owner confirms the size.**

---

### Task 2: Sliding

**Files:** Create `Simulation/Riders/SlideRules.cs`, `Tests/Simulation/SlideTests.cs`. Modify `TuningSet.cs`, `RiderState.cs`, `RiderMotor.cs`, `RaceSimulation.cs` (hash).

**Interfaces — Produces:**
- `RiderState.Slip` (radians, + when the nose is right of the travel). `Heading` stays the travel direction. `RiderState.NoseHeading => Heading + Slip`.
- `TuningSet`: `bool Slides = false`; `float SlipCatchUpSeconds = 0.25f`, `SlipperyCatchUpSeconds = 0.6f`, `MaxSlipDegrees = 30f`, `MaxSlipperySlipDegrees = 50f`, `SlideSpeedLoss = 0.39f`, `SlideDecel = 6f`.
- `static TuningSet TuningSet.Street()`: `Slides` and the switches of Tasks 3 and 4 on, `BaseMaxSpeed 24`, `BoostSpeedMultiplier 1.25`, `SteerTurnRate 1.6`, `BaseMaxLateralAccel 38`, `BaseGrip 10`, `CrashSeconds 1`.
- `static void SlideRules.Turn(ref RiderState r, float trackTurn, bool slippery, TuningSet t, float dt)`, called by `RiderMotor.UpdateHeading` when `t.Slides`.

- [x] **Step 1:** Write failing tests, all with `TuningSet.Street()` at 24 m/s on a straight unless said otherwise:

```csharp
Defaults_NeverSlip()            // default tuning, full steer 2 s: Slip == 0 on every tick
FullSteer_NoseLeadsTravel()     // after 1 s of full steer: Slip between 15° and 30°, same sign as the steer
FullSteer_TurnsAtNinety()       // travel turns 80-100°/s once settled
Release_TravelCatchesUp()       // 0.5 s after release: |Slip| < 5°
Slippery_SlidesFurther()        // slippery: Slip between 40° and 50°
CleanCorner_CostsAboutFifteenPercent() // 90° of a 20 m bend: exit speed 80-90% of entry
Reversing_DoesNotSlip()         // Speed < 0: Slip == 0
Hash_ChangesWithSlip()
```

- [x] **Step 2:** Run `tools/test.sh editmode -testFilter SlideTests`. Expected: they fail to compile, then fail.
- [x] **Step 3:** Implement. Each tick `caught = Slip * min(1, dt / catchUp)`; `Heading += caught - trackTurn`; `Slip += YawRate * dt - caught`, clamped to the maximum. While sliding, top speed is multiplied by `1 - SlideSpeedLoss * sin|Slip|`, reached at `SlideDecel`. In the air `Slip` closes as on the road.
- [x] **Step 4:** Run the same filter (PASS), then `tools/test.sh all` (PASS, no old test edited). Commit `feat(sim): the board slides`.

---

### Task 3: Kick drift

**Files:** Modify `SlideRules.cs`, `TuningSet.cs`, `RiderState.cs`, `RiderMotor.cs` (brake), `MotorEvents.cs`, `SimEvent.cs`, `RaceSimulation.cs`. Create `Tests/Simulation/KickDriftTests.cs`.

**Interfaces — Produces:**
- `RiderState`: `sbyte DriftSide` (-1, 0, 1), `float DriftCharge` (seconds), `float DriftTurned` (radians), `float DriftLetGo` (seconds the steer has been centred), `float BrakeHeld` (seconds).
- `TuningSet`: `bool KickDrift = false`; `DriftMinSpeed 10`, `DriftEndSpeed 8`, `DriftMinSlipDegrees 35`, `DriftMaxSlipDegrees 50`, `DriftWideTurnDegrees 60`, `DriftTightTurnDegrees 120`, `DriftSwingDegrees 240` (per second), `DriftLetGoSeconds 0.1`, `DriftFirstSeconds 0.6`, `DriftSecondSeconds 1.3`, `DriftFirstBoost 0.5`, `DriftSecondBoost 1.0`, `DriftLeastTurnDegrees 40`, `KickSeconds 0.2`, `KickSteer 0.3`.
- `static int SlideRules.ChargeLevel(in RiderState r, TuningSet t)`: 0, 1 or 2.
- Events added at the end of `SimEventType`: `DriftStarted`, `DriftCharged` (Value = level), `DriftEnded` (Value = level paid).

- [x] **Step 1:** Write failing tests:

```csharp
TapWhileSteering_StartsADrift()       // 12 m/s, steer 1, brake 1 tick: DriftSide == 1, DriftStarted
Tap_NeedsSteerSpeedAndGround()        // steer 0.2, or 9 m/s, or airborne: no drift
HeldBrakeIntoACorner_OnlyBrakes()     // brake held 0.5 s first, then steer: no drift, speed falls
Drift_SwingsTheNose()                 // after 0.3 s: Slip between 35° and 50°
Drift_TakesATwelveMetreHairpin()      // 18 m wide, 24 m/s, no brake after the tap: no WallHit through 180°
Steer_TightensAndWidens()             // travel turns ~120°/s at steer 1, ~60-80°/s at steer 0.3
CentredForTwoTicks_KeepsDrifting()    // and 0.1 s ends it; reversed steer ends it at once
SlowOrHit_EndsWithoutPay()            // below 8 m/s, or a wall hit: DriftEnded Value 0
CleanEnd_Pays()                       // 0.7 s and 50° round a bend: 0.5 s boost; 1.4 s and 100°: 1.0 s
WeavingDownAStraight_PaysNothing()    // alternate drifts for 10 s: no boost, and less distance than riding straight
ShortPress_DoesNotSlow()              // 0.15 s press while steering: speed never below the same ride without it, minus slide loss
FinishedRider_StopsDrifting()
```

- [x] **Step 2:** Run `-testFilter KickDriftTests`. Expected: FAIL.
- [x] **Step 3:** Implement. During a drift `share = |steer|`: slip moves at `DriftSwingDegrees` towards `lerp(min, max, share)`, and travel turns at `lerp(wide, tight, share)` scaled by slip over its goal. Charge and turn count only while the road, here or 12 m ahead, bends the drift's way with a radius under 60 m. Boost is paid straight into `BoostActiveTimer`, as a pad does. After a drift the nose gives back 70% of its lead and travel takes 30%, so the exit goes where the rider was going.
- [x] **Step 4:** Run the filter, then `tools/test.sh all` (PASS). Commit `feat(sim): kick drift`.

---

### Task 4: Hits that hurt

**Files:** Create `Simulation/Riders/HitRules.cs`, `Simulation/Race/RiderContact.cs`, `Tests/Simulation/HitTests.cs`, `Tests/Simulation/ShoveTests.cs`. Modify `RiderMotor.ApplyEdges`, `RaceSimulation.Bump`, `TuningSet.cs`, `RiderState.cs`, `SimEvent.cs`.

**Interfaces — Produces:**
- `enum HitResult { Scrape, Stumble, Fall }` and `static HitResult HitRules.Hit(ref RiderState r, float angle, TuningSet t)`, angle in radians between travel and the surface. It also ends a drift and closes the slip.
- `RiderState`: `StumbleTimer`, `FallProtection`, `ShovedTimer` (seconds). A fall uses `CrashTimer`.
- `TuningSet`: `bool HeavyHits = false`; `ScrapeDegrees 20`, `FallDegrees 50`, `StumbleSeconds 0.4`, `StumbleSpeedFactor 0.5`, `StumbleSteer 0.3`, `FallSpeedFactor 0.2`, `FallProtectionSeconds 1.5`, `ShovedSeconds 0.6`, `ShoveLeastSpeed 2`, `ShoveDriftFactor 1.5`, `ShoveFallSpeed 12`.
- Events: `Stumbled`, `Fell`, `Shoved` (Other = who pushed). `WallHit` stays for every wall contact.
- `static void RiderContact.Resolve(ref RiderState a, ref RiderState b, float side, TuningSet t, out int loser)`; `loser` is 0, 1 or -1.

- [x] **Step 1:** Write failing tests:

```csharp
Wall_At10_Scrapes()      // speed loss under 10%, no Stumbled, no Fell
Wall_At35_Stumbles()     // speed halves, StumbleTimer 0.4
Wall_At60_Falls()        // speed × 0.2, CrashTimer 1, Fell
AfterAFall_NoFallFor1500ms() // a 60° hit 1.4 s after getting up stumbles instead; at 1.6 s it falls
GettingUpAtTheWall_CanRideAway() // throttle and steer away: 5 m from the wall within 2 s, no second Fell
Stumbling_DoesNotRestart()   // a second hit during the stumble leaves the timer running
SideBySide_OnlyLeans()   // same speed, both steering in at 1 m/s: no event, speeds equal within 2%
FasterPush_Wins()        // 5 m/s against 1 m/s: loser Shoved and Stumbled and moves away, winner keeps its speed
Drift_PushesHarder()     // equal sideways speed, one drifting: the other loses
EqualPush_NobodyFalls()  // both part, no Stumbled
ShovedIntoAWall_Falls()  // within 0.6 s, above 12 m/s, at any angle
FallenRider_IsNotInTheWay() // riding through a rider who is down: no event
Defaults_BumpAsBefore()
```

- [x] **Step 2:** Run `-testFilter "HitTests|ShoveTests"`. Expected: FAIL.
- [x] **Step 3:** Implement. Protection counts from getting up. A stumble or fall at a wall leaves the board pointing 6° away from it. A shove moves the loser sideways at the difference of the two pushes plus 2 m/s.
- [x] **Step 4:** Run the filter, then `tools/test.sh all` (PASS). Commit `feat(sim): walls and riders hit hard`.

---

### Task 5: Obstacles and slippery ground

**Files:** Create `Simulation/Track/TrackObstacle.cs`, `Simulation/Race/ObstacleSystem.cs`, `Tests/Simulation/ObstacleTests.cs`. Modify `TrackDefinition.cs`, `RaceSimulation.cs`, `RiderMotor.cs`, `SimEvent.cs`.

**Interfaces — Produces:**
- `enum ObstacleKind { Barrel, TyreStack, ConcreteBlock, Puddle, Ice }`
- `readonly struct TrackObstacle(ObstacleKind kind, float s, float lateral, float halfLength, float halfWidth, float height)`. Barrels and tyre stacks are round with radius `halfWidth`.
- `TrackDefinition`: last constructor argument `IReadOnlyList<TrackObstacle> obstacles = null` and property `Obstacles`, never null; `bool IsSlippery(int pathId, float s, float lateral)`.
- `ObstacleSystem.Step(RiderState[] riders, List<SimEvent> events)`, `bool IsTipped(int obstacle)`, `AddToHash`; `RaceSimulation.Obstacles`.
- `TuningSet.BarrelTippedSeconds 10`, `TyreBounceSpeedFactor 0.7`. Event `ObstacleHit` (Value = obstacle index).

- [x] **Step 1:** Write failing tests:

```csharp
Barrel_TipsAndStumbles()        // IsTipped, Stumbled; the next rider rides through
Barrel_StandsUpAfter10s()
Barrel_WaitsForTheRiderOnIt()   // a rider standing there at 10 s: still tipped until they are 3 m away
Tyres_BounceBack()              // the rider leaves on the side it came from, speed × 0.7, no Fell
Block_HeadOn_Falls()            // front face at 24 m/s
Block_Side_Scrapes()            // sliding along its side at 10°
Block_NobodyPassesThrough()     // 200 rides at 24-30 m/s from every angle: never inside it
Shoved_IntoAnObstacle_Falls()
Jumping_ClearsABarrel()         // height above the obstacle's: no event
Ice_And_Puddle_AreSlippery()    // slips to 40-50°; in the air over them it doesn't
OverTheLapLine_IsHit()          // obstacle at S 0.5, rider arriving from the lap's end
Hash_ChangesWithATippedBarrel()
NoObstacles_NoAllocation()      // as the existing allocation test, with 20 obstacles
```

- [x] **Step 2:** Run `-testFilter ObstacleTests`. Expected: FAIL.
- [x] **Step 3:** Implement, on the main path only, after the riders have moved and before `Bump`. A block uses `HitRules.Hit` with the angle to the face that was crossed.
- [x] **Step 4:** Run the filter, then `tools/test.sh all` (PASS). Commit `feat(sim): obstacles`.

---

### Task 6: Back Alleys and the rival

**Files:** Create `Simulation/Content/BackAlleys.cs`, `Simulation/Bots/RivalBrain.cs`, `RivalProfile.cs`, `Tests/Simulation/BackAlleysTests.cs`, `RivalTests.cs`. Modify `TrackLayout.cs`, `TrackLibrary.cs`, `TrackDefinition.cs`, `BotController.cs`, `Game/Boot/GameFlow.cs`, `Game/UI/StatDebugPanel.cs`, and tests that count the tracks.

**Interfaces — Produces:**
- `enum RidingRules { Classic, Street }`; `TrackDefinition.Rules` (last constructor argument, default `Classic`); `static TuningSet TuningSet.For(RidingRules rules)`; `EqualsDefaults(RidingRules rules = Classic)`.
- `TrackLayout.HalfWidth(int piece, float halfWidth)`: eases to that width over the piece's first 12 m.
- `TrackLibrary.BackAlleys()`, id `"alleys"`, name `Back Alleys`, third in `All`.
- `sealed class RivalBrain : IBrain`, with `interface IBrain { RiderInput Think(RaceSimulation sim); }` also on `BotBrain`. `BotController` picks by `Track.Rules`.
- `RivalProfile.For(BotDifficulty)`: `ReactionSeconds` 0.30 / 0.18 / 0.08, `LineNoise` 1.2 / 0.6 / 0.2 m, `CornerShare` 0.80 / 0.92 / 1.0, `DriftChance` 0.4 / 0.8 / 1.0, `ShoveChance` 0.1 / 0.5 / 0.9 (Easy / Normal / Hard).
- `GameFlow`: one tuning set for each kind of rules; on a Street track, one bot, and outfits 0 for the player and 1 for the bot.

- [x] **Step 1:** Write failing track tests: lap 650-750 m; half width 8-10 m everywhere; an ice patch inside the first bend; two consecutive turns of at least 150° with a centre radius of at most 14 m; one ramp; no item boxes and no shortcuts; a gap of at least 6 m in every obstacle row (obstacles within 3 m of each other along the lap); every obstacle in camera B's view at least 1.5 s ahead at 24 m/s; no row within 60 m after a pad or the ramp; nothing within 25 m of the grid.
- [x] **Step 2:** Write failing rival tests, each over seeds 1-8: Hard finishes three laps in 105-120 s and Hard beats Normal beats Easy, by at least 2 s each; on Hard it drifts through both hairpins on most laps, falls at most once a race and never gets stuck; with drifting switched off it is at least 1 s a lap slower; beside a rider next to a wall it shoves on Hard; its top speed never exceeds the player's; the same seed gives the same hash.
- [x] **Step 3:** Run `-testFilter "BackAlleysTests|RivalTests"`. Expected: FAIL.
- [x] **Step 4:** Build the track, then the brain. It aims the nose at a line sampled 0.5-1.2 s ahead, moves that line to the widest gap in the next obstacle row, brakes for what the steering can't take, and taps brake when the coming turn is over 70°.
- [x] **Step 5:** Fit the lap to 35-40 s by lengths, not by speed. Add sliders for the new tuning values to the debug panel. A track must carry medal times, so give it the Hard rival's time × 1.03, 1.10 and 1.20; nothing else is done about medals.
- [x] **Step 6:** Run `tools/test.sh all` (PASS). Commit `feat: Back Alleys and its rival`.

---

### Task 7: The rider in 3D (only after stop 1)

**Files:** Create `art/source/{rider-street,outfit-street-orange,outfit-street-blue}/`, `tools/art/loose_parts.py` with tests, `Game/Views/Riders/LooseParts.cs`, `Tests/Game/LoosePartsTests.cs`. Modify `tools/art/{fit_outfit,clips,manifest}.py`, `Game/Art/ArtLibrary.cs`, `Editor/ArtSetup.cs`, `RiderModel.cs`, `RiderPoseMath.cs`, `RiderView.cs`.

**Interfaces — Produces:**
- Outfits carry a `rig` id. `ArtLibrary.Clip(RiderClip clip, string rig)`. The old outfits keep `hb_rig`; the new ones use `street_rig` with the same bone names plus loose bones named `Loose_*`.
- New clips `DriftLeft`, `DriftRight`, `StumbleLeft`, `StumbleRight`, `Fall`, `GetUp`, `ShoveLeft`, `ShoveRight`; on old rigs they fall back to the nearest old clip.
- `LooseParts.Step(float dt)`: each loose bone is a damped spring that lags behind its parent, never bends more than 45°, and doesn't move while paused.

- [x] **Step 1:** Make sure the art tests run. Pillow is missing on this Mac: ask the owner before installing it.
- [x] **Step 2:** Make the two models from the approved pictures, one at a time, and save the raw files at once. Rig one and fit both to it. Stop and ask if the test would pass 400 credits.
- [x] **Step 3:** Write failing tests: `loose_parts` weights add to 1 and touch only hair, jacket hem and trouser legs; the model is 6.5-7.5 heads tall; every clip exists for `street_rig`; `Pick` returns the drift, stumble and fall clips from the state; the board shows `NoseHeading`; a spring settles within 1 s and stays finite after a 5 s frame.
- [x] **Step 4:** Implement, make the clips, run `tools/test.sh art` and `tools/test.sh all` (PASS).
- [x] **Step 5:** Render both riders with `-showcase`, close up and from camera B, in every new clip. Open every picture: no holes, no stretched shoulders, no cloth through legs, a hand near the road in a drift. Commit `feat(art): the street rider`.

---

### Task 8: The alley

**Files:** Create `Game/Views/World/ObstacleView.cs`, `Tests/Game/ObstacleViewTests.cs`, `art/source/prop-alley-*`. Modify `SceneryThemes.cs`, `WorldLook.cs`, `TrackView.cs`, `tools/art/textures.py`, `Art/Shaders` (toon), `Game/Boot/{Showcase,SmokeRun}.cs`.

- [x] **Step 1:** Write failing tests: `SceneryTheme.Of(BackAlleys)` is the alley theme; every obstacle has a view at its place and size within 0.1 m; a barrel's view lies down while `IsTipped` and stands up after; nothing in the theme stands above the road; the anime look changes no material of the other two tracks.
- [x] **Step 2:** Make the props: barrel, tyre stack and concrete block first, then shed, pipe wall, chain fence, crates and power pole. Draw puddle, ice, worn asphalt and the letterless graffiti walls in `textures.py`. Reuse existing props where they fit the style.
- [x] **Step 3:** Add the look `WorldLook.Alley()`: one hard step between light and shadow, darker and cooler shadows, ink lines at half today's width, low sun.
- [x] **Step 4:** Run `tools/test.sh all` (PASS) and the showcase. From camera B, each obstacle must be easy to tell from the road at 40 m. Commit `feat(art): Back Alleys`.

---

### Task 9: Effects, camera and sound

**Files:** Create `DriftSparks.cs`, `ImpactFlash.cs`, `CameraShake.cs`, `Tests/Game/HitEffectTests.cs`. Modify `RaceEffects.cs`, `ChaseCamera.cs`, `GameSounds.cs`, `tools/art/sounds.py`, `RaceRunner.cs`.

**Interfaces — Produces:** `CameraShake.Add(float strength)` and `Vector3 Offset(float time)`; `ImpactFlash.TryShow(float now)`, false within 1 s of the last flash.

- [x] **Step 1:** Write failing tests: sparks are off at charge level 0 and change colour at 1 and 2; a fall of the player or right beside them flashes, a stumble doesn't; two falls within 1 s flash once; the flash lasts at most 0.12 s, covers at most 40% of the light and never inverts the picture; the shake is at most 0.35 m and gone in 0.4 s; restarting clears flash, shake and sparks; the simulation ticks on during a flash; every new event has a sound.
- [x] **Step 2:** Run `-testFilter HitEffectTests`. Expected: FAIL.
- [x] **Step 3:** Implement. New sounds: slide loop, charge up twice, drift boost, scrape, stumble, fall, shove, barrel, tyres.
- [x] **Step 4:** Run `tools/test.sh all` and `tools/test.sh art` (PASS). Commit `feat: hits and drifts you can see and hear`.

---

### Task 10: Hand over — OWNER STOP 2

- [x] **Step 1:** Run `tools/test.sh all` and `tools/test.sh art`, then `tools/build.sh mac` and the smoke run with Back Alleys added. Expected: all pass, `broken=0`, no exceptions, the slowest 1% above 60 frames a second.
- [x] **Step 2:** Record a whole Hard race as pictures, one every 0.5 s, and look through them for riders in walls, unseen obstacles and unfair hits.
- [x] **Step 3:** One fresh code review of the branch, by the project's review step, only if the owner agrees to it; otherwise a self-review, and say so.
- [x] **Step 4:** Write `docs/playtest/anime-test.md`: how to start, the keys, what to try, five questions (look, board, hits, rival, track), known flaws. Commit.
- [x] **Step 5:** Send it to the owner. **Stop.** Tune from their answers, or change direction.

## Not in this plan

Other riders, boards, worlds and outfits; new menus; more bots; online play; levels, gear, items and medals; changes to Sky Park and Neon District.
