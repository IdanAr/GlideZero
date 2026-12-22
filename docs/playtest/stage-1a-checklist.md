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
| Pause | Esc | Start |
| Confirm on menus | Enter | Bottom face button (A on Xbox) |
| Tuning panel | F1 | Select / View |
| Frame-rate readout | F3 | — |

On a Mac keyboard you'll probably need **Fn+F1** and **Fn+F3** (F3 alone opens Mission Control).

**Tricks:** press a trick button just before you leave a ramp. Press it twice for the big version. If the trick
isn't finished when you land, you crash. Land it and you earn boost.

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
  the far edge, fall off and start again from its mouth.
- **Medal times are tougher.** The reference rider now steers every corner itself, so medals are about 1.5 s
  faster on Sky Park and about 3 s faster on Neon District than in the first playtest. Gold is now **112.4 s**
  on Sky Park and **111.4 s** on Neon District (silver 120.0 s and 119.0 s, bronze 131.0 s and 129.8 s).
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
- [ ] Bots on Easy, Normal and Hard. Normal bots ride close to a perfect line, so a first-timer may find
      Normal hard and Hard very hard. Tell us what you'd change.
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
- [ ] Boost on a straight. Does it feel fast now? Is the camera's widening too much, or not enough?
- [ ] "Measure edge" in the F1 panel, for each board on each track. It measures the track you last started
      from the menu (Sky Park if you haven't started one yet) and the board picked on the loadout screen. So
      pick the track and board, get to the loadout screen or start a race, then open F1.
      First drag the four sliders at the top (Top speed, Acceleration, Cornering, Balance) all the way to the
      right. It then shows how many seconds a fully grown rider saves over 2 minutes. We're aiming for about 3
      or less. Neon District with the Rocket board measures about +4.5, so it may need tuning. The game
      freezes for a moment while it measures.
- [ ] **When you're done measuring, press "Reset to defaults" in the F1 panel.** The sliders stay as you left
      them for every race after. Maxed stats still count for Time Attack medals, and the bots get them too
      when "Bots use my stats" is on.

## What to tell us

- [ ] How do speed and turning feel? Is steering every corner yourself fun, or tiring?
- [ ] Is the timing for tricks too tight, or too loose?
- [ ] Is the crash penalty fair?
- [ ] Are the bots too strong, or too weak, at each level?
- [ ] Is the camera comfortable?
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
