# Stage 1a (Feel) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A playable offline hoverboard racer built from stand-in shapes, so the owner can judge whether riding is fun. It has two tracks (day and night), Solo against 5 computer riders and Time Attack, tricks, items, boost, keyboard and controller support, and Mac and Windows builds.

**Architecture:** The race simulation is a pure C# assembly with no Unity engine references. It runs at a fixed 60 Hz tick, takes per-tick `RiderInput` commands, and moves riders in *track space*: distance along a centreline spline, lateral offset and height. That makes it deterministic on one build and machine type, ready to run headless in stage 2, and easy to test. A thin Unity layer (URP, Input System, IMGUI for the 1a screens) builds the scene in code, feeds inputs in, and draws interpolated stand-in views. Tracks are authored as C# data in the simulation assembly, so tests, bots and the mesh builder all read the same source.

**Tech Stack:** Unity 6 LTS (URP template), C# 9, `System.Numerics`, Unity Input System, Unity Test Framework (NUnit; EditMode and PlayMode tests run from the command line), Git and Git LFS. Mono scripting backend.

**Spec:** [docs/superpowers/specs/2026-12-22-hoverboard-game-design.md](../specs/2026-12-22-hoverboard-game-design.md), section 7, phase 1a. Executors read both.

## Prerequisites (owner, before Task 1)

These steps need the owner: Claude can't sign in to a Unity account.

1. Install Unity Hub: `brew install --cask unity-hub`, or download it from unity.com.
2. Sign in to Unity Hub and activate the free **Personal** licence.
3. In Hub → Installs, add the **newest Unity 6 LTS** (6000.x) with the modules **Mac Build Support (Mono)** and **Windows Build Support (Mono)**.
4. Keep this project closed in the Unity editor while Claude runs tests. Unity refuses to open a project twice.

## Global Constraints

- **Engine and project:**
  - Unity 6 LTS. Record the exact version in `game/ProjectSettings/ProjectVersion.txt`.
  - URP render pipeline. Mono scripting backend on both platforms.
  - The Unity project lives in `game/`. Repo-level scripts are in `tools/` and docs in `docs/`.
- **Simulation rules:**
  - `Hoverboard.Simulation` has `noEngineReferences: true`.
  - It never uses `UnityEngine`, `DateTime`, `Stopwatch`, `Environment.TickCount` or `System.Random`. All randomness comes from a seeded `SimRandom`. Use `MathF` throughout.
  - Fixed tick of 60 Hz (`SimConstants.Dt = 1f/60f`). The simulation never reads frame time, the camera or rendering state.
  - No netcode library and no rigid-body physics in the simulation. Movement is an arcade controller in track space.
- **Coordinates:** Unity's convention: X right, Y up, Z forward.
  - Rider lateral offset is positive to the **right** of the centreline. Steer +1 means right.
  - Track curvature is positive when the track turns **right**.
- **Art and scenes:**
  - Stand-in shapes only. No AI-generated or bought art in 1a.
  - The 1a screens use IMGUI and are replaced in 1b.
  - Scenes are built in code. There is exactly one scene, `Assets/Scenes/Boot.unity`, created by `ProjectSetup.CreateBootScene`.
- **Camera:** high chase. 17 m behind, 15 m up, looking 9 m ahead, 60° vertical field of view, heading lerp 0.06 per 1/60 s (frame-rate independent).
- **Night readability:**
  - Sign text is never bloomed. Text sits on a dark panel, and only the frame glows.
  - Boards and trails glow, track edges are outlined in neon, and riders are lit slightly brighter than their surroundings.
- **Controls:**
  - Keyboard: arrows steer, accelerate and brake; A/S/D/F are trick slots 1–4; R is boost; Space uses the item; G is reserved for passing (unused in 1a); Esc pauses.
  - Gamepad: left stick steers; RT accelerates; LT brakes; the South, East, West and North buttons are trick slots 1–4; RB is boost; LB uses the item; Start pauses.
- **Items in 1a:** Shockwave, Slick, Shield and Boost. No Magnet. One slot: a rider holding an item can't pick up another.
- **Tricks:** 8 in the catalog, 4 carried (chosen in a pre-race loadout), each with a small and a big version.
- **Modes in 1a:**
  - Solo: the player plus 5 bots.
  - Time Attack: alone, no items.
  - 3 laps of about 40 s per track. Bronze, silver and gold medals are saved locally.
- **Naming:**
  - Nothing in the product is named "Hoverboard ASDF". The product name is `Hoverboard (codename)`.
  - No Anipark names, art, tracks or text.
- **Never committed:** `.superpowers/`, `game/Library/`, `game/Temp/`, `game/Logs/`, `game/UserSettings/`, `game/obj/`, `builds/`, `artifacts/`.

## Review Focus

The spec doesn't spell these five out, but they would hurt a player. Each one's pinning test sits in the task named.

1. **Riding backwards over the start line, then forwards again.**
   - Expected: no lap is gained or lost unfairly, and progress changes continuously.
   - Tests: Tasks 5 and 8.
2. **A key pressed between two simulation ticks, or twice within one rendered frame.**
   - Expected: the press is never lost and never delivered twice, and a double tap still counts as a double tap.
   - Tests: Task 12.
3. **A player who stops, goes AFK or gets stuck facing a wall.**
   - Expected: the race still ends 30 s after the first finisher, unfinished riders are ranked by progress as DNF, and bots recover from being stuck within 3 s.
   - Tests: Tasks 8 and 9.
4. **Very low, very high or hitching frame rates** (30 Hz, 144 Hz, a 0.5 s stall when the window is unfocused).
   - Expected: the race plays the same, and no burst of catch-up ticks makes the game run away.
   - Tests: Task 12.
5. **A missing or corrupt medal save file.**
   - Expected: the game starts with no medals, keeps a backup of the bad file and never crashes. Writes are atomic.
   - Tests: Task 13.

---

### Task 1: Repository, Unity project and test runner

**Files:**
- Create: `.gitignore`, `.gitattributes`, `tools/unity.sh`, `tools/test.sh`
- Create: `game/` (Unity project from the URP template)
- Create: `game/Assets/Hoverboard/Simulation/Hoverboard.Simulation.asmdef`, `game/Assets/Hoverboard/Simulation/Core/SimConstants.cs`
- Create: `game/Assets/Hoverboard/Game/Hoverboard.Game.asmdef`, `game/Assets/Hoverboard/Editor/Hoverboard.Editor.asmdef`
- Create: `game/Assets/Hoverboard/Tests/Simulation/Hoverboard.Simulation.Tests.asmdef`, `game/Assets/Hoverboard/Tests/Game/Hoverboard.Game.Tests.asmdef`, `game/Assets/Hoverboard/Tests/PlayMode/Hoverboard.Game.PlayTests.asmdef`
- Test: `game/Assets/Hoverboard/Tests/Simulation/GuardTests.cs`

**Interfaces:**
- Produces: `public static class SimConstants { public const int TickRate = 60; public const float Dt = 1f / 60f; }`, namespace `Hoverboard.Simulation`.
- Produces: `tools/test.sh editmode|playmode|all`, which exits 0 only when every test passes and prints the passed and failed counts.
- Produces: `tools/unity.sh`, which prints the absolute path of the editor binary.

- [ ] **Step 1: Initialise git and Git LFS at the repo root**

  Run `git init`, `brew install git-lfs` and `git lfs install`.

  `.gitignore` contains the "never committed" paths from Global Constraints, plus `*.csproj`, `*.sln` and `.DS_Store`.

  `.gitattributes`:
  - Routes `*.fbx *.glb *.gltf *.blend *.png *.jpg *.psd *.tga *.exr *.hdr *.wav *.ogg *.mp3` through LFS (`filter=lfs diff=lfs merge=lfs -text`).
  - Marks `*.cs *.asmdef *.json *.unity *.prefab *.asset *.mat *.meta` as `text eol=lf`.

- [ ] **Step 2: Create the Unity project from the URP template**

  Find the editor with `ls /Applications/Unity/Hub/Editor/`. Then, with `EDITOR_APP` set to the version's `Unity.app`, run:

  ```bash
  "$EDITOR_APP/Contents/MacOS/Unity" -batchmode -quit -createProject game -cloneFromTemplate "$EDITOR_APP"/Contents/Resources/PackageManager/ProjectTemplates/com.unity.template.universal-*.tgz
  ```

  If there's no such template file, stop and ask the owner to create the project in Hub with the **Universal 3D** template, into `game/`.

  Then clean up and configure:
  - Delete the template's sample content: `Assets/TutorialInfo`, `Assets/Readme.asset` and the sample scene. Keep `Assets/Settings` (the URP assets).
  - Set `activeInputHandler: 1` (Input System only) in `game/ProjectSettings/ProjectSettings.asset`.
  - Make sure `game/Packages/manifest.json` contains `com.unity.inputsystem` and `com.unity.test-framework`, and add `"testables": ["com.unity.inputsystem"]`.

- [ ] **Step 3: Write the assembly definitions**

  | asmdef | References | Settings |
  |---|---|---|
  | `Hoverboard.Simulation` | none | `noEngineReferences: true`, `rootNamespace: Hoverboard.Simulation` |
  | `Hoverboard.Game` | `Hoverboard.Simulation`, `Unity.InputSystem`, `Unity.RenderPipelines.Universal.Runtime`, `Unity.RenderPipelines.Core.Runtime` | none |
  | `Hoverboard.Editor` | `Hoverboard.Game`, `Hoverboard.Simulation` | Editor only |
  | `Hoverboard.Simulation.Tests` | `Hoverboard.Simulation` | Editor only; `overrideReferences` with `nunit.framework.dll`; `defineConstraints: ["UNITY_INCLUDE_TESTS"]`; `optionalUnityReferences: ["TestAssemblies"]` |
  | `Hoverboard.Game.Tests` | Same as above, plus `Hoverboard.Game`, `Unity.InputSystem`, `Unity.InputSystem.TestFramework` | Editor only |
  | `Hoverboard.Game.PlayTests` | `Hoverboard.Game`, `Hoverboard.Simulation`, NUnit | All platforms |

