# Open items

Small issues put off during stages 1a and 1b. The 1a items were copied from the build ledger on 2026-12-23. At the end of stage 1b the art and build items were checked against the code, and the fixed ones were removed. The items under "Balance and feel" and "Missing tests" were not checked again, because stage 1b didn't change the simulation.

## Look and sound

- The spectator camera snaps when the lead changes.
- Superman: the hands hover a little above the board.
- Mixed outfit pieces can have different skin colours, since the hands, belly and calves belong to the pieces. It matters once pieces can be mixed (stage 3).
- The zigzags on the boards are a little wavy, some of the balloon cart's stripes are smudged, and the vent box's glowing fan faces sideways.
- Props get little of the coloured light on the ground at night.
- The shockwave ring passes through barriers and slopes instead of following them.
- The sounds and the music are placeholders.
- `PC_Renderer` computes ambient occlusion, but the toon shader never uses it. Turning it off would save some graphics work on weaker PCs. Compare pictures before and after.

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
- `tools/build.sh`: if the PlistBuddy step fails after the rename, the app is kept but won't start (the script does exit with an error).
- `tools/test.sh`: with `lsof` missing, a stale lock file blocks runs with a misleading message. The assembly list is fixed by hand.

## Track rules to respect when changing layouts

- Ramps must not straddle the start line.
- A shortcut's entry must be more than one tick from the start line, and it must span less than half a lap.
- Avoid width changes along walled sections.

## Missing tests

- `Plan_NeverBlocksCameraB` checks the scenery with the planner's own rule, so it can't catch a mistake in that rule. It should follow the real camera along the track. The rule's 3 m allowance for the camera's lag is also too small, since the lag reaches about 9 m. The review of stage 1b simulated both tracks this way and found the rider never hidden.
- Known values for `SimRandom` and `StateHash`, to protect replays.
- Replays that include a crash, wall, shortcut or fall.
- Allocation checks during pickups, slick hits, tricks, bumps and laps.
- Several hazards at once, or two hits on one shield in the same tick.
- Frames that run several ticks, and presses reaching the simulation through the runner.
- The slick lasts 1201 ticks, not 1200, and its test was loosened to allow it.
