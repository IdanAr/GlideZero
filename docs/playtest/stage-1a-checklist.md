# Stage 1a playtest

One question matters most: **is riding fun?**

The art is simple stand-in shapes. Judge the feel, not the looks.

## Opening the game (Mac)

The game is at `builds/mac/Hoverboard.app`.

The first time, **right-click it and choose Open** (it isn't signed by Apple). If your Mac still refuses, go to
System Settings → Privacy & Security and click **Open Anyway**.

**Windows:** there is no Windows build yet. It's blocked until "Windows Build Support (Mono)" is added to this
Unity version in Unity Hub.

## Controls

| | Keyboard | Controller |
|---|---|---|
| Steer | Left / Right arrows | Left stick |
| Accelerate / brake | Up / Down arrows | Right / left trigger |
| Tricks 1–4 | A S D F | Face buttons A, B, X, Y (Xbox names) |
| Boost | R | Right shoulder |
| Use item | Space | Left shoulder |
| Switch camera | C | D-pad up |
| Look back (cameras B and C, hold) | B | Press the right stick in |
| Pause | Esc | Start |
| Confirm on menus | Enter | Bottom face button (A on Xbox) |
| Tuning panel | F1 | Select / View |
| Frame-rate readout | F3 | — |

On a Mac keyboard you'll probably need **Fn+F1** and **Fn+F3** (F3 alone opens Mission Control).

**Tricks:** press a trick button just before you leave a ramp. Press it twice for the big version. If the trick
isn't finished when you land, you crash. Land it and you earn boost.

## What changed since the third playtest

- **The arrow keys are quicker.** Full steering now takes about 0.07 s (it was 0.15), and letting go returns
  to straight in about 0.04 s (it was 0.08). The F1 panel has a new **Key rise (s), now** slider at the bottom
  of the right-hand column: 0 is instant, 0.30 is the slowest. Unlike the other sliders it works straight
  away, even in the race you're in, and it doesn't stop medals being saved.
- **The steering assist is lighter**, less than half as strong as last time (0.15, it was 0.33).
- **New medal times**, because the reference rider uses the assist too: gold is **111.7 s** on Sky Park and
  **110.4 s** on Neon District (silver 119.3 s and 117.9 s, bronze 130.2 s and 128.6 s).
- **Camera B stays the starting camera, and it can now look back.** Hold **B** (or press the right stick in).
- **Calmer arrows for riders behind.** At most two, for the two riders closest behind you, only when they're
  within 20 m and you can't see them. Cameras B and C show them; on B you'll rarely see one, because riders
  behind are usually on screen.

## What changed since the second playtest

- **A light steering assist.** When you aren't steering, the board slowly turns back to point along the road.
  It's deliberately weak: let go on a tight corner at full speed and you still reach the outside wall, and on a
  gentle bend you drift wide over two or three seconds. It only takes some of the work out of small
  corrections. The F1 panel has a new **Steer assist** slider in the right-hand column (0 is off, as in the
  last playtest; 1 is the strongest). It started at about a third. (Lighter since the third playtest: see
  above.)
- **The arrow keys ease in.** Holding left or right builds up to full steering instead of jumping there, so a
  quick tap is a small nudge instead of a jerk. A controller's stick is unchanged. (Quicker since the third
  playtest: see above.)
- **Falling off a shortcut puts you back on it**, about 3 m before the spot where you fell, standing still,
  pointing along the shortcut, after the same one-second wait. You no longer start again from its mouth. The
  bots come back the same way.
- **The bots are faster, and the levels further apart.** Riding alone on either track, without items, a bot
  finishes at about:
  - Easy: around 118 s on Sky Park, a little faster than a silver medal. It sometimes skips the shortcut and
    fails more tricks.
  - Normal: around 112 s, about a gold medal.
  - Hard: around 107 s, about 5 s faster than a gold medal. It always takes the shortcut and almost never
    fails a trick.

  Each level is about 5% slower than the one above it. No bot hits the walls on a normal lap, and Normal and
  Hard bots never fall off a shortcut.
- **Three cameras.** Press **C** (or d-pad up on a controller) during a race to switch. The camera's name shows
  for two seconds. The game remembers your choice until you close it.
  - **Camera A, quarter view:** high up and to one side, always facing the same way (the direction the race
    starts in), like the original game. You see the riders around you and the road ahead on every side, but
    "left" on screen isn't always your left.
  - **Camera B, raised chase:** behind you and turning with you, like before, but much higher, looking down on
    you in the middle of the screen. You see about 15 m of road behind you, so riders catching up are on
    screen. **This is the camera the game starts with.**
  - **Camera C, chase:** the camera from the last playtest, low and behind you, the best view of the road
    ahead. It has the same arrows and look-back as camera B.
- The race screen shows the camera and look-back keys above the trick list.

## What changed since the first playtest

- **You steer through every corner.** Let go of the steering and the board keeps going the way it points. On a
  bend that carries you to the outside wall. The bots steer too.
- **Walls cost more the harder you hit them.** Brushing a wall at a shallow angle costs a little speed (about
  2% at 10°). A 45° hit costs about a third. The steepest hit the board can make, pointing about 75° off the
  road, counts as head-on and costs about 90%. Riding along a wall slowly costs speed as well.
- **You can enter a shortcut anywhere in its opening**, the gap in the wall you can see, even while pressed
  against the wall. Near the end of a shortcut you can cut over onto the main road where it's underneath.
- **The shortcuts curve gently** away from the road and back, instead of turning off it sharply. Slip in along
  the wall and you're already pointing nearly along the shortcut. Near its mouth, drifting back toward the main
  road holds you at the shortcut's edge rather than dropping you off. Steered sensibly, without braking, each
  shortcut saves you a little under a second.