- [ ] **Step 4: Write `tools/unity.sh` and `tools/test.sh`**

  `unity.sh`:
  - Reads `m_EditorVersion:` from `game/ProjectSettings/ProjectVersion.txt`.
  - Prints `/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents/MacOS/Unity`.
  - Exits 1 with `Unity $VER not installed` if the binary is missing.

  `test.sh`:
  - Refuses to run while `game/Temp/UnityLockfile` exists, printing `Close the Unity editor first`.
  - Runs `"$(tools/unity.sh)" -batchmode -nographics -projectPath game -runTests -testPlatform <EditMode|PlayMode> -testResults artifacts/<platform>.xml -logFile artifacts/<platform>.log`.
  - Prints the `total`, `passed` and `failed` attributes of the `<test-run>` element.
  - Exits 0 only if the results file exists and shows `failed="0"`. A compile error produces no results file, which counts as a failure.
  - `all` runs EditMode, then PlayMode.

- [ ] **Step 5: Write the failing guard tests in `GuardTests.cs`**

```csharp
[Test] public void SimulationAssembly_HasNoEngineReference() =>
    Assert.That(typeof(SimConstants).Assembly.GetReferencedAssemblies().Select(a => a.Name),
        Has.None.StartsWith("UnityEngine"));

[Test] public void SimulationSource_UsesNoClockOrUnseededRandom() {
    var dir = Path.Combine(Application.dataPath, "Hoverboard/Simulation");
    var bad = new Regex(@"\bUnityEngine\b|\bDateTime\b|\bStopwatch\b|Environment\.TickCount|new\s+(System\.)?Random\s*\(");
    var hits = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories)
        .Where(f => bad.IsMatch(File.ReadAllText(f)));
    Assert.That(hits, Is.Empty);
}
```

- [ ] **Step 6: Run `tools/test.sh editmode`.** Expected: FAIL. `SimConstants` doesn't exist yet, so there are no results.
- [ ] **Step 7: Create `SimConstants`, then run `tools/test.sh editmode`.** Expected: PASS (2 tests).
- [ ] **Step 8: Commit**

```bash
git add .gitignore .gitattributes tools game docs
git commit -m "chore: Unity 6 URP project, assemblies, command-line test runner"
```

---

### Task 2: Deterministic core: random numbers, input and state hash

From here on, paths are relative to `game/Assets/Hoverboard/`.

**Files:**
- Create: `Simulation/Core/SimRandom.cs`, `Simulation/Core/StateHash.cs`, `Simulation/Input/RiderInput.cs`
- Test: `Tests/Simulation/CoreTests.cs`

**Interfaces:**
- Produces: `public struct SimRandom`:
  - `SimRandom(uint seed)`. A seed of 0 becomes `0x9E3779B9`.
  - `uint NextUInt()` (xorshift32) and `uint State { get; }`.
  - `float NextFloat()`, in [0, 1).
  - `float Range(float min, float max)` and `int Range(int minInclusive, int maxExclusive)`.
- Produces: `public struct RiderInput`:
  - Axes: `float Steer` (−1 left … +1 right), `float Throttle` and `float Brake` (0..1).
  - Presses: `sbyte TrickSlot` (−1 none, 0–3), `byte TrickTaps` (taps of that slot this tick), `bool Boost` and `bool UseItem`.
  - `static RiderInput Neutral`: TrickSlot −1, everything else 0 or false.
  - `RiderInput Sanitized()`.
- Produces: `public struct StateHash`, FNV-1a 64-bit:
  - `void Add(float v)` hashes `BitConverter.SingleToInt32Bits(v)`.
  - `void Add(int v)`, `void Add(uint v)`, `void Add(bool v)`.
  - `ulong Value { get; }`.

- [ ] **Step 1: Write the failing tests**

```csharp
SimRandom_SameSeed_SameSequence            // two SimRandom(42): 1000 NextUInt() equal
SimRandom_DifferentSeeds_Differ            // seeds 1 and 2: first 10 values not all equal
SimRandom_ZeroSeed_DoesNotStick            // SimRandom(0): first 10 values contain a non-zero value
SimRandom_NextFloat_InUnitRange            // 10000 samples: all >= 0f and < 1f
SimRandom_IntRange_IsInclusiveExclusive    // 10000 Range(0,4): min 0, max 3, every value appears
RiderInput_Sanitized_ClampsAndRejectsNaN   // Steer NaN -> 0; Steer 3 -> 1; Throttle -1 -> 0; Brake 2 -> 1; TrickSlot 7 -> -1 with TrickTaps 0
StateHash_SameValues_SameHash
StateHash_DifferentValue_DifferentHash     // Add(1f) vs Add(1.0000001f)
StateHash_OrderMatters                     // Add(1),Add(2) != Add(2),Add(1)
```

- [ ] **Step 2: Run `tools/test.sh editmode`.** Expected: FAIL (compile error, so no results).
- [ ] **Step 3: Implement the three types as specified in Interfaces.**
- [ ] **Step 4: Run `tools/test.sh editmode`.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(sim): seeded random, rider input, state hash`.

---

### Task 3: Track model

**Files:**
- Create: `Simulation/Track/TrackFrame.cs`, `Simulation/Track/TrackPath.cs`, `Simulation/Track/TrackFeatures.cs`, `Simulation/Track/TrackDefinition.cs`
- Test: `Tests/Simulation/TrackTests.cs`, `Tests/Simulation/Support/TrackFixtures.cs`

**Interfaces:**
- Produces: `public readonly struct TrackFrame`, with `Vector3 Position, Forward, Right, Up` (System.Numerics), `float Curvature` and `float HalfWidth`.
- Produces: `public sealed class TrackPath`:
  - `TrackPath(IReadOnlyList<Vector3> controlPoints, IReadOnlyList<float> halfWidths, bool closed, float sampleSpacing = 1f)`
  - `float Length` and `bool Closed`.
  - `TrackFrame Sample(float s)`: wraps if the path is closed, clamps if it's open.
- Produces, in `TrackFeatures.cs`:
  - `public readonly struct Ramp { float SStart, SLip, LaunchAngleDeg; float LipHeight => (SLip - SStart) * MathF.Tan(LaunchAngleDeg * MathF.PI / 180f); }`
  - `public readonly struct BoostPad { float S, Length, LateralMin, LateralMax; }`
  - `public readonly struct ItemBoxSlot { float S, Lateral; }`
  - `public sealed class Shortcut { TrackPath Path; float EntryS, ExitS, GateLateralMin, GateLateralMax; bool HasWalls; }`
- Produces: `public sealed class TrackDefinition`:
  - Basics: `string Id`, `string DisplayName`, `bool IsNight`, `TrackPath Main`, `int Laps`, `float LapLength => Main.Length`.
  - Features: `IReadOnlyList<Ramp> Ramps`, `IReadOnlyList<BoostPad> BoostPads`, `IReadOnlyList<ItemBoxSlot> ItemBoxes`, `IReadOnlyList<Shortcut> Shortcuts`.
  - `float[] MedalSeconds`, ordered gold, silver, bronze.
  - `TrackFrame SampleRider(int pathId, float s)`: pathId 0 is the main path, and k is `Shortcuts[k-1]`.
  - `float GroundHeight(int pathId, float s)`: the ramp wedge height on the main path, 0 elsewhere.
  - `float MainEquivalentS(int pathId, float s)`.
  - `(float s, float lateral, float distanceBehindLine) GridSlot(int index)`.
  - `TrackDefinition WithLaps(int laps)`.
- Produces, for tests only:
  - `TrackFixtures.TestOval(bool withShortcut = false)`
  - `TrackFixtures.Arc(float radius, bool turnRight, float halfWidth = 8f)`
  - `TrackFixtures.Straight(float length, float halfWidth = 8f)`

**Rules:**
- **Centreline:** centripetal Catmull-Rom through the control points, resampled every `sampleSpacing` metres by arc length. Half widths are interpolated linearly between control points.
- **Frame:**
  - `Up` is world up, re-orthogonalised against `Forward` (no banking in 1a).
  - `Right = Normalize(Cross(Up, Forward))`.
  - `Curvature = Dot(dForward/ds, Right)`.
- **Shortcut progress:** `MainEquivalentS = EntryS + (s / shortcut.Path.Length) * span`, where `span` is the forward distance from `EntryS` to `ExitS`. Handle wrapping past the line.
- **Grid:**
  - 2 columns at lateral −2.5 and +2.5. Slot i is in column `i % 2`, row `i / 2`.
  - Rows are 5 m apart, and the first row is 6 m behind the line.
  - A slot's `s` is `LapLength - distanceBehindLine`.
- **Test oval:**
  - Two 200 m straights and two right-turning semicircles of radius 40 m. Flat, half width 8, 3 laps.
  - One ramp, `SStart` 104 to `SLip` 110, at 25°.
  - With `withShortcut`, add a 60 m wall-less shortcut across the first curve: entry 220, exit 330, gate lateral 3..7.

- [ ] **Step 1: Write the failing tests**

```csharp
TestOval_Length_MatchesGeometry              // Assert.AreEqual(400 + 2*MathF.PI*40, oval.LapLength, 0.01f * that)
Sample_ClosedPath_WrapsAround                // Sample(-1) ≈ Sample(L-1); Sample(L+5) ≈ Sample(5)  (positions within 0.01 m)
Frame_IsOrthonormal                          // 50 samples: |F|,|R|,|U| = 1 ±1e-3; pairwise dots ≈ 0 ±1e-3
Right_PointsToPositiveX_WhenHeadingPositiveZ // Straight(100).Sample(50).Right ≈ (1,0,0)
Curvature_RightTurn_IsPositiveInverseRadius  // Arc(40, turnRight:true), built from p(θ) = (40(1−cosθ), 0, 40 sinθ): mid-arc Curvature = +1/40 ±5%
Curvature_LeftTurn_IsNegative
GroundHeight_RisesAlongRamp_ZeroElsewhere    // oval: GroundHeight(0,107) = 3*tan25°; at 110 = LipHeight; at 111 = 0; at 50 = 0
MainEquivalentS_OnShortcut_Interpolates      // withShortcut: MainEquivalentS(1, 30) = 220 + 0.5*110 = 275
GridSlot_RowsAndColumns                      // slot0 (lat −2.5, behind 6); slot1 (+2.5, 6); slot2 (−2.5, 11); slot5 (+2.5, 16)
WithLaps_ReturnsCopyWithNewLapCount_OriginalUnchanged
```

- [ ] **Step 2: Run `tools/test.sh editmode`.** Expected: FAIL.
- [ ] **Step 3: Implement the track types and `TrackFixtures` following the rules above.**
- [ ] **Step 4: Run `tools/test.sh editmode`.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(sim): spline track model with ramps, pads, boxes, shortcuts`.

