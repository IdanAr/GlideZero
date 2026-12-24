# Neon city: decisions made while building

Step 1 of [the offline game](../design/2026-12-24-anime-offline-game-design.md). Each line says what was decided, why, and what it costs if it was wrong.

## Decisions

- Task 1: heads measured with hair, as Kei and Rin were (6.5) — Taro 6.5, Sora 6.6 — costs a slightly big head if wrong.
- Task 2: the full run failed only HasEveryKindOfObstacle (plan puts its fix in Task 3) — fixed in Task 2's commit so it is whole; re-proved by Task 3's full run.
- Task 3: RaceHud.ShowRecords also read the track's Id for best times; it reads RecordId now — the plan listed only GameFlow and MainMenu — cost if wrong: none, the race display would have shown the old lap's best.
- Task 4: the classic-rules tests ran over TrackLibrary.All, which no longer has Neon District — they now use a test helper, ClassicTracks (Sky Park, Neon District), so nothing they check is lost — cost if wrong: a helper to delete when step 4 remakes the classic tracks.
- Task 5: a rival keeps 0.7 m off a hazard, not 0.4 m, and holds the way it picked while that stays free — at 0.4 m Hard still had 3 hits a race from swinging as it settles — cost if wrong: rivals pass a little wider than they need to.
- Task 4: the drawing of gates and barriers (Task 9 steps 1 and 4, but for posts and models) is done now, in Game/Views/World/HazardView.cs, not in Task 9 — without it the committed track cannot be raced — cost if wrong: none, Task 9 replaces the shapes
- Task 6: RivalRoute reads a shortcut's middle itself; no RivalLine(TrackPath, ...) constructor — riding the middle is all a 7 m wide road needs — cost if wrong: rivals are a little slow on shortcuts
- Task 6: rivals don't drift within 60 m before a moving hazard — drifting, they can't time it — cost if wrong: Hard is slightly slower there
- Task 6: shortcut 1 moved into a new, deeper bend at the top right — the old one ran over the main road (0.81 m) and the plan's allowed changes couldn't clear it — cost if wrong: the track's top right differs from the map the owner saw
- Task 6: the bends round shortcut 2 are 70 degrees, not 90, and its mouth turns off by 14 degrees, not 46 — by hand nobody could stay in the old one (0 of 15 rides; now 15 of 15), and the old test passed only because the rider went the long way round — cost if wrong: that corner differs from the map the owner saw; lap 1,373 m, inside the plan's 1,360-1,395
- Task 6: EachShortcut_SavesOneToTwoSeconds measures Hard and Normal over 24 waits at the line, not Hard over 8 seeds — how a gate happened to stand decided the old result (0.5 s in Unity, 1.1 s outside) — range unchanged, 1-2 s; now 1.43 and 1.59 s in Unity — cost if wrong: none seen
- Task 6: RivalRouteTests.Ahead_GoesToTheGate_WhenTaking checks the lateral only from 20 m before the gate — the line is still moving over before that — cost if wrong: none
- Task 7: an outfit has a "colourName" and its colourways change every painted piece by colour, not the jacket alone, and also the paint between pieces — changing only the jacket left edges of the old colour (8.6% and 10.6% of it; now 0.2% and 0%) — so shoes and straps in the main colour change too — cost if wrong: none, one line in the manifest
- Task 7: RiderModel.Create is internal, for its GeneratedAssets parameter — all its callers are in the game or its tests — cost if wrong: none
- Task 9: the tower's model came out nearly black, so clean.py got a 'lift' setting (test_clean.LiftTests RED→GREEN) — free, no new Meshy order — cost if wrong: the tower looks a bit flatter; one number in art/manifest.json
- Task 9: houses are only as tall as SightLine allows, and nothing tall may hide the next 48 m of road (KeepsRoadAheadInView, extra to the plan) — the camera must see round every corner — cost if wrong: lower houses inside the bends
- Task 9: two house fronts and two wall strips instead of one of each — one repeats visibly, and pink only on the left wall tells riders which way they face — cost if wrong: two unneeded small pictures
- Task 9: "the road is calm" is held by the Python art tests, not a C# one — they read the pixels directly — cost if wrong: none
- Task 9: hazards pausing and restarting is tested in RaceRunnerPlayTests, not CityViewTests — only a running race can pause — cost if wrong: none
- Task 9: the barrier's model is stretched from 0.84 to 1.6 m deep — what you see must be what you hit — cost if wrong: it looks a bit fat
- Task 9: no steam, though the target picture has it — it would hide the road — cost if wrong: a slightly emptier street
- Task 9: the moon went from 40 to 68 degrees and alley-block left the roadside — long house shadows and yellow-black stripes both looked like something on the road — cost if wrong: shorter, less dramatic shadows
- Task 10: the music lasts 58.2 s, not 60 — 32 whole bars at 132 beats a minute, so the loop closes — cost if wrong: none
- Task 10: "harder than neon, calmer than alleys" is tested by loudness and by the share of sound above 2 kHz — nobody can listen here — cost if wrong: the owner finds the music too soft or too hard; a few numbers in sounds.py
- Task 11: no hazard was moved — six riders already ride fairly (Normal: 0.58 falls a rider on alleys, 1.23 on the city; Hard first to last 6.4 s and 9.1 s; all finish at every level) — cost if wrong: none
- Task 11: RivalTests drive their seeds side by side — the suite's slowest part; same races, same checks — cost if wrong: none
- Task 12: the shoving at the start stays — it is the street rules' own fight and falls are under the limit — cost if wrong: the owner finds Hard's first ten seconds unfair; a second or two without shoves at the start would fix it
- Final: Easy rivals fall about 1.8 times each on Neon city — only Normal has a limit, and Easy is meant to be beaten — cost if wrong: Easy looks clumsy
- Final: rivals read a gate 40 m along the road even round a bend — set by the plan; a player who knows the track can too — cost if wrong: Hard rivals seem to see through houses
- Final: a rider shoved into the side of a standing block counts as head-on — older rule, at most one in 24 races — cost if wrong: one unfair fall now and then
- Task 8: Taro's head is made 5% smaller by script (headScale) — on the shared skeleton Taro came out 1.84 m and under 6.5 heads — cost if wrong: one number in art/manifest.json
- Task 8: the test's chin is where the face falls back 5 cm, not 5.5 — a strong neck was read as chin — cost if wrong: none, the range 6.5-7.5 is unchanged
- Task 8: Sora's coat takes the weights of the legs under it ("coat" in the manifest; tail 25% loose, front 6%) — hung from the shared loose bones alone, thighs came through it — cost if wrong: the coat swings less than a real one
- Task 8: Taro's vest swings a fifth as much as Kei's jacket ("swing": 0.2) — vest, shirt and trousers are one skin in the model and tore apart — cost if wrong: a stiffer vest
- Task 8: second-colour rule for white goes by brightness as well as hue (recolour.py) — grey trousers would turn pink too — cost if wrong: none

## The owner's verdict, 2026-12-24

- The look is nice for now. The lap is great. Six riders feel fine. The four riders are ok.
- Some shortcuts feel unfair; kept for now.
- The red gates were hard to see when up: they are now 2.6 m high instead of 1.2 m, with five bright lines and a bright frame. A gate can no longer be passed by a low jump, but none stands near a jump.
- In the real game each player makes their own rider, with equipment that gives advantages: see section 13 of [the design](../design/2026-12-24-anime-offline-game-design.md).

## Small things left for later

- Final: after falling at a barrier's front, getting past takes up to 5.5 s at worst (median 2.5 s, as at a standing block; 1 in 10 over 4.2 s), and steering doesn't help
- Final: the race display doesn't warn that the race is about to end after the winner has finished
- Task 8: Taro's vest stretches to the elbow for a moment in a stumble with an arm thrown up (a rule against it made normal riding worse)
- Task 8: Sora's coat hem is a little ragged at the front knee close up; not seen at racing size
