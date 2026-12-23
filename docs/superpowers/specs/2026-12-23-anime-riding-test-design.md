# Anime riding test: design

Date: 2026-12-23
Status: approved by the owner on 2026-12-23

**(user)** marks what the owner decided. **(proposal)** marks what Claude suggested and the owner has seen without
objecting. Everything else is Claude's call. This document changes the look, steering, hits, obstacles and
bots of [the game design](2026-12-22-hoverboard-game-design.md); the rest of that design stands.

## 1. Why

The owner played the finished stage 1b build and did not approve it **(user)**:

- It looks like a children's game, and they imagined an anime game, "including the mechanism".
- Turning is not like the original game.
- Hits between riders and against walls are too subtle.
- Racing is too easy, even against bots.
- The tracks are a bit boring; barriers could make them harder.
- The physics of board, road and rider need more emphasis.

Remaking everything on a guess would repeat the mistake. So this is one small, playable piece that settles the look and
the feel first.

## 2. Goals, non-goals, anti-goals

**The test succeeds when the owner says** that it looks like anime, that the board feels right, that hits hurt, and that
the bot is a real rival.

**In the test:** one new rider in two colours, one bot, one short back-alley track, new riding rules, heavy hits,
obstacles, and the effects and sounds those need.

**Not in the test:** other riders, boards, worlds and outfits; new menus; Sky Park and Neon District; more than one bot; online
play; levels and gear; items and medals, so every hit and every second comes from riding. Both riders use the Allround board. The ramp and its tricks work as today.

**Failure even if it works:**
- Hits that feel unfair: being knocked down again before you can ride, or by something you couldn't see coming.
- A drift so strong that sliding along a straight is the fastest way to ride.
- Riders that look cute or toy-like.
- Anything copied from the original or from an existing anime.

## 3. Approaches

| | 1. Like the original | 2. Drift button | 3. Both (chosen **by the user**) |
|---|---|---|---|
| How | Steering alone makes the board slide | Hold a button to slide | Steering slides; a tap of the brake in a corner kicks off a long drift |
| For | Easiest, closest to the owner's memory | Dramatic | Easy to start, rewards skill |
| Against | Slides are short | Not like the original | Takes the most tuning |

## 4. Riding

Measured targets come from [the riding notes](../../research/hoverboard-asdf-riding.md). All numbers below are starting values, to be
tuned by playing.

**Sliding.** The board gets two directions: where its nose points and where it travels. Steering turns the nose. The travel
follows after a short delay, so the board slides.

- Normal road: the nose leads by 15-30 degrees in a corner, and travel catches up in about 0.25 s.
- Ice and puddles: up to about 50 degrees, and about 0.6 s.
- Turning: about 90 degrees/s at full speed, against 61 today. Top speed about 24 m/s, against 28; boost about 30, against 39.
- A clean corner costs about 15% of the speed.

**Kick drift.** Tap brake while steering, above 10 m/s and on the ground:

- The nose swings to 35-50 degrees and the rider drops low, a hand near the road.
- Turning rises to about 120 degrees/s, enough for a 12 m hairpin without braking.
- Steering in tightens the drift, steering out widens it. It ends when the steering is centred or reversed, below 8 m/s, or on a hit.
- Sparks show the charge at 0.6 s and again at 1.3 s. A clean end pays 0.5 s or 1.0 s of boost.
- Charge counts only while the travel direction really turns, at least 40 degrees in all. So weaving down a straight pays nothing.
- While steering, the first 0.2 s of a press doesn't slow the board; holding longer brakes as usual. Keys: Down arrow, or the left trigger.

## 5. Hits

| Hit | What happens |
|---|---|
| Wall, below 20 degrees | Scrape: sparks, a little speed lost |
| Wall, 20-50 degrees | Stumble: half the speed, 0.4 s of poor control |
| Wall, above 50 degrees | Fall: 80% of the speed, about 1 s down |
| Rider against rider | The faster sideways push wins. The other is shoved away and stumbles. A drifting rider pushes harder |
| Shoved into a wall or obstacle at speed | Fall |

- After a fall a rider can't be knocked down again for 1.5 s.
- Two riders side by side at the same speed only lean on each other, as in the original.
- **What it looks like:** the body reacts, the camera shakes, and a big hit shows a very short anime impact flash with speed lines and a
  heavy sound. The race never freezes, because it must also work online. The flash is gentle and never repeats quickly.

## 6. The track: Back Alleys

About 700 m a lap, about 35-40 s, three laps, 16-20 m wide, by day (5-6 board lengths, as in the original, now that boards are 3.6 m). In order: a short start, a bend with an ice patch, two hairpins in a row, a barrel
stretch, a ramp, and a narrow gap home.

| Obstacle | Effect |
|---|---|
| Barrel | Tips over; the rider stumbles |
| Tyre stack | Bounces the rider off |
| Concrete block | Solid, like a wall |
| Puddle, ice | Far less grip |

- Every row of obstacles leaves a gap of at least 6 m.
- Each is in view at least 1.5 s before the rider reaches it. Camera B sees about 40 m ahead, 1.7 s at 24 m/s. In a boost (30 m/s) it is
  1.3 s, so no obstacle row stands within 60 m after a boost pad or the ramp.
- Obstacles stand in the same places every lap, and tipped barrels stand up again after 10 s.
- The fastest line passes close to them, so risk pays.

## 7. The rival

One bot that slides, kick-drifts, dodges and shoves, in three strengths. It rides by the same rules as the player and never gets secret
speed. Hard should beat the owner more often than not at first; the owner's playtest decides whether it does.

## 8. Look

- **Rider (proposal):** style 1, street sport. About seven heads tall, long legs, sharp face, layered hair, street jacket and loose trousers. The same style
  will be used for riders in every world.
- **Size (user):** riders and boards are bigger in the race, and the camera stays where it is. Twice their stage 1b size gives them the share
  of the screen measured in the original's video.
- **World (proposal):** style 4, back alleys. Graffiti without letters, sheds, pipes, fences, crates, worn asphalt.
- **Drawing:** crisp two-tone shading with thin ink lines and stronger shadows. Hair, jacket and trousers move with the ride.
- Rules that stay: camera B, nothing above the road, the road is the calmest surface, sign text is never bloomed, no names of artists, studios, games or
  shows in prompts, and every asset is recorded.
- **Later (proposal):** each of the four styles becomes a world. All four appealed to the owner **(user)**.

**Meshy credits:** at most 400 for the test. 1,786 of the 2,700 limit are used.

## 9. How it is built

- The new rules live in the race simulation as new tuning values that are off by default. Sky Park and Neon District ride as before and every
  existing test keeps passing, so old and new can be compared.
- The simulation keeps its fixed tick, allocates nothing, and adds every new value to its state hash, so online play stays possible.
- Riding rules, hits, obstacles and the bot are built test-first, because they stay if the owner approves. The targets of sections 4 to 7 become
  automatic checks where they can be measured.
- The track appears as a third choice in the menu.
- Work continues on the current branch. Nothing is merged without the owner's word.

## 10. When the owner is asked

1. **Pictures** of the new rider, before a 3D model is paid for.
2. **The playable test.** Then it is tuned until it feels right, or the direction changes.

After that comes a new plan for the other riders, worlds, bots and menus.

## 11. Left to the builder

Exact numbers, how loose clothing moves, prop list, sounds, how the bot plans its line, and how obstacles are stored in a track.