---

### Task 4: Stats, boards and tuning values

**Files:**
- Create: `Simulation/TuningSet.cs`, `Simulation/Riders/RiderStats.cs`, `Simulation/Riders/BoardDefinition.cs`, `Simulation/Riders/RiderTuning.cs`, `Simulation/Riders/StatModel.cs`
- Test: `Tests/Simulation/StatModelTests.cs`

**Interfaces:**
- Produces: `public struct RiderStats { float TopSpeed, Acceleration, Cornering, Balance; }`. Each stat is 0..1, and `RiderStats.Full` has all four at 1.
- Produces: `public sealed class BoardDefinition { string Id, Name; float MaxSpeedMul, AccelMul, GripMul, LateralAccelMul; }`.
- Produces: `public static class Boards`, with `BoardDefinition Allround, Rocket, Carver` and `IReadOnlyList<BoardDefinition> All`:

  | Board | MaxSpeedMul | AccelMul | GripMul | LateralAccelMul |
  |---|---|---|---|---|
  | `allround` | 1 | 1 | 1 | 1 |
  | `rocket` | 1.03 | 0.92 | 0.85 | 0.90 |
  | `carver` | 0.97 | 1.05 | 1.20 | 1.12 |

- Produces: `public struct RiderTuning { float MaxSpeed, Accel, Grip, MaxLateralAccel, SteerLateralSpeed, LandingTolerance; }`.
- Produces: `public static class StatModel { static RiderTuning Derive(RiderStats stats, BoardDefinition board, TuningSet t); }`.
- Produces: `public sealed class TuningSet`: public fields with the defaults below, plus `TuningSet Clone()`. Every later task reads its numbers from here.
  - **Speed:** `BaseMaxSpeed 28`, `MaxSpeedBonusAtFullStat 0.02`, `BaseAccel 9`, `AccelBonusAtFullStat 0.25`, `ReverseMaxSpeed 8`, `BrakeDecel 25`, `CoastDecel 3`.
  - **Handling:** `BaseGrip 6`, `GripBonusAtFullStat 0.25`, `BaseMaxLateralAccel 22`, `LateralAccelBonusAtFullStat 0.15`, `SteerLateralSpeed 14`, `DriftFraction 0.15`, `AirControl 0.3`.
  - **Walls and bumps:** `WallSpeedLossAtHardHit 0.15`, `RiderHalfWidth 0.5`, `BumpRadius 0.8`.
  - **Jumps and tricks:** `Gravity 20`, `TakeoffWindowBefore 0.35`, `TakeoffWindowAfter 0.2`, `LandingToleranceBase 0.05`, `LandingToleranceAtFullBalance 0.15`, `CrashSeconds 0.6`, `CrashSpeedFactor 0.4`.
  - **Boost:** `BoostSpeedMultiplier 1.3`, `BoostAccelMultiplier 1.5`, `BoostSecondsPerTrickSecond 1.6`, `MaxStoredBoost 4`, `BoostChargeSeconds 1.5`, `BoostPadSeconds 1.0`.
  - **Race:** `FallRespawnSeconds 1.0`, `FinishTimeoutSeconds 30`, `CountdownSeconds 3`, `TimeAttackCapSeconds 600`.
  - **Items:** `ItemBoxRespawnSeconds 3`, `PickupRadius 1.5`, `ShockwaveRadius 12`, `WobbleSeconds 0.8`, `WobbleSpeedFactor 0.6`, `SlickLifetime 20`, `SlickArmSeconds 1`, `SpinSeconds 0.8`, `SpinSpeedFactor 0.5`, `ShieldSeconds 15`, `BoostItemSeconds 1.5`.

**Formula:**
- Clamp every stat to [0, 1] first, treating NaN as 0.
- `MaxSpeed = BaseMaxSpeed * (1 + MaxSpeedBonusAtFullStat * TopSpeed) * board.MaxSpeedMul`.
- Accel, Grip and MaxLateralAccel follow the same pattern, using the Acceleration, Cornering and Cornering stats respectively, each with its own board multiplier.
- `LandingTolerance = LandingToleranceBase + (LandingToleranceAtFullBalance - LandingToleranceBase) * Balance`.
- `SteerLateralSpeed = t.SteerLateralSpeed`.

- [ ] **Step 1: Write the failing tests**

```csharp
Derive_ZeroStatsAllround_EqualsBaseValues      // MaxSpeed 28, Accel 9, Grip 6, MaxLateralAccel 22, LandingTolerance 0.05
Derive_FullTopSpeed_AddsTwoPercent             // MaxSpeed 28.56 ±1e-4
Derive_FullBalance_LandingToleranceIs0_15
Derive_ClampsStats                             // TopSpeed 5 == TopSpeed 1; −1 == 0; NaN == 0
Boards_EachPairDiffersInAtLeastTwoMultipliers
Boards_NoBoardBeatsAnotherOnEveryMultiplier    // for every ordered pair (a,b), some multiplier of a < b's
TuningSet_Clone_IsIndependent
```

- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(sim): rider stats, boards, tuning set`.

---

### Task 5: Rider motor (riding, walls, racing line, shortcuts, progress)

**Files:**
- Create: `Simulation/Riders/RiderState.cs`, `Simulation/Riders/RiderMotor.cs`, `Simulation/Riders/MotorEvents.cs`
- Test: `Tests/Simulation/RiderMotorTests.cs`

**Interfaces:**
- Consumes: `TrackDefinition`, `RiderTuning`, `TuningSet`, `RiderInput`.
- Produces: `public struct RiderState`, defined here in full. Later tasks only use it.
  - **Position:** `int PathId`, `float S`, `float Lateral`, `float LateralVelocity`, `float Speed`, `float Height`, `float VerticalVelocity`, `bool Airborne`.
  - **Progress:** `float Progress`, the unwrapped main-equivalent metres since the line.
  - **Timers:** `float CrashTimer`, `float WobbleTimer`, `float SpinTimer`, `float RespawnTimer`, `float ShieldTimer`.
  - **Boost and items:** `float BoostStored`, `float BoostActiveTimer`, `ItemType HeldItem`, `bool ShieldUp`.
  - **Other:** `TrickAttempt Trick`, `bool WallContact`, `int FinishTick` (−1 until finished), `float StuckTimer`, `int HighestLapIndex`.
  - `static RiderState AtGrid(TrackDefinition track, int slot)` sets `Progress = -distanceBehindLine`, `FinishTick = -1` and `HighestLapIndex = 0`.
  - `ItemType` and `TrickAttempt` are declared here as an empty enum stub and a struct stub. Tasks 6 and 7 fill them in.
- Produces: `[Flags] public enum MotorEvents { None = 0, WallHit = 1, Launched = 2, Landed = 4, EnteredShortcut = 8, ExitedShortcut = 16, FellOff = 32, Respawned = 64 }`.
- Produces: `public static class RiderMotor { static MotorEvents Step(ref RiderState r, in RiderInput input, in RiderTuning tune, TuningSet t, TrackDefinition track, float dt); }`.

**Algorithm, run in this order each tick:**

1. **Respawn.** If `RespawnTimer > 0`, count it down. When it reaches 0, place the rider on path 0 at the shortcut's `EntryS`, laterally at the gate centre, with `Speed = 0`. Raise `Respawned` and return.
2. **Effective input.** While `CrashTimer`, `SpinTimer` or `RespawnTimer` is above 0, the input counts as Neutral.
3. **Speed along the track.**
   - The speed cap is `maxEff = tune.MaxSpeed`. Multiply it by `BoostSpeedMultiplier` while boost is active, and by `WobbleSpeedFactor` while wobbling. Multiply acceleration by `BoostAccelMultiplier` while boost is active.
   - With throttle, `Speed += accel * Throttle * dt`, capped at `maxEff`.
   - Above `maxEff`, speed decays toward `maxEff` by `CoastDecel * dt`.
   - With brake, `Speed -= BrakeDecel * Brake * dt`, floored at `-ReverseMaxSpeed`.
   - With neither, speed moves toward 0 by `CoastDecel * dt`.
4. **Sideways movement.** With `κ = SampleRider(PathId, S).Curvature`:
   - `push = -κ * Speed²`
   - `slide = Sign(push) * Max(0, |push| - tune.MaxLateralAccel)`
   - `target = Steer * tune.SteerLateralSpeed * Clamp(|Speed| / 8, 0, 1)`. Multiply it by `AirControl` in the air and by 0.5 while wobbling.
   - `LateralVelocity += ((target - LateralVelocity) * tune.Grip + push * DriftFraction + slide) * dt`
   - `Lateral += LateralVelocity * dt`
5. **Walls and shortcut gates.** On a path with walls, `limit = HalfWidth - RiderHalfWidth`.
   - **Hitting a wall** (crossing `limit`): `impact = |LateralVelocity|`, then `Speed *= 1 - WallSpeedLossAtHardHit * Min(1, impact / 10)`. Set Lateral to `±limit` and LateralVelocity to 0. Raise `WallHit` only if the rider wasn't already in contact, and keep `WallContact` up to date.
   - **Shortcut gate:** on the main path, if `S` crosses `EntryS` going forward with Lateral inside the gate range, there's no wall on that side. Switch to the shortcut: `PathId = k`, `S = 0`, `Lateral -= gateCentre`, and raise `EnteredShortcut`.
   - **Falling off:** on a wall-less shortcut, `|Lateral| > HalfWidth` raises `FellOff` and sets `RespawnTimer = FallRespawnSeconds`.
6. **Advance.**
   - `S += Speed * dt / Max(0.2f, 1 - κ * Lateral)`. Closed paths wrap.
   - On a shortcut, `S >= Path.Length` puts the rider back on the main path at `S = ExitS + overshoot`, with Lateral clamped. Raise `ExitedShortcut`.
   - Vertical movement is a no-op until Task 6: `Height = GroundHeight`.
7. **Progress.**
   - `ds = MainEquivalentS(after) - MainEquivalentS(before)`.
   - If `|ds| > LapLength / 2`, adjust it by ∓`LapLength`.
   - `Progress += ds`.
   - Respawning goes through the same rule, so the lost distance is subtracted.

- [ ] **Step 1: Write the failing tests** (on `TestOval` with the Allround board and zero stats, unless a test says otherwise)

```csharp
FullThrottle_FromRest_ReachesTopSpeedInAbout3_1s // speed after 2.5 s < 27; after 3.2 s >= 27.9
NoInput_CoastsToStop                              // from 28 m/s: |Speed| < 0.05 within 10 s
Brake_HeldFromRest_ReversesTo8                    // after 2 s: Speed == -8 ±0.01
HoldingSteerRight_OnStraight_ClampsAtWall         // Lateral never exceeds 7.5; WallHit raised exactly once
HardWallImpact_Loses15Percent_GentleLosesLess     // impact 10 m/s: Speed ×0.85 ±0.005; impact 2 m/s: ×0.97 ±0.005
InsideLine_OnRightCurve_AdvancesFaster            // Arc(40,right): lateral +5 vs −5 at 20 m/s for 1 s: S(+5) > S(−5)
NoSteer_BelowGripLimit_DriftsOutwardSlowly        // Arc(40,right) at 28 m/s for 1 s: Lateral decreases by 0.1–1.0 m
AboveGripLimit_SlidesOutwardFast                  // Arc(20,right) at 28 m/s for 1 s: Lateral decreases by > 2 m, or wall contact
Progress_ReversingOverLine_DecreasesContinuously  // start S=2, Progress=2; reverse until S wraps to L−3: Progress == −3 ±0.1; no tick changes Progress by > 1 m
Progress_ForwardLap_EqualsLapLength               // one lap from S=0: Progress == L ±0.5
Shortcut_ThroughGate_SwitchesAndExitsAtExitS      // withShortcut, lateral 5 at EntryS: EnteredShortcut, PathId 1; later ExitedShortcut, PathId 0, S ≈ 330
Shortcut_OutsideGate_StaysOnMain                  // lateral 0 at EntryS: PathId stays 0
Shortcut_FallOff_RespawnsAtEntryAfter1s_LosesProgress // steer off the wall-less shortcut: FellOff; 60 ticks later Respawned at S=220 with Speed 0; Progress lower than before the fall
```

- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement `RiderState`, `MotorEvents` and `RiderMotor.Step` following the algorithm.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(sim): arcade rider motor in track space`.

