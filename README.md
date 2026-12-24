# GlideZero - Anime Hoverboard Racing for Windows and Mac

> **Ride a wheel-less board that slides and drifts through narrow streets, shove your rivals into the wall, and keep clear of what lies on the road.**

![Unity](https://img.shields.io/badge/Unity-6000.7-black?logo=unity)
![C#](https://img.shields.io/badge/C%23-simulation%20%2B%20game-512bd4)
![URP](https://img.shields.io/badge/URP-17.7-blue)
![Blender](https://img.shields.io/badge/Blender-5.3-e87d0d?logo=blender&logoColor=white)
![Tests](https://img.shields.io/badge/tests-1564%20passing-brightgreen)
![Platforms](https://img.shields.io/badge/platforms-macOS%20%7C%20Windows-lightgrey)
![Status](https://img.shields.io/badge/status-in%20development-orange)

**Status:** offline prototype. You race against computer riders today; online play is the next big stage. There is no download yet, so [build it yourself](#getting-started).

![Six riders on the Neon City track at night](game/Assets/GlideZero/Art/Pictures/picture-neon-city.png)

---

## Table of Contents

1. [Overview](#overview)
2. [Features](#features)
3. [Controls](#controls)
4. [Tech Stack](#tech-stack)
5. [Architecture](#architecture)
6. [Tracks & Riding Rules](#tracks--riding-rules)
7. [Riding, Drifting & Hits](#riding-drifting--hits)
8. [Computer Riders](#computer-riders)
9. [Art Pipeline](#art-pipeline)
10. [Directory Layout](#directory-layout)
11. [Getting Started](#getting-started)
12. [Testing](#testing)
13. [Roadmap](#roadmap)
14. [Contributing](#contributing)
15. [License](#license)

---

## Overview

GlideZero is a hoverboard racing game made with Unity 6. It is inspired by the online hoverboard racers of the early 2000s, but it is an original game: its name, characters, tracks, sounds and pictures are its own.

Key differentiators:

- **Boards that slide** - steering turns the nose first and the direction of travel follows, so every corner is a slide. A tap of the brake turns it into a long drift that can earn a boost.
- **Hits that matter** - a light touch scrapes, a harder one makes you stumble, and head-on you fall. Riders can shove each other into walls and obstacles.
- **Rivals that play fair** - computer riders use the same controls and physics as the player and never get secret speed.
- **A simulation built for online play** - the race runs at a fixed 60 ticks a second, knows nothing about graphics, and gives the same result for the same inputs.
- **Art with a paper trail** - every picture, model and sound is listed with how it was made and its licence, and a test checks the list.

---

## Features

### Racing
- Three tracks: **Sky Park**, **Back Alleys** and **Neon City**, each three laps long.
- Two modes: **Solo** against five computer riders, and **Time Attack** alone against the clock.
- Bronze, silver and gold medals for each track. Best times and medals are saved on your computer.
- Three levels of computer riders: Easy, Normal and Hard.

### Tricks & Boost
- Eight tricks to choose from: Grab, Spin, Kickflip, Tailwhip, Backflip, Superman, Corkscrew and Double Back. You carry four into a race.
- Every trick has a small and a big version: press its key once or twice on the ramp.
- Landed tricks fill the boost bar. A trick too long for the jump ends in a crash.

### Boards & Riders
- Three boards that ride differently: **Allround**, **Rocket** (faster, less grip) and **Carver** (more grip, slower).
- Your rider, clothes, board and tricks are remembered. The rider in the menu is the one you race with, except on Sky Park, the old version, which has its own.
- Build your own street rider for Back Alleys and Neon City: the head of **Kei**, **Rin**, **Taro** or **Sora** with any top, trousers and shoes.
- Hair, jackets and trousers move with the ride.

### Clothes & Coins
- Four sets of clothes, one for each stat: **Slipstream** (speed), **Kickstart** (acceleration), **Switchback** (cornering) and **Counterweight** (balance). The first set is free, and pieces of different sets mix.
- Races against rivals and new medals pay coins. A small shop in the menu sells the other pieces, and you can try them on first.
- Clothes count only against rivals on Back Alleys and Neon City. Rivals dress from the same sets.

### Perks
- Ride through a box to get one of five: **Shockwave** shoves the riders around you aside, **Slick** drops oil behind you, **Shield** stops one perk, **Boost** is 2 seconds of speed, and the **Lightning ball** flies at the rider one place ahead of you.
- Riders further back get stronger perks, to keep races close. Rivals fetch, use and avoid them too.
- Sky Park has the first four, in their older, milder form.

### Obstacles (Back Alleys and Neon City)
- Barrels tip over, tyre stacks throw you back, and concrete blocks stop you.
- Ice swings the board out sideways. Water drags at it and slows you down.
- Neon City adds laser gates that block one side of the road at a time, and barriers that slide from side to side. Both follow the race clock, so they are the same for everybody.

### Cameras & Menus
- Three cameras to switch between. A race starts on camera A, a wide view from high up that never turns. B and C ride behind you and can look back.
- One menu with four tabs: **Play** (solo or against the clock, your next medal, the track and START), **Rider** (head, clothes, board and tricks, shown on the rider at once, and the shop), **Records** and **Settings**.
- Every track has its map, its facts and your best time. The row of tracks gets filters by itself once there are more than six.
- Menus work with a mouse, a keyboard or a controller, with separate volumes for music and effects.

---

## Controls

| | Keyboard | Controller |
|---|---|---|
| Steer | Left / Right arrows | Left stick |
| Accelerate / brake | Up / Down arrows | Right / left trigger |
| Drift (Back Alleys and Neon City) | Tap Down while you steer | Tap the left trigger while you steer |
| Tricks 1-4 | A S D F | A, B, X, Y (Xbox names) |
| Boost | R | Right shoulder |
| Use perk | Space | Left shoulder |
| Switch camera | C | D-pad up |
| Look back (hold) | B | Press the right stick in |
| Pause | Esc | Start |
| Menu: tab before / after | Q / E | Left / right shoulder |
| Menu: choose / back | Enter / Esc | A / B (Xbox names) |

Two helpers for development: `F1` (or Select) opens the tuning panel, and `F3` shows the frame rate.

---

## Tech Stack

| Layer | Technology | Version |
|---|---|---|
| Engine | Unity | 6000.7.1f1 |
| Language | C# | - |
| Rendering | Universal Render Pipeline, with a custom toon shader | 17.7.0 |
| Input | Unity Input System | 6.7.0 |
| Menus and race display | UI Toolkit | built in |
| Tests | Unity Test Framework, Python `unittest` | 1.9.0 |
| 3D models | Meshy, cleaned up by Blender scripts | Blender 5.3 |
| Textures and sounds | Python scripts (Pillow, NumPy) | 3.x |
| Large files | Git LFS | - |

> **Note:** there is no network code in the game yet. The game server and the networking library are chosen when the online stage is designed.

---

## Architecture

### Two Layers

The code is split into two assemblies, and the dependency goes one way only:

```
GlideZero.Simulation     the rules of riding and racing
     ^                   plain C#: compiled without any Unity engine reference
     |
GlideZero.Game           what the player sees and hears
     ^                   riders, tracks, cameras, menus, sound, input
     |
GlideZero.Editor         helpers that work only inside Unity: builds, art import
```

The simulation alone decides positions, finish times and trick outcomes. The game layer only sends it inputs and draws what it reports. This is the core architectural rule, because the same simulation must later run on a server.

### From a Key Press to the Screen

```
Keyboard / controller
     |
     v
PlayerInputReader -> InputLatch        keeps every press until the next tick
     |
     v
RaceRunner + TickClock                 turns frame time into whole ticks (1/60 s)
     |
     +--> BotController                works out the computer riders' inputs
     |
     v
RaceSimulation.Step(inputs)            moves every rider by one tick
     |
     +--> RiderState                   drawn smoothly between the last two ticks
     +--> SimEvent list                sounds, effects, camera shake, race display
```

### What the Simulation Promises

- **Repeatable** - the same setup, seed and inputs give the same race on the same build and type of machine. `StateHash` turns the race's state into one number, so tests can compare two runs.
- **Steady** - a step allocates no memory until the tick that builds the result, so races don't stutter from memory clean-ups.
- **Tunable** - every physics number lives in one place, `TuningSet`.

---

## Tracks & Riding Rules

| Track | Setting | Riders in Solo | Riding rules | On the road |
|---|---|---|---|---|
| **Back Alleys** | Narrow streets by day | You and 5 rivals | Street | Perk boxes, barrels, tyres, blocks, ice, water, two jumps |
| **Neon City** | A rainy city at night | You and 5 rivals | Street | Perk boxes, laser gates, sliding barriers, water, four jumps, two shortcuts |
| **Sky Park** | A theme park by day | You and 5 bots | Classic | Perk boxes, a shortcut |

- **Street** is the newer direction for the whole game: boards slide and drift, hits throw riders, and riders are drawn bigger.
- **Classic** is the first version of the riding: the board goes where it points, and hits only slow you down.

| Back Alleys | Sky Park |
|---|---|
| ![Back Alleys](game/Assets/GlideZero/Art/Pictures/picture-alleys.png) | ![Sky Park](game/Assets/GlideZero/Art/Pictures/picture-skypark.png) |

---

## Riding, Drifting & Hits

These are the street rules, used on Back Alleys and Neon City.

### Drifting

1. Steer into a bend and **tap** the brake. Holding it simply brakes.
2. Keep steering: more steering tightens the drift, less widens it.
3. Watch the sparks. Blue means a small boost is ready, orange a bigger one.
4. Let go of the steering, or steer the other way, to end the drift and get the boost.

Only a drift that really turns earns a boost, so weaving down a straight pays nothing.

### Hits

| What you hit | What happens |
|---|---|
| A wall, below 20 degrees | Scrape: a little speed lost |
| A wall, 20 to 50 degrees | Stumble: about half your speed, and a moment of poor control |
| A wall, above 50 degrees | Fall: most of your speed, and about a second down |
| Another rider | The harder sideways push wins. The other rider is shoved away and stumbles |
| A wall or obstacle, just after a shove at speed | Fall |
| A barrel | It tips over and you stumble. It stands up again after 10 seconds |
| A tyre stack | It throws you back |
| A concrete block | As hard as a wall |
| Ice | The board swings out sideways and skates on. Steer gently against it |
| Water | It slows you down and leaves you with little grip for a moment |
| A laser gate | You stumble |
| A sliding barrier | As hard as a wall. If you stand still, it only pushes you aside |

After a fall you can't be knocked down again for 1.5 seconds.

### Perks

| Perk | On the street |
|---|---|
| Shockwave | Half a second of warning, then everybody within 10 metres is shoved aside. A wall may do the rest |
| Slick | Oil that costs about a third of your speed and a moment of control |
| Shield | 8 seconds, or until it has stopped one perk |
| Boost | 2 seconds of boost |
| Lightning ball | Hits the rider one place ahead three times out of four: half their speed, and a moment of poor control. The leader can't throw it |

After a perk hits you, no other perk can for 2 seconds.

---

## Computer Riders

Computer riders produce the same kind of input as a player: steering, throttle, brake, tricks and items. There are two kinds:

- **Bots** (`BotBrain`) race on the classic tracks. They follow a racing line with some variation, do tricks, use items and sometimes take the shortcut.
- **Rivals** (`RivalBrain`) race on Back Alleys and Neon City. They slide, drift, dodge obstacles, time the gates and barriers, take shortcuts, and shove you when you ride next to a wall.

The level changes how well they ride, never how fast their board is:

| Rival | Reacts within | Uses of the board's turning | Drifts | Shoves |
|---|---|---|---|---|
| Easy | 0.30 s | 80% | Sometimes | Rarely |
| Normal | 0.18 s | 92% | Often | Often |
| Hard | 0.08 s | 100% | Whenever it pays | Nearly always |

---

## Art Pipeline

```
Meshy                      raw model, saved in art/source/<id>/
     |
     v
tools/art (Blender)        size, triangle budget, skeleton, export
     |
     v
game/Assets/GlideZero/Art  finished FBX models and PNG textures
     |
     v
ArtPostprocessor (Unity)   gives every model the same toon material
```

- **One look:** all models share one toon shader, so assets from different sources look like one game. [`art/style-guide.md`](art/style-guide.md) describes the look.
- **One list:** [`art/manifest.json`](art/manifest.json) records how each asset was made and its licence. It has 265 entries.
- **Sounds and most textures** are made by scripts in this repository. The current sounds and music are placeholders.

| Command | What it does |
|---|---|
| `tools/art/run.sh clean <id>` | Turns a raw model into a finished one |
| `tools/art/run.sh fit-outfit <id>` | Does the same for a rider or an outfit, on the shared skeleton |
| `tools/art/run.sh clips` | Makes the riders' moves |
| `tools/art/run.sh boards` | Makes the three boards |
| `tools/art/run.sh sounds` | Makes the sound effects and music |
| `tools/art/run.sh check` | Checks the manifest |

---

## Directory Layout

```
GlideZero/
├── game/                        # The Unity project: open this folder in Unity Hub
│   └── Assets/GlideZero/
│       ├── Simulation/          # The rules of riding and racing, without any graphics
│       │   ├── Bots/            # Computer riders
│       │   ├── Content/         # The three tracks
│       │   ├── Core/            # Fixed tick, random numbers, state hash
│       │   ├── Input/           # One rider's controls for one tick
│       │   ├── Items/           # Item boxes and items
│       │   ├── Race/            # Race flow, contact, obstacles, medals, events
│       │   ├── Riders/          # Movement, sliding, hits, ice and water, boards
│       │   ├── Track/           # Paths, ramps, shortcuts, obstacles
│       │   └── Tricks/          # The trick list and its rules
│       ├── Game/                # What the player sees and hears
│       │   ├── Audio/  Camera/  Input/  UI/
│       │   ├── Boot/            # Start-up, game flow, smoke run, showcase
│       │   ├── Persistence/     # Saved medals, best times and what is equipped
│       │   ├── Race/            # Runs the simulation inside Unity
│       │   └── Views/           # Riders, tracks, scenery and effects
│       ├── Art/                 # Finished models, pictures, shaders, fonts and sounds
│       ├── Editor/              # Builds and art import
│       └── Tests/               # Simulation, Game and PlayMode tests
├── art/
│   ├── concepts/                # Pictures the look was chosen from
│   ├── source/                  # The original file behind each model
│   ├── manifest.json            # How each asset was made, and its licence
│   └── style-guide.md           # How the game should look
├── docs/
│   ├── design/                  # What the game should be
│   ├── plans/                   # How each stage was built, step by step
│   ├── playtest/                # How to try each stage, and what was decided
│   └── research/                # Notes about the 2004 game that inspired this one
└── tools/                       # Scripts that build and test the game and prepare its art
```

`builds/` and `artifacts/` appear when you build or test. They are never saved in Git.

---

## Getting Started

### What You Need

| | Needed for |
|---|---|
| A Mac | The scripts in `tools/` look for Unity where Unity Hub puts it on a Mac |
| Unity **6000.7.1f1**, from Unity Hub | Everything |
| [Git LFS](https://git-lfs.com) | Models, pictures and sounds. Without it you get small text files instead |
| Windows Build Support (Mono), from Unity Hub | Windows builds only |
| Blender, Python 3, Pillow and NumPy | Changing or testing the art only |

### Get the Project

```bash
git lfs install
git clone https://github.com/IdanAr/GlideZero.git
cd GlideZero
```

### Play in the Editor

Open the `game/` folder in Unity Hub, open `Assets/Scenes/Boot.unity` and press Play. The first time, Unity needs a while to import the art.

### Build

Close the Unity editor first.

```bash
tools/build.sh mac    # builds/mac/GlideZero.app (Apple Silicon and Intel)
tools/build.sh win    # builds/win/GlideZero.exe
```

The Mac app isn't signed by Apple. The first time, right-click it and choose **Open**. If your Mac still refuses, go to System Settings → Privacy & Security and click **Open Anyway**.

> **Note:** only the Mac build has been made and tried so far. The Windows build script is ready but untested.

---

## Testing

The project has **1,564 Unity tests** and **109 art tool tests**. They cover the riding physics, hits, obstacles, items, tricks, computer riders, repeatable races, track layouts, cameras, menus, sounds and the art itself. Close the Unity editor before you run the Unity tests.

```bash
tools/test.sh all         # every Unity test
tools/test.sh editmode    # 1,485 tests of the simulation and the game code
tools/test.sh playmode    # 79 tests that run the game
tools/test.sh art         # the art tools and art/manifest.json, without starting Unity
```

To run only some tests, add a filter: `tools/test.sh editmode -testFilter ReplayTests`.

A built game can also check itself. This runs a lap of computer riders on each track, reports the frame rate and quits:

```bash
builds/mac/GlideZero.app/Contents/MacOS/GlideZero -smoke
```

Add `-screenshots <folder>` to save a picture from each camera.

---

## Roadmap

| Stage | What it adds | State |
|---|---|---|
| 1. Racing core | Riding, tricks, items, computer riders, clothes and coins, tracks and art, offline | In progress |
| 2. Online races | Race servers, rooms with chat, quick join, team modes | Planned |
| 3. Accounts and growth | Sign-in, levels, stats, coins and gear | Planned |
| 4. Social | Friends, parties and messages | Planned |
| 5. Marketplace | Trading gear between players, for in-game coins only | Planned |
| 6. Release | More worlds and tracks, and a Steam release | Planned |

Real money will never buy speed. The full plan is in the [game design](docs/design/2026-12-22-glidezero-game-design.md), and the newer look and riding are in the [anime riding test](docs/design/2026-12-23-anime-riding-test-design.md) and the [offline game design](docs/design/2026-12-24-anime-offline-game-design.md).

---

## Contributing

Each stage starts with a design in `docs/design/` and a plan in `docs/plans/`, and ends with a playtest. When you change something:

1. Keep the simulation free of Unity. Anything that decides a race belongs in `Simulation/`, anything seen or heard in `Game/`.
2. Never read frame time, the camera or the screen from the simulation, and add every new piece of race state to its hash.
3. Allocate no memory per tick or per frame while racing.
4. Record every new asset in `art/manifest.json`, with its licence. Use nothing copied from another game, film or brand.
5. Add or update tests with the change. `tools/test.sh all` should stay green.

---

## License

No open-source license has been chosen yet, so all rights are reserved. (c) 2026 [IdanAr](https://github.com/IdanAr).

The Baloo 2, Barlow and Barlow Condensed fonts are licensed separately, under the SIL Open Font License 1.1.
