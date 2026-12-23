# GlideZero

An online hoverboard racing game for Windows and Mac, made with Unity 6. You ride a wheel-less board that slides and
drifts through narrow streets, shove rivals into the walls and keep clear of what lies on the road.

It is an original game: its name, characters, tracks, sounds and pictures are its own. Playing online comes in a later
stage; today you race against computer rivals.

## Where things are

| Folder | What is in it |
|---|---|
| `game/` | The Unity project. Open this folder in Unity Hub. |
| `game/Assets/GlideZero/Simulation/` | The rules of riding and racing, without any graphics |
| `game/Assets/GlideZero/Game/` | What the player sees and hears: riders, camera, menus, sound |
| `game/Assets/GlideZero/Art/` | Finished models, pictures, shaders, fonts and sounds |
| `game/Assets/GlideZero/Editor/` | Helpers that work only inside Unity, such as the build |
| `game/Assets/GlideZero/Tests/` | Automatic tests |
| `art/concepts/` | Pictures the look was chosen from, one folder for each round |
| `art/source/` | The original file behind each model, one folder for each |
| `art/manifest.json` | How each picture, model and sound was made, and its licence |
| `art/style-guide.md` | How the game should look |
| `docs/design/` | What the game should be |
| `docs/plans/` | How each stage was built, step by step |
| `docs/playtest/` | How to try each stage, and what was decided |
| `docs/research/` | Notes about the 2004 game that inspired this one |
| `tools/` | Scripts that build and test the game and prepare its art |

`builds/` and `artifacts/` appear when you build or test. They are never saved in Git.

## Build and test

You need the Unity version named in `game/ProjectSettings/ProjectVersion.txt`, and Git LFS for the art. Close the Unity
editor first.

| Command | What it does |
|---|---|
| `tools/build.sh mac` | Builds `builds/mac/GlideZero.app` |
| `tools/build.sh win` | Builds `builds/win/GlideZero.exe` (needs Windows Build Support in Unity Hub) |
| `tools/test.sh all` | Tests the game |
| `tools/test.sh art` | Tests the art tools and checks `art/manifest.json` |