---

### Task 6: Ramps, tricks, landing, crashes and boost

**Files:**
- Create: `Simulation/Tricks/TrickDefinition.cs`, `Simulation/Tricks/TrickCatalog.cs`, `Simulation/Tricks/TrickSystem.cs`, `Simulation/Tricks/RampMath.cs`, `Simulation/Riders/BoostSystem.cs`
- Modify: `Simulation/Riders/RiderState.cs` (fill in `TrickAttempt`) and `Simulation/Riders/RiderMotor.cs` (add vertical movement)
- Test: `Tests/Simulation/TrickTests.cs`, `Tests/Simulation/BoostTests.cs`

**Interfaces:**
- Produces: `public enum TrickKind { Grab, Spin, Flip }` and `public sealed class TrickDefinition { string Id, Name; TrickKind Kind; float SmallSeconds, BigSeconds; }`.
- Produces: `public sealed class TrickCatalog`:
  - `TrickCatalog(IReadOnlyList<TrickDefinition> tricks)`, `IReadOnlyList<TrickDefinition> All`, and an indexer `TrickDefinition this[int i]`.
  - `bool ValidateLoadout(int[] loadout)`: true only for exactly 4 distinct, in-range indices.
  - `static TrickCatalog Default`, in this order:

  | # | Id | Kind | Small (s) | Big (s) |
  |---|---|---|---|---|
  | 0 | `grab` | Grab | 0.35 | 0.60 |
  | 1 | `spin` | Spin | 0.45 | 0.80 |
  | 2 | `kickflip` | Flip | 0.50 | 0.90 |
  | 3 | `tailwhip` | Spin | 0.55 | 1.00 |
  | 4 | `backflip` | Flip | 0.70 | 1.20 |
  | 5 | `superman` | Grab | 0.80 | 1.35 |
  | 6 | `corkscrew` | Spin | 0.90 | 1.50 |
  | 7 | `doubleback` | Flip | 1.00 | 1.70 |

- Produces: `public struct TrickAttempt { bool WindowOpen; float WindowAfterLaunchLeft; sbyte Slot; byte Taps; bool Performing; int TrickIndex; bool IsBig; float Duration; float Elapsed; }`.
- Produces: `public static class RampMath { static float Airtime(float speed, Ramp ramp, float gravity); }`, where `vz = speed * sin(angle)` and the airtime is `(vz + sqrt(vz² + 2·g·LipHeight)) / g`.
- Produces: `public enum TrickOutcome { None, Landed, Crashed }`.
- Produces: `public static class TrickSystem`:
  - `static void PreMotor(ref RiderState r, in RiderInput input, int[] loadout, TrickCatalog catalog, TrackDefinition track, TuningSet t, float dt)`: opens and closes the take-off window, registers taps and advances `Elapsed`.
  - `static TrickOutcome OnLanded(ref RiderState r, in RiderTuning tune, TuningSet t)`.
- Produces: `public static class BoostSystem`:
  - `static bool PreMotor(ref RiderState r, in RiderInput input, TrackDefinition track, TuningSet t, float dt)`: handles R presses and boost pads, counts down `BoostActiveTimer`, and returns true when a boost starts.
  - `static void AddReward(ref RiderState r, float seconds, TuningSet t)`.

**Rules:**

- **Vertical movement** (in `RiderMotor`):
  - On the ground, `Height = GroundHeight(PathId, S)`.
  - When a grounded rider passes `SLip`: `Airborne = true`, `VerticalVelocity = Speed * sin(angle)`, and raise `Launched`.
  - In the air, each tick: `Height += VerticalVelocity * dt`, then `VerticalVelocity -= Gravity * dt`.
  - Landing happens when `Height <= GroundHeight` and `VerticalVelocity < 0`. Snap Height to the ground and raise `Landed`.
- **Take-off window:**
  - It opens when a grounded rider is before the lip and within `Speed * TakeoffWindowBefore` metres of it. It closes `TakeoffWindowAfter` seconds after launch.
  - Inside the window, the first press sets `Slot`. More presses of the same slot add to `Taps`, and `Taps >= 2` means the big version.
  - Presses of other slots are ignored. Presses outside a window do nothing.
  - The trick starts performing at launch, or at the first press if that comes after launch. `Elapsed` counts from the start.
  - Upgrading to big before the window closes switches `Duration` to `BigSeconds`.
- **Landing:** with `remaining = Duration - Elapsed`:
  - If `remaining <= tune.LandingTolerance`, the trick lands: `AddReward(Duration * BoostSecondsPerTrickSecond)`, capped at `MaxStoredBoost`.
  - Otherwise the rider crashes: `CrashTimer = CrashSeconds`, `Speed *= CrashSpeedFactor` and `BoostActiveTimer = 0`.
  - Landing with no trick has no effect.
- **Boost:**
  - An R press (a new press, not a hold) with `BoostStored > 0`, while not crashed, adds `Min(BoostChargeSeconds, BoostStored)` to `BoostActiveTimer` and takes the same amount from `BoostStored`.
  - Crossing a boost pad sets `BoostActiveTimer = Max(timer, BoostPadSeconds)` and leaves `BoostStored` alone.

- [ ] **Step 1: Write the failing tests** (on `TestOval`: ramp 104→110 at 25°, lip height 2.80 m)

```csharp
RampMath_Airtime_At28_25Deg_Is1_385                  // ±0.005
Ramp_RiderAt28_AirtimeMatchesRampMath                // ticks airborne / 60 == RampMath.Airtime ±2 ticks
GroundHeight_RiderClimbsWedge_BeforeLaunch           // at S=107 grounded: Height == 3*tan25° ±0.01
ShortTrick_InWindow_Lands_AddsBoost                  // "spin" small (0.45 s): Landed; BoostStored == 0.72 ±0.001
TrickTooLong_Crashes                                 // "doubleback" big (1.7 s): Crashed; CrashTimer 0.6; Speed ×0.4 at touchdown
DoubleTap_InWindow_PerformsBig                       // taps on two consecutive ticks: IsBig, Duration == BigSeconds
SecondTap_AfterLaunchWithin0_2s_StillUpgradesToBig
Tap_OutsideWindow_DoesNothing                        // press on the straight at S=50: no attempt; no crash on the next landing
OtherSlot_InWindow_IsIgnored                         // slot 0 then slot 2: TrickIndex is slot 0's
Balance_WidensLandingTolerance                       // custom catalog trick with Duration = airtime + 0.10: zero Balance → Crashed; full Balance → Landed
Crashed_IgnoresInput                                 // during CrashTimer, full throttle does not raise Speed
Crash_CostsAboutOneSecond                            // two riders at 28 m/s, one crashes: the time gap at +300 m is 0.85–1.30 s
Catalog_Default_HasEightTricks_BigLongerThanSmall
ValidateLoadout_Cases                                // {0,1,2,3} true; {0,1,2} false; {0,0,1,2} false; {0,1,2,8} false; null false
Boost_Press_SpendsOneCharge                          // BoostStored 4 → after press: Active 1.5, Stored 2.5
Boost_Press_WithNothingStored_DoesNothing
Boost_RaisesTopSpeed30Percent_ThenDecays             // during boost Speed → 36.4 ±0.1; 3 s after it ends Speed ≤ 28.1
BoostPad_GivesOneSecond_WithoutSpendingStored
BoostReward_CappedAtFour
```

- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement following the rules.** Within each rider's update, the order is `BoostSystem.PreMotor`, then `TrickSystem.PreMotor`, then `RiderMotor.Step`, then `TrickSystem.OnLanded` (only when `Landed` was raised).
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(sim): ramps, take-off window tricks, crashes, boost`.

---

### Task 7: Items

**Files:**
- Create: `Simulation/Items/ItemTable.cs`, `Simulation/Items/Hazard.cs`, `Simulation/Items/ItemSystem.cs`
- Modify: `Simulation/Riders/RiderState.cs` (fill in the `ItemType` values)
- Test: `Tests/Simulation/ItemTests.cs`

**Interfaces:**
- Produces: `public enum ItemType { None, Shockwave, Slick, Shield, Boost }`.
- Produces: `public static class ItemTable { static ItemType Pick(int position, int riderCount, ref SimRandom rng); }`.
  - `position` is 1-based. The weight group is `(position - 1) * 3 / riderCount`. A race with a single rider uses Middle.

  | Group | Shockwave | Slick | Shield | Boost |
  |---|---|---|---|---|
  | Front (0) | 20 | 40 | 40 | 0 |
  | Middle (1) | 25 | 25 | 25 | 25 |
  | Back (2) | 35 | 10 | 10 | 45 |

- Produces: `public struct Hazard { int PathId; float S, Lateral, Age; int Owner; }`.
- Produces: `public enum ItemHit { PickedUp, Used, ShieldBlocked, Wobbled, SpunOut }`.
- Produces: `public sealed class ItemSystem`:
  - `ItemSystem(TrackDefinition track, TuningSet t, bool enabled)`.
  - `IReadOnlyList<Hazard> Hazards` and `bool BoxActive(int slot)`.
  - `void Step(RiderState[] riders, ReadOnlySpan<RiderInput> inputs, IReadOnlyList<int> standings, ref SimRandom rng, float dt, List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)`.
  - `void AddToHash(ref StateHash h)`.

**Rules:**

- **Pickup:** a rider qualifies when it's on path 0, has `HeldItem == None` and has `Height - GroundHeight < 2`.
  - A qualifying rider within `PickupRadius` (both Δs and Δlateral) of an active box takes `Pick(position, …)`, and the box goes inactive for `ItemBoxRespawnSeconds`.
  - A rider already holding an item passes through, and the box stays active.
- **Using an item:** on a new `UseItem` press, if the rider holds an item and isn't crashed, spun out or respawning:
  - **Shockwave** hits every other rider within `ShockwaveRadius`, measured in track space (main-equivalent Δs with wrap, plus Δlateral). A shielded rider loses the shield instead. Everyone else gets `WobbleTimer = WobbleSeconds`.
  - **Slick** leaves a hazard at the rider's `S - 2` and lateral, for `SlickLifetime`. It hits the first grounded rider within `PickupRadius`, but ignores its owner while `Age < SlickArmSeconds`. A shield blocks it and is used up. Otherwise the rider gets `SpinTimer = SpinSeconds` and `Speed *= SpinSpeedFactor`. Either way, the hazard is removed.
  - **Shield** sets `ShieldUp = true` and `ShieldTimer = ShieldSeconds`.
  - **Boost** adds `BoostItemSeconds` to `BoostActiveTimer`.
- **Disabled** (Time Attack): no boxes are active, and `Step` does nothing.

- [ ] **Step 1: Write the failing tests**

```csharp
ItemTable_Leader_NeverGetsBoost                   // 10k draws, position 1 of 6
ItemTable_LastPlace_BoostIsMostCommon             // position 6 of 6
ItemTable_DistributionMatchesWeights              // 20k draws per group: each share within ±2 points of its weight
ItemTable_SingleRider_UsesMiddleWeights
PassingBox_EmptySlot_PicksItem_BoxRespawnsAfter3s // BoxActive false for 180 ticks, true at 181
PassingBox_HoldingItem_KeepsItem_BoxStaysActive
Shockwave_HitsWithin12m_NotBeyond_NotSelf         // riders at Δs 5, 11, 13 → wobble, wobble, none; the user is unaffected
Shield_BlocksOneShockwave_ThenGone                // ShieldUp false afterwards; WobbleTimer 0
Shield_ExpiresAfter15s
Slick_SpinsNextRiderThatHitsIt_AndDisappears      // SpinTimer 0.8; Speed ×0.5; Hazards empty
Slick_DoesNotHitOwnerInFirstSecond
Slick_ExpiresAfter20s
BoostItem_AddsOnePointFiveSecondsActive
Disabled_NoBoxesActive_NoPickups
```

- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(sim): item boxes, position-weighted items, shockwave/slick/shield/boost`.

---

### Task 8: Race simulation

**Files:**
- Create: `Simulation/Race/RaceMode.cs`, `Simulation/Race/RaceConfig.cs`, `Simulation/Race/SimEvent.cs`, `Simulation/Race/RaceResult.cs`, `Simulation/Race/RaceSimulation.cs`, `Simulation/Race/MedalRules.cs`
- Test: `Tests/Simulation/RaceSimulationTests.cs`, `Tests/Simulation/ReplayTests.cs`, `Tests/Simulation/MedalTests.cs`, `Tests/Simulation/Support/RaceHarness.cs`, `Tests/Simulation/Support/TestDrivers.cs`

**Interfaces:**
- Consumes: everything from Tasks 2–7.
- Produces: `public enum RaceMode { Solo, TimeAttack }`, `public enum RacePhase { Countdown, Racing, Finished }` and `public enum BotDifficulty { Easy, Normal, Hard }`. `BotDifficulty` is used in Task 9.
- Produces: `public sealed class RiderEntry { string Name; RiderStats Stats; BoardDefinition Board; int[] Loadout; bool IsBot; BotDifficulty Difficulty; int Outfit; }`. `Outfit` (0–2) is used only by presentation.
- Produces: `public sealed class RaceConfig { TrackDefinition Track; RaceMode Mode; IReadOnlyList<RiderEntry> Riders; uint Seed; TuningSet Tuning; TrickCatalog Tricks; void Validate(); }`.
  - `Validate` throws `ArgumentException` with a message that names the problem.
  - It enforces: Solo has 2–6 riders; Time Attack has exactly 1 rider, who isn't a bot; every loadout passes `ValidateLoadout`; no board is null.
- Produces: `public enum SimEventType { Go, Launched, TrickLanded, Crashed, WallHit, EnteredShortcut, FellOff, Respawned, BoostStarted, ItemPicked, ItemUsed, ShieldBlocked, Wobbled, SpunOut, LapCompleted, Finished, RaceOver }`.
- Produces: `public readonly struct SimEvent { SimEventType Type; int Rider; int Other; int Value; }`. `Value` holds the trick index, lap number or item type.
- Produces: `public sealed class RaceResult { IReadOnlyList<RiderResult> Order; }` and `public readonly struct RiderResult { int Rider; bool Dnf; float Seconds; float Progress; }`.
- Produces: `public sealed class RaceSimulation`:
  - `RaceSimulation(RaceConfig config)`.
  - Race state: `RaceConfig Config`, `int Tick`, `RacePhase Phase`, `float RaceSeconds` (counted from Go).
  - Riders: `int RiderCount`, `ref readonly RiderState Rider(int i)`, `RiderTuning Tuning(int i)`.
  - `int Lap(int i)`: 1-based, `floor(Progress / LapLength) + 1`, clamped to [1, Laps].
  - Race-wide: `IReadOnlyList<int> Standings`, `ItemSystem Items`, `IReadOnlyList<SimEvent> EventsThisTick`, `RaceResult Result` (null until Finished).
  - `void Step(ReadOnlySpan<RiderInput> inputs)` throws `ArgumentException` unless `inputs.Length == RiderCount`.
  - `ulong ComputeHash()` covers the tick, the rng state, every rider field, the items and the hazards.
- Produces: `public enum Medal { None, Bronze, Silver, Gold }` and `public static class MedalRules { static Medal Evaluate(float seconds, float[] medalSeconds); }`.
- Produces, for tests only:
  - `TestDrivers.FollowCentre(RaceSimulation sim, int i, float throttle = 1f) → RiderInput`: a proportional controller that steers toward lateral 0.
  - `RaceHarness.Run(RaceSimulation sim, Func<RaceSimulation,int,RiderInput> driver, int maxTicks, List<RiderInput[]> record = null)`.
  - `RaceHarness.Replay(RaceConfig cfg, List<RiderInput[]> inputs) → List<ulong>`: one hash per tick.

**Tick order (pinned):**

1. Sanitise the inputs.
2. **Countdown.** It lasts `CountdownSeconds × 60` ticks, during which every input is treated as Neutral. When it ends, emit `Go` and switch to Racing.
3. **Each rider, in index order:**
   - A finished rider gets `Throttle 0.5`, steers to hold its lateral, and gets no other input.
   - Then run Boost → Tricks → Motor → Landing, as in Task 6.
4. **Items:** `ItemSystem.Step`, using the rng seeded from `Config.Seed`.
5. **Bumping:** two riders on the same path closer than `2·BumpRadius` are separated equally along the line between them. Each gets `LateralVelocity ±2`, away from the other.
6. **Laps and finishing:**
   - With `idx = floor(Progress / LapLength)`, if `idx > HighestLapIndex` and `idx < Laps`, set `HighestLapIndex = idx` and emit `LapCompleted` with `Value = idx + 1` (the lap now starting).
   - When `Progress >= Laps·LapLength`, the rider finishes. Set `FinishTick` and emit `Finished`.
   - In Solo, the first finisher starts a timeout of `FinishTimeoutSeconds`. In Time Attack, the cap is `TimeAttackCapSeconds`.
7. **Standings:** finished riders by `FinishTick`, then everyone else by Progress, highest first. A tie goes to the lower index.
8. **Race end:** when everyone has finished, or the timeout or cap expires, Phase becomes Finished. Build the Result (unfinished riders are `Dnf`) and emit `RaceOver`.

- [ ] **Step 1: Write the failing tests**

```csharp
Countdown_ThreeSeconds_NoMovement_ThenGo            // after 179 ticks of full throttle every Speed is 0; tick 180 has Go
Solo_SixFollowCentreRiders_AllFinish_OnTestOval     // Phase Finished; 6 results, none Dnf, ordered by Seconds
LapCompleted_ValuesTwoAndThree_ThenFinished         // each rider: LapCompleted with Value 2, then 3, then Finished; no other LapCompleted
LapCompleted_NotGainedByReversingOverLine           // reverse back across the line, then forward across it: no extra LapCompleted; Lap(i) stays 1
FinishTimeout_EndsRace30sAfterFirstFinisher         // rider 1 never accelerates: RaceOver at firstFinishTick + 1800; rider 1 Dnf, ranked last by Progress
TimeAttack_SingleRider_NoItemBoxes_ResultHasTime
Config_Rejects_BadRiderCounts_AndLoadouts           // Solo with 1 or 7 riders; Time Attack with 2; loadout {0,0,1,2} → ArgumentException
Step_WrongInputCount_Throws
Bumping_SeparatesOverlappingRiders                  // two riders at the same S and lateral: after 1 tick, distance ≥ 2·BumpRadius − 0.01
Replay_SameConfigAndInputs_IdenticalHashEveryTick   // 6 riders, 3 laps, seeded random inputs with trick taps, boost and items; record, replay twice: hash lists equal
DifferentSeed_ChangesItemOutcome                    // same inputs with seeds 1 and 2: hash lists diverge after the first pickup
Medal_Evaluate_Thresholds                           // MedalSeconds {100,110,120}: 99→Gold, 100→Gold, 105→Silver, 119→Bronze, 121→None
```

- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement following the tick order.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(sim): race simulation with countdown, laps, finish timeout, replayable hash`.

---

### Task 9: Computer riders

**Files:**
- Create: `Simulation/Bots/BotProfile.cs`, `Simulation/Bots/BotBrain.cs`, `Simulation/Bots/BotController.cs`
- Test: `Tests/Simulation/BotTests.cs`

**Interfaces:**
- Consumes: `RaceSimulation`, `RampMath.Airtime`, `TrickCatalog`, `BotDifficulty`.
- Produces: `public readonly struct BotProfile`:
  - Fields: `float Throttle, LineNoise, DecisionInterval, CornerSafety, TrickErrorChance, ItemUseChance, ItemMaxDelay, ShortcutChance`.
  - A public constructor taking all eight fields, and `static BotProfile For(BotDifficulty d)`, which returns:

  | Difficulty | Throttle | LineNoise | DecisionInterval | CornerSafety | TrickErrorChance | ItemUseChance | ItemMaxDelay | ShortcutChance |
  |---|---|---|---|---|---|---|---|---|
  | Easy | 0.85 | 2.5 | 0.35 | 0.85 | 0.25 | 0.5 | 3.0 | 0 |
  | Normal | 0.95 | 1.5 | 0.20 | 0.95 | 0.10 | 0.8 | 1.5 | 0.5 |
  | Hard | 1.0 | 0.6 | 0.10 | 1.0 | 0.03 | 1.0 | 0.5 | 1.0 |

- Produces: `public sealed class BotBrain { BotBrain(int riderIndex, BotProfile profile, uint seed); RiderInput Think(RaceSimulation sim); }`.
- Produces: `public sealed class BotController { BotController(RaceConfig config); void FillInputs(RaceSimulation sim, Span<RiderInput> inputs); }`.
  - `FillInputs` writes only the bot slots.
  - Each bot's seed is `config.Seed * 7919 + index`.

**Behaviour (pinned):**

- **Racing line:**
  - Let `κa` be the mean curvature 10–30 m ahead. The target is `Clamp(κa * 400, -0.6, 0.6) * HalfWidth`, which aims for the inside of the coming turn.
  - Add a per-bot wander: `LineNoise · sin(2π·t/P + φ)`, with the period `P` drawn from 6–12 s and the phase `φ` seeded.
  - Shortcut: each lap, a seeded draw against `ShortcutChance` decides whether this lap takes the shortcut. If it does, within 60 m of `EntryS` the target becomes the gate centre.
- **Steering:** `Clamp((target - Lateral) * 0.4 - LateralVelocity * 0.15, -1, 1)`.
- **Speed:** if `κmax(0–40 m ahead) · Speed² > MaxLateralAccel · CornerSafety`, use throttle 0, and add brake 0.3 when it's over by more than 20%. Otherwise use the profile's `Throttle`.
- **Decision rate:** decisions are re-evaluated every `DecisionInterval` seconds. Steering updates every tick.
- **Tricks:**
  - When the take-off window opens, compute `air = RampMath.Airtime(Speed, ramp, g)`.
  - Pick the loadout trick (small or big) with the largest duration that is at most `air + LandingTolerance - 0.05`.
  - With probability `TrickErrorChance`, pick the next longer option instead.
  - A big trick is a tap on two consecutive window ticks.
- **Boost:** press when `BoostStored >= 1` and `|κ| < 0.005` for the next 40 m.
- **Items:** with probability `ItemUseChance`, use the item after a seeded delay in [0, `ItemMaxDelay`]:
  - Shockwave only when another rider is within 12 m.
  - Slick when a rider is behind, within 20 m.
  - The Boost item on a straight.
  - Shield immediately.
- **Stuck recovery:** if `|Speed| < 2` for 1.5 s while Racing (and not crashed, spun out or respawning), reverse with brake 1 for 0.6 s while steering toward lateral 0, then resume.

- [ ] **Step 1: Write the failing tests** (on `TestOval`, or `TestOval(withShortcut:true)` where stated)

```csharp
EveryDifficulty_FinishesThreeLaps                    // 6 bots, 2 per difficulty: all finish, none Dnf
Hard_BeatsEasy_OnAverage_Over10Seeds                 // mean finish time: Hard < Easy by > 3%
Hard_CrashesOnUnder10PercentOfJumps_EasyMoreThanHard // count Launched vs Crashed events over 10 races
Hard_TricksOnAtLeast80PercentOfJumps
Normal_UsesAtLeast60PercentOfItemsPicked
SameDifficulty_DifferentSeeds_RideDifferentLines     // mean |ΔLateral| over lap 2 > 0.5 m
Hard_TakesShortcut_Easy_Never                        // withShortcut, 3 laps: Hard has ≥ 2 EnteredShortcut; Easy 0
StuckBot_FacingWall_RecoversWithin3s                 // bot at lateral +7.5, Speed 0, against the wall on a curve: Progress gains > 10 m within 180 ticks
Bots_AreDeterministic                                // same config twice: identical hash lists
```

- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement following the behaviour.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(sim): computer riders with three difficulty levels`.

---

### Task 10: The two tracks and the balance targets

**Files:**
- Create: `Simulation/Content/TrackLibrary.cs`
- Test: `Tests/Simulation/TrackContentTests.cs`, `Tests/Simulation/BalanceTests.cs`

**Interfaces:**
- Produces: `public static class TrackLibrary { static TrackDefinition SkyPark(); static TrackDefinition NeonDistrict(); static IReadOnlyList<TrackDefinition> All; }`.
  - Sky Park: id `skypark`, daytime, a theme-park layout.
  - Neon District: id `neon`, with `IsNight = true`. It uses a **different** layout from Sky Park, tighter and with more corners. That's Claude's call, for variety.
- Produces, for tests only: `BalanceTests.ReferenceRace(TrackDefinition t, RiderStats s, BoardDefinition b, Action<RaceSimulation> tweak = null) → float seconds`.
  - The reference driver is a `BotBrain` using `new BotProfile(1.0f, 0f, 0.1f, 1.0f, 0f, 0f, 0f, 1.0f)`.
  - It drives a single-rider Time Attack config: no items, seed 1.

**Content rules, for both tracks:**
- **Shape:** 3 laps.
  - Lap length is 900–1100 m for Sky Park and 850–1050 m for Neon District.
  - Height varies by up to ±6 m. Half width is 7–10 m.
  - No self-intersection: non-adjacent samples are at least `2·maxHalfWidth` apart, or at least 6 m apart in height (bridges).
- **Ramps:** at least 3, including one of 15° with a 4 m run, one of 25° with a 6 m run, and one of 35° with an 8 m run.
  - At the speed expected through it, one ramp gives at most 0.9 s of airtime, and one gives at least 1.4 s.
- **Pickups:** at least 3 boost pads, and at least 2 rows of item boxes with 4 boxes across the width.
- **Shortcut:** at least 1 wall-less shortcut that saves time.

- [ ] **Step 1: Write the failing tests**

```csharp
// TrackContentTests, [TestCaseSource(All)]
Laps_AreThree
LapLength_InRange
RampCount_AtLeastThree_WithShortAndLongAirtime     // RampMath.Airtime at the reference speed through each ramp
BoostPads_AtLeastThree
ItemBoxRows_AtLeastTwo_FourAcross
Shortcut_AtLeastOne_WithoutWalls
NoSelfIntersection
NormalBot_LapTime_36To44Seconds                    // a single Normal bot, mean of laps 2–3
Shortcut_SavesAtLeastHalfASecond_ForReferenceDriver // time from EntryS to ExitS via the shortcut vs via the main path
MedalSeconds_GoldLessThanSilverLessThanBronze

// BalanceTests (SkyPark)
GearEdge_FullVsZeroStats_IsAbout2_5Percent         // (tZero − tFull) / tZero in [0.020, 0.030]
MissedBigTrick_CostsAboutAsMuchAsTheGearEdge       // race A lands the 35° ramp's big trick every lap; race B is forced to crash there once: tB − tA in [2.0, 4.0] s
Boards_ReferenceTimes_WithinOnePointFivePercent    // allround, rocket, carver
[Explicit] PrintReferenceTimes                     // logs the reference time for each track, for setting medals
```

- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Author both tracks in `TrackLibrary`** as control-point lists that meet the content rules. Then set the medal times:
  - Get the reference time `R` by running `PrintReferenceTimes` (pass `-testFilter PrintReferenceTimes` to the test runner).
  - Set `MedalSeconds` to gold `R × 1.03`, silver `R × 1.10`, bronze `R × 1.20`.
- [ ] **Step 4: Run `tools/test.sh editmode`.** Expected: PASS.

  If a balance test misses its band, tune only these `TuningSet` defaults: `MaxSpeedBonusAtFullStat`, `AccelBonusAtFullStat`, `GripBonusAtFullStat`, `BoostSecondsPerTrickSecond`, `BoostSpeedMultiplier`. Re-run the whole suite after each change, and record the final values in the commit message.
- [ ] **Step 5: Commit.** Message: `feat(content): Sky Park and Neon District tracks; balance targets pass`.

---

### Task 11: Track meshes and the day and night looks

**Files:**
- Create: `Game/Views/SimToUnity.cs`, `Game/Views/TrackView.cs`, `Game/Views/TrackMeshBuilder.cs`, `Game/Views/WorldLook.cs`, `Game/Views/SignFactory.cs`
- Test: `Tests/Game/TrackMeshBuilderTests.cs`, `Tests/Game/WorldLookTests.cs`