- **Shortcuts have no walls.** Once you're in, ease off the steering: hold it all the way and you ride off
  the far edge and fall off. (Since the second playtest you come back on the shortcut, near where you fell.)
- **Medal times are tougher.** The reference rider now steers every corner itself, so medals are about 1.5 s
  faster on Sky Park and about 3 s faster on Neon District than in the first playtest. (They changed again
  after the second playtest: see above.)
- **Boosting looks like boosting.** The view widens and the camera drops back a little. White speed streaks
  rush past. A glowing exhaust trails from the back of the board, brighter at night. Other riders' boosts
  show the exhaust too.
- **New F1 sliders**, all in the right-hand column. For walls:
  - Wall hit loss head-on: the share of your speed a head-on hit takes.
  - Wall graze curve: how the cost of a hit grows with its angle. Higher makes glancing hits cheaper; a
    head-on hit costs the same either way.
  - Wall scrape: the speed you lose each second while riding along a wall.

  And under them, for steering:
  - Steer turn rate: how fast full steering turns the board at low speed.
  - Grip limit: how hard you can turn at speed. Higher means tighter turns at full speed.
  - Turn response: how quickly the board answers the steering.
  - Max heading: how far the board can point away from the road. Pointing this far away counts as a
    head-on hit, so lowering it also makes wall hits cost more.
  - Air control: how much you can steer in the air.

## What to try

- [ ] Sky Park (day) and Neon District (night)
- [ ] All three boards: Allround, Rocket, Carver
- [ ] A small and a big trick on every ramp
- [ ] Swap which tricks you carry
- [ ] Every item: Shockwave, Slick, Shield, Boost. The Shield now shows as a bubble around the rider, and in
      the item slot with its seconds left.
- [ ] The shortcut on each track
- [ ] Bots on Easy, Normal and Hard. Can you beat each level? Is the gap between them about right?
- [ ] Time Attack, going for a medal
- [ ] Keyboard and controller
- [ ] Pause, restart, and back to the menu
- [ ] The F1 panel: move some sliders, then start a new race (changes apply to the next race, and tuned races
      don't save medals)
- [ ] Try riding back over a ramp lip and jumping it again: does it give free boost? Should it?
- [ ] Let go of the steering on a bend and see where the board goes. Then steer through every corner of both
      tracks. Is the turning too quick, too slow, or about right? Try the "Steer turn rate", "Grip limit" and
      "Turn response" sliders.
- [ ] Hit a wall gently, then hard, and ride along one. Does the speed you lose feel fair?
- [ ] Ride into each shortcut from different places in its opening, including pressed against the wall.
- [ ] Fall off a shortcut on purpose, near its start and near its end. Do you come back where you'd expect?
- [ ] Ride a full race with the steering assist at its starting value, then one with the "Steer assist" slider
      at 0 and one near 1. Which is least tiring while still feeling like you steer?
- [ ] Tap and hold the arrow keys on a straight. Quick enough now? Try the "Key rise" slider at 0 and at 0.15.
- [ ] Ride a full race in each camera, A, B and C (press C to switch). On B and C, watch for the arrows at the
      bottom when someone is behind you but out of view, and hold B to look back.
- [ ] Boost on a straight. Does it feel fast now? Is the camera's widening too much, or not enough?
- [ ] "Measure edge" in the F1 panel, for each board on each track. It measures the track you last started
      from the menu (Sky Park if you haven't started one yet) and the board picked on the loadout screen. So
      pick the track and board, get to the loadout screen or start a race, then open F1.
      First drag the four sliders at the top (Top speed, Acceleration, Cornering, Balance) all the way to the
      right. It then shows how many seconds a fully grown rider saves over 2 minutes. We're aiming for about 3
      or less. Neon District with the Rocket board measures about +4.8, so it may need tuning. The game
      freezes for a moment while it measures.
- [ ] **When you're done measuring, press "Reset to defaults" in the F1 panel.** The sliders stay as you left
      them for every race after. Maxed stats still count for Time Attack medals, and the bots get them too
      when "Bots use my stats" is on.

## What to tell us

- [ ] How do speed and turning feel? Is steering every corner yourself fun, or tiring?
- [ ] Is the timing for tricks too tight, or too loose?
- [ ] Is the crash penalty fair?
- [ ] Are the bots too strong, or too weak, at each level?
- [ ] **Which camera do you prefer, A, B or C, and why?** Is anything about it you'd change (higher, lower,
      closer, further)?
- [ ] Are the arrows for riders behind calm enough now, and still useful? Is looking back on camera B useful?
- [ ] Is the steering assist too strong, too weak, or about right? Does it ever steer for you when you don't
      want it to?
- [ ] Is Neon District easy to read at night?
- [ ] **Is riding fun?**

## Known limits in this version

Use the mouse or keyboard for the menus. A controller can do only this much:

- **Main menu:** A starts the race that's highlighted (Sky Park, Solo, Normal bots, unless you've clicked
  something else). It can't choose the track, the mode or the bot level.
- **Loadout screen:** A starts the race. A controller can't change your tricks, board or outfit, and can't go
  back to the menu. Esc does nothing here either: use the Back button.
- **Pause:** A or Start resumes. Restart and Menu need the mouse.
- **Results:** A races again. Menu needs the mouse.
- **F1 panel:** a controller can open and close it, but can't move the sliders.
- With the F1 panel open, Enter or A still confirms the screen behind it.

The race pauses by itself if you switch to another window or your controller disconnects.
