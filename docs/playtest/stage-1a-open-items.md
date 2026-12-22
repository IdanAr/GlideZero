# Stage 1a: open items

Small issues put off during stage 1a, copied from the build ledger on 2026-12-23 after stage 1a was merged (`main` at 41c6789). They are listed as recorded and were not re-checked against the code, so confirm each one before fixing it.

## Take up in stage 1b (art)

- Signs seen from behind show mirrored text (`SignFactory`; UI/Default draws both sides).
- Shortcut edges are soft but nothing shows it. They need a visual cue.
- Light-trail brightness may be about 4.6 instead of the intended 2 (`RiderView`, linear colour space).
- The walled-shortcut branch in `TrackMeshBuilder` is untested and would put walls across the main road. No track uses it: trim it or make it throw.
- The `OnRoad` wall scan allocates and resamples the shortcut for every point.
- `TrackMeshBuilder.cs` is long (388 lines when recorded). The wall-opening logic could be its own file.
- No test that sign text fits its panel.
- `.gitattributes` has `*.asset text eol=lf`, which can corrupt binary `.asset` files such as lighting data. Fix before baking any lighting.
- Item box, race effect and hazard marker wiring in the views is untested.
- The spectator camera snaps when the lead changes.

## Balance and feel

- **Gear edge over the cap:** Neon + Rocket gives 4.75 s per 2 minutes, and some other pairs are slightly over the roughly 3 s cap. Suggested time to fix: when gear and the marketplace are designed (stage 3).
- 6-rider races with items were not re-measured at the new bot speeds.
- The Normal bot lap-time test has little margin.
- The steering assist softens bumps a little.
- Reversing back over a ramp lip can farm boost. Candidate fix: a minimum launch speed.
- A wall hit after a trick tap can drop an accepted press. Candidate fix: latch the window once open.
- A spin halves speed but keeps an already pressed trick.
- Finished riders still take item boxes and absorb slicks.
- Lapped riders get no rear marker.

## Builds and tools

- **Windows build:** blocked until "Windows Build Support (Mono)" is added in Unity Hub.
- `tools/build.sh`: if the PlistBuddy step fails after the rename, the app is kept but won't start (the script does exit with an error). The duplicate cleanup pattern `* [0-9]*` is too broad.
- `SmokeRun` has no overall time limit.
- `tools/test.sh`: with `lsof` missing, a stale lock file blocks runs with a misleading message. The usage text is out of date. The assembly list is fixed by hand.
- **iCloud copies:** the project sits on an iCloud-synced Desktop, which keeps creating " 2" copies of source files. Copies of `.cs` files define every class twice and stop the project compiling.

## Input and menus

- Enter and the bottom gamepad button still press the screen behind an open F1 panel.
- The checklist says "mouse or keyboard" for menus; the keyboard only has Enter and Esc.
- The results screen finds the player by the name "You".

## Track rules to respect when changing layouts

- Ramps must not straddle the start line.
- A shortcut's entry must be more than one tick from the start line, and it must span less than half a lap.
- Avoid width changes along walled sections.

## Missing tests

- Known values for `SimRandom` and `StateHash`, to protect replays.
- Replays that include a crash, wall, shortcut or fall.
- Allocation checks during pickups, slick hits, tricks, bumps and laps.
- Several hazards at once, or two hits on one shield in the same tick.
- Frames that run several ticks, and presses reaching the simulation through the runner.
- Menu routing: confirm and pause, the 0.75 s results delay, back to menu from pause.
- The slick lasts 1201 ticks, not 1200, and its test was loosened to allow it.