**Interfaces:**
- Consumes: `TrackDefinition`, `TrackFrame`.
- Produces: `public static class SimToUnity { static UnityEngine.Vector3 ToUnity(System.Numerics.Vector3 v); }`.
- Produces: `public sealed class TrackView : MonoBehaviour { void SetBoxActive(int slot, bool active); }`.
- Produces: `public static class TrackMeshBuilder { static TrackView Build(TrackDefinition track, WorldLook look); }`. The root's children are:
  - `Road`: a ribbon sampled every 2 m.
  - `Walls`: 1 m high, with gaps at shortcut gates and none along wall-less shortcuts.
  - `Ramps`: wedges whose top matches `GroundHeight`.
  - `BoostPads`, `ItemBoxes`, `StartLine` and `Shortcuts`.
  - `Signs`: at least a track-name sign above the start line and a "BOOST" sign before the first pad.
- Produces: `public sealed class WorldLook`:
  - `static WorldLook Day()`, `static WorldLook Night()`.
  - Materials `Road`, `Wall`, `Ramp`, `Pad`, `Box`, `NeonEdge`; plus `Color Sky` and `float BloomIntensity`.
  - `void ApplyToScene(Camera cam, Light sun)`.
  - **Day:** bright, saturated colours, and no bloom volume.
  - **Night:** a dark road, emissive neon edge strips along both walls (HDR intensity 4), and a global URP `Volume` with Bloom at threshold 1.0 and intensity 0.75.
- Produces: `public static class SignFactory { static GameObject Create(string text, Color frameColor, bool night); }`. A sign has three parts:
  - **Panel:** an unlit quad, `#0C0818` at night and white by day.
  - **Text:** a `TextMesh` using the built-in `LegacyRuntime.ttf`, font size 96 and character size 0.05. Its colour is `#9A96B0` at night and `#202020` by day, and it is never emissive.
  - **Frame:** four thin quads in `frameColor`, emissive at HDR intensity 3 at night.

- [ ] **Step 1: Write the failing tests** (EditMode, against `TrackLibrary.SkyPark()` and `NeonDistrict()`)

```csharp
Build_HasAllChildren_WithFeatureCounts           // the Ramps child count == track.Ramps.Count; ItemBoxes == ItemBoxes.Count; and so on
RoadMesh_WidthMatchesHalfWidth                   // at 10 samples, distance between the two edge vertices == 2·HalfWidth ±0.05
Walls_HaveGapAtShortcutGate                      // no wall vertex within the gate's s-range on the gate side
RampWedge_TopMatchesLipHeight                    // ±0.02
Night_HasBloomVolume_Day_DoesNot
NightSign_TextAndPanelBelowBloomThreshold_FrameAbove // text and panel: max colour channel ≤ 1 and no emission keyword; frame: max emission channel > 1
DaySign_NothingEmissive
```

- [ ] **Step 2: Run `tools/test.sh editmode`.** Expected: FAIL.
- [ ] **Step 3: Implement.** Create the materials in code. Use URP `Universal Render Pipeline/Lit` for the stand-ins and `Universal Render Pipeline/Unlit` for sign panels and text.
- [ ] **Step 4: Run `tools/test.sh editmode`.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(game): stand-in track meshes, day and night looks, crisp night signs`.

---

### Task 12: Playing a race: clock, input, rider views and camera

**Files:**
- Create: `Game/Race/TickClock.cs`, `Game/Race/RaceRunner.cs`, `Game/Input/InputLatch.cs`, `Game/Input/PlayerInputReader.cs`, `Game/Views/RiderView.cs`, `Game/Views/RaceEffects.cs`, `Game/Camera/ChaseCameraMath.cs`, `Game/Camera/ChaseCamera.cs`
- Test: `Tests/Game/TickClockTests.cs`, `Tests/Game/InputLatchTests.cs`, `Tests/Game/PlayerInputReaderTests.cs`, `Tests/Game/ChaseCameraMathTests.cs`, `Tests/PlayMode/RaceRunnerPlayTests.cs`

**Interfaces:**
- Consumes: `RaceSimulation`, `BotController`, `TrackMeshBuilder`, `TrackView`, `WorldLook`, `TrickCatalog`.
- Produces: `public sealed class TickClock { TickClock(float dt = SimConstants.Dt, int maxTicksPerFrame = 5); int Advance(float frameDelta); float Alpha { get; } }`.
  - Time beyond `maxTicksPerFrame · dt` is dropped.
  - A negative, NaN or infinite delta counts as 0.
- Produces: `public sealed class InputLatch`:
  - `void SetAxes(float steer, float throttle, float brake)`, `void PressTrick(int slot)`, `void PressBoost()`, `void PressItem()`.
  - `RiderInput Consume()`: returns the axes plus the latched presses, then clears the presses. The axes persist.
  - Only the first trick slot pressed since the last `Consume` is kept, along with its press count.
- Produces: `public sealed class PlayerInputReader : MonoBehaviour { InputLatch Latch; event Action PausePressed; event Action ConfirmPressed; }`.
  - It builds its `InputAction`s in code, with the bindings from Global Constraints.
  - `ConfirmPressed` fires on Enter or gamepad South.
- Produces: `public sealed class RaceRunner : MonoBehaviour`:
  - `void Begin(RaceConfig config, int localRider, TrackView trackView)`, where `localRider` is −1 when spectating.
  - `RaceSimulation Sim { get; }`, `event Action<RaceResult> RaceFinished`, `float InterpolationAlpha { get; }`, `RiderState PreviousState(int i)`.
- Produces: `public sealed class RiderView : MonoBehaviour { void Init(TrackDefinition track, RiderEntry entry, int index, bool night); void Render(in RiderState prev, in RiderState cur, float alpha); }`.
- Produces: `public readonly struct ChaseSettings { float Back, Up, LookAhead, FovDeg, HeadingLerpPer60Hz; static ChaseSettings Default; }`. `Default` is 17, 15, 9, 60, 0.06.
- Produces: `public static class ChaseCameraMath { static (UnityEngine.Vector3 position, UnityEngine.Quaternion rotation) Compute(UnityEngine.Vector3 riderPos, UnityEngine.Vector3 trackForward, ref float headingDeg, float dt, in ChaseSettings s); }`.
  - The heading moves toward the track's forward yaw by `alpha = 1 - (1 - HeadingLerpPer60Hz)^(dt·60)`.
  - The camera sits at `rider - headingDir·Back + up·Up` and looks at `rider + headingDir·LookAhead`.

**Runner loop (pinned):**

1. `n = clock.Advance(Time.deltaTime)`. Pausing sets `Time.timeScale = 0`, so no ticks run.
2. For each tick:
   - Save the previous states.
   - The local rider's input is `latch.Consume()` on the frame's first tick. On later ticks in the same frame, it reuses the axes with no presses.
   - Bot inputs come from `BotController.FillInputs`.
   - Call `Sim.Step`. Pass `EventsThisTick` to `RaceEffects`, and update box visibility through `TrackView.SetBoxActive`.
3. After the ticks, every `RiderView` renders with `clock.Alpha`.

**Rider views:**

- **Shapes:** a capsule body in the outfit's colour scheme (3 schemes), on a box board in the board's colour.
- **Position:** `SampleRider` position + `Right·Lateral` + `Up·(Height + 0.5)`.
- **Facing:** yaw is `atan2(LateralVelocity, Speed)`, relative to `Forward`.
- **Motion:** spins rotate around up, flips around right, and grabs tilt, each spread over `Duration`. A crash tumbles, and a wobble shakes.
- **At night:** an emissive board strip (HDR 2), a `TrailRenderer` in the board colour (HDR 2, 0.6 s), and a point light (range 6, intensity 2) so riders stand out.

- [ ] **Step 1: Write the failing tests**

```csharp
// TickClockTests
Advance_At144Hz_For1s_Runs60Ticks          // ±1
Advance_At30Hz_For1s_Runs60Ticks           // ±1
Advance_HalfSecondStall_CapsAtFive_DropsRest // returns 5; the next 1/60 frame returns 1
Advance_NegativeNaNInfinity_RunsZero
// InputLatchTests
Press_BetweenTicks_DeliveredOnce            // press, Consume → TrickSlot 0, Taps 1; Consume again → TrickSlot −1
TwoPressesSameSlot_BeforeTick_TapsTwo
OtherSlotAfterFirst_Ignored
AxesPersist_PressesClear
// PlayerInputReaderTests (InputTestFixture)
Keyboard_ArrowsAndTrickKeys_MapToLatch      // Right arrow → steer 1; A → slot 0; F → slot 3; R → boost; Space → item
Gamepad_StickTriggersButtons_MapToLatch     // left stick x −1 → steer −1; RT 1 → throttle 1; buttonNorth → slot 3
KeyboardAndGamepad_Together_NoStuckAxis     // hold Right arrow, push the stick left, then release both → steer 0
GamepadRemoved_WhileSteering_SteerReturnsToZero
// ChaseCameraMathTests
Straight_CameraIs17BackAnd15Up_Looks9Ahead
HeadingLerp_IsFrameRateIndependent          // one 1/30 step ≈ two 1/60 steps (±1e-4°)
// RaceRunnerPlayTests (PlayMode, Time.captureDeltaTime = 1/60)
SixBots_OneLapSkyPark_FinishesAndRaisesRaceFinished   // TrackLibrary.SkyPark().WithLaps(1); timeout 6000 frames
LocalRider_LatchedThrottle_MovesAfterGo
Pause_TimeScaleZero_NoTicks
```

- [ ] **Step 2: Run `tools/test.sh all`.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run `tools/test.sh all`.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(game): fixed-tick race runner, latched input, rider views, chase camera`.

---

### Task 13: Menus, loadout, HUD, results and saved medals

**Files:**
- Create: `Game/Boot/GameBootstrap.cs`, `Game/Boot/GameFlow.cs`, `Game/UI/MainMenuScreen.cs`, `Game/UI/LoadoutScreen.cs`, `Game/UI/Hud.cs`, `Game/UI/ResultsScreen.cs`, `Game/UI/PauseScreen.cs`, `Game/Persistence/MedalStore.cs`, `Editor/ProjectSetup.cs`
- Create (generated): `Assets/Scenes/Boot.unity`
- Test: `Tests/Game/GameFlowTests.cs`, `Tests/Game/MedalStoreTests.cs`

**Interfaces:**
- Produces: `public enum GameScreen { MainMenu, Loadout, Racing, Paused, Results }`.
- Produces: `public sealed class GameFlow`:
  - **State:** `GameScreen Current`, `TrackDefinition Track`, `RaceMode Mode`, `BotDifficulty BotLevel`.
  - **Loadout:** `int[] Loadout` (default {0,1,2,4}), `BoardDefinition Board`, `int Outfit`, `bool CanConfirmLoadout`.
  - **Debug-panel inputs:** `RiderStats PlayerStats`, `bool BotsUseMyStats`, `TuningSet Tuning`. All three apply to the **next** config built.
  - **Transitions:**
    - `void ChooseRace(TrackDefinition t, RaceMode m, BotDifficulty level)`: MainMenu → Loadout.
    - `void ToggleTrick(int catalogIndex)`.
    - `RaceConfig ConfirmLoadout(uint seed)`: Loadout → Racing. In Solo, the player is index 0, followed by 5 bots at `level`, named "Bot 1"–"Bot 5". Bots use zero stats unless `BotsUseMyStats` is set, the Allround board and loadout {0,1,2,4}. In Time Attack, the player rides alone.
    - `void TogglePause()`.
    - `void RaceEnded(RaceResult r)`: Racing → Results.
    - `RaceConfig Restart(uint seed)`: same track, mode, level and loadout, with a new seed.
    - `void BackToMenu()`.
- Produces: `public sealed class MedalStore`:
  - `MedalStore(string filePath)`.
  - `Medal BestMedal(string trackId)` and `float? BestTime(string trackId)`.
  - `bool Record(string trackId, float seconds, Medal medal)`: returns true when the time is a new best.
  - **Saving:** JSON via `JsonUtility`, written to `filePath + ".tmp"`, then `File.Replace` (or `File.Move` when there's no existing file).
  - **Loading:** a missing file gives an empty store. A corrupt file also gives an empty store, renames the file to `filePath + ".corrupt"` and logs `Debug.LogWarning`.
  - The game uses `Path.Combine(Application.persistentDataPath, "medals.json")`.
- Produces: `public static class ProjectSetup { [MenuItem("Hoverboard/Create Boot Scene")] static void CreateBootScene(); }`. It writes `Assets/Scenes/Boot.unity` containing a single `GameBootstrap` object, and makes it the only scene in Build Settings.
- Produces: `GameBootstrap : MonoBehaviour`. It creates the camera, the sun, `PlayerInputReader`, `RaceRunner`, `GameFlow` and the screens. For each race, it builds the track view and applies the world look.

**Screens (IMGUI, 1a only):**

- **Main menu:**
  - A button per track, showing the best medal and best time on it.
  - A mode choice (Solo against 5 bots, or Time Attack), and the bot level (Solo only).
  - Start and Quit.
- **Loadout:**
  - 8 trick toggles, each showing its small and big seconds. Picks are assigned to A/S/D/F in the order chosen.
  - Confirm stays disabled unless exactly 4 tricks are picked.
  - A board picker with bars for the board's 4 multipliers, and an outfit choice (1–3).
- **HUD:**
  - Lap `x/3`, position `n/6` and the race timer, plus the 3-2-1-GO countdown.
  - The boost bar (`BoostStored / MaxStoredBoost`), glowing while boost is active.
  - The held item's name, and the 4 trick keys with their trick names.
  - A top-right minimap: dots every 10 m along the main path, scaled to fit, with a dot per rider and the local rider highlighted.
  - `WRONG WAY` when the local rider's `Speed < -1` for 1 s.
  - In Time Attack: the best time and the medal targets.
- **Results:**
  - Solo: position, name, time or `DNF`, and the gap to the winner.
  - Time Attack: the time, the medal earned, and `NEW BEST` when it's a record.
  - Buttons: Restart, Menu.
- **Pause** (Esc or Start): Resume, Restart, Menu.
- **Controller in menus:** Enter or South triggers each screen's default action (Start, Confirm, Restart). Full gamepad navigation comes with the real UI in 1b.

- [ ] **Step 1: Write the failing tests**

```csharp
// GameFlowTests
Flow_MenuToLoadoutToRacingToResultsToMenu
Loadout_ConfirmDisabledUnlessFourDistinct          // 3 picked → CanConfirmLoadout false; ConfirmLoadout throws InvalidOperationException
Solo_ConfigHasPlayerPlusFiveBotsAtChosenLevel      // config.Validate() passes
TimeAttack_ConfigHasSinglePlayer
Restart_SameTrackModeLoadout_NewSeed
PlayerStats_ApplyToNextConfigOnly                  // change stats after ConfirmLoadout: that config is unchanged; the Restart config has the new stats
BotsUseMyStats_CopiesPlayerStatsToBots
// MedalStoreTests (temp directory)
Record_ThenReload_RoundTrips
Record_SlowerTime_IsNotNewBest_KeepsBest
Record_BetterMedal_Replaces
Load_MissingFile_IsEmpty
Load_CorruptFile_IsEmpty_BacksUpAsCorrupt          // write "{not json"; a new store has BestMedal None, and the ".corrupt" file exists
Save_LeavesNoTempFile
```

- [ ] **Step 2: Run `tools/test.sh editmode`.** Expected: FAIL.
- [ ] **Step 3: Implement.** Then run `"$(tools/unity.sh)" -batchmode -quit -projectPath game -executeMethod Hoverboard.Editor.ProjectSetup.CreateBootScene`, and check that `game/Assets/Scenes/Boot.unity` exists.
- [ ] **Step 4: Run `tools/test.sh all`.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(game): menus, loadout, HUD, results, local medals`.

---

### Task 14: Stat debug panel and performance overlay

**Files:**
- Create: `Game/UI/StatDebugPanel.cs`, `Game/UI/PerfOverlay.cs`, `Game/Debug/EdgeMeter.cs`
- Test: `Tests/Game/EdgeMeterTests.cs`

**Interfaces:**
- Consumes: `GameFlow.PlayerStats`, `GameFlow.BotsUseMyStats`, `GameFlow.Tuning`, `TrackLibrary`, `BotBrain`, `BotProfile`.
- Produces: `public static class EdgeMeter { static float MeasureSecondsPer120(TrackDefinition track, RiderStats stats, BoardDefinition board, TuningSet t); }`. It runs the reference race twice headless (same driver as Task 10), once with zero stats and once with the given stats, and returns `(tZero - tStats) / tZero * 120`.
- Produces: `StatDebugPanel : MonoBehaviour`, toggled with **F1** or the gamepad **Select/View** button.
  - Sliders for the player's 4 stats, with live derived values: MaxSpeed, Accel, Grip, MaxLateralAccel and LandingTolerance.
  - Sliders for `BaseMaxSpeed`, `BoostSpeedMultiplier`, `CrashSeconds`, `CrashSpeedFactor`, `Gravity` and `TakeoffWindowBefore`.
  - A "Bots use my stats" toggle, a "Measure edge" button that shows the `EdgeMeter` seconds, and "Reset to defaults".
  - Every change applies to the next race, and the panel says so.
- Produces: `PerfOverlay : MonoBehaviour`, toggled with **F3**. It shows the average frame time, the fps and the 1% low over the last 5 s.

- [ ] **Step 1: Write the failing tests**

```csharp
MeasureEdge_FullStats_SkyPark_About3s              // 2.4–3.6
MeasureEdge_ZeroStats_IsZero                       // |x| < 0.05
```

- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement `EdgeMeter`, the panel and the overlay.**
- [ ] **Step 4: Run `tools/test.sh all`.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(game): stat tuning panel and performance overlay`.

---

### Task 15: Builds, smoke run and the owner's playtest

**Files:**
- Create: `Editor/BuildScript.cs`, `Game/Boot/SmokeRun.cs`, `tools/build.sh`, `docs/playtest/stage-1a-checklist.md`

**Interfaces:**
- Produces: `public static class BuildScript`:
  - `static void BuildMac()`: StandaloneOSX, Universal (Apple Silicon + Intel), Mono. Output: `builds/mac/Hoverboard.app`.
  - `static void BuildWindows()`: StandaloneWindows64, Mono. Output: `builds/win/Hoverboard.exe`.
  - Both use product name `Hoverboard (codename)` and company `dev`. Either one calls `EditorApplication.Exit(1)` unless the `BuildReport` result is `Succeeded`.
- Produces: a `-smoke` command-line flag, read by `GameBootstrap`. When it's set:
  - vSync is turned off and `targetFrameRate = -1`.
  - On each track, a 1-lap race of 6 Hard bots runs at `Time.timeScale = 1`, measuring frame times.
  - Each race logs `SMOKE track=<id> avg_fps=<n> low1_fps=<n> finished=<bool>`.
  - The game quits with code 0 if both races finished, and 1 otherwise.
- Produces: `tools/build.sh mac|win|all`. It runs `-batchmode -quit -executeMethod Hoverboard.Editor.BuildScript.Build<Target>`, then prints the output path and size.

- [ ] **Step 1: Implement `BuildScript`, `SmokeRun` and `tools/build.sh`.**
- [ ] **Step 2: Run `tools/test.sh all`.** Expected: PASS.
- [ ] **Step 3: Run `tools/build.sh all`.** Expected: both builds succeed, and `builds/mac/Hoverboard.app` and `builds/win/Hoverboard.exe` exist.
- [ ] **Step 4: Run the Mac smoke run at 1080p**

  Run: `builds/mac/Hoverboard.app/Contents/MacOS/Hoverboard -smoke -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile artifacts/smoke.log; echo $?`

  Expected: exit code `0`, and two `SMOKE` lines with `finished=true` and `avg_fps` of 60 or more.

  The reference machine for 1a is the owner's M4 Mac at 1080p. The Windows build is produced but not verified, because the spec leaves how to test Windows for the owner to settle.
- [ ] **Step 5: Write `docs/playtest/stage-1a-checklist.md`**
  - **Opening the Mac build:** the first time, right-click → Open, because the build isn't notarised.
  - **What to try:**
    - Each track and each board.
    - Small and big tricks on every ramp.
    - Every item and the shortcut.
    - Bots at each level.
    - Keyboard and controller.
    - The F1 panel and its "Measure edge" button.
  - **What to report:**
    - How the speed and turning feel.
    - Whether the trick window is too tight or too loose.
    - Whether the crash penalty is fair.
    - Whether the bots are too strong or too weak.
    - The camera.
    - The one question: **is riding fun?**
- [ ] **Step 6: Commit.** Message: `chore: Mac/Windows builds, smoke run, stage 1a playtest checklist`.

**Checkpoint:** the owner plays the Mac build and judges whether riding is fun. Any rework happens here, before stage 1b starts.
