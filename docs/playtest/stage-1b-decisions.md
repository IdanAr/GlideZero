# Stage 1b: every decision made along the way

Copied from the build ledger. Each line says what was decided, why, and what it costs if it was wrong.

## Rulings I made

- Task 2: the Outline pass has LightMode SRPDefaultUnlit, since URP draws no custom LightMode without an extra renderer feature, and SetShaderPassEnabled goes by LightMode. Tests ask through ViewMaterials.OutlineEnabled — cost if wrong: small, one tag.
- Task 2: added OutlineMesh.Smooth (smoothed normals into tangents) now, for stand-in cubes and capsules; Task 3 reuses it — cost if wrong: none.
- Task 2: extra DepthNormals pass, because the project's SSAO builds its depth from it — cost if wrong: small.
- Task 2: bloom was stripped from builds since 1a (LQ variant, no saved profile uses it); now HQ, kept by ShaderKeep/NightBloom.asset — cost if wrong: small.
- Task 2: night road #2A2F32 and ambient #4A4670, since Toon lacks Lit's sky reflections and the road went black — cost if wrong: colours, revisited in T8/T11.
- Task 2: trail 1.2x linear (plan said 2, in T6), night exhaust 2.5x: with bloom working, 2 hides riders in a pack — cost if wrong: one constant.
- Task 2: night screenshots pulled forward from T16.
- Task 3: boards use lengthMetres, since the pivot is the deck and the plan sizes boards by length — cost if wrong: one field.
- Task 3: outfits need displayName and mainColor in the manifest, because OutfitArt has them — cost if wrong: none.
- Task 3: clip ids are clip-<name>, so a clip and a sound can share a name while manifest ids stay unique — cost if wrong: file names in T6.
- Task 3: allowed licences are a fixed list (own work, Meshy paid plan, SIL OFL 1.1) — cost if wrong: one line per new licence.
- Task 4: park slices are drawn as tabletop dioramas, since Meshy removes backgrounds — cost if wrong: none, pictures only.
- Task 4: walls won't be orange and the road is greyer than in the mix picture, so orange and blue riders stand out — cost if wrong: colours.
- Task 5: neck, waist and ankle cuts are found as the shortest loop, not set per outfit — one less thing to measure — an odd outfit may need a hand-set cut.
- Task 5: outfits line up by height and a sideways slide only — proportions already match — hands sit about 4 cm off the bones.
- Task 5: the board is widened to 0.7 m and flattened to 0.26 m, deck 0.36 m up — its pads would sink into the road — Task 6 must raise riders to match.
- Task 5: riders glow 0.45 of their own picture at night — else too dark on the road — Task 6 must carry it into the game.
- Task 5: sign glow uses the whole picture as light, so its base glows too — fine for a test — Task 11 or so needs a mask.
- Task 6: outfits are recoloured by piece in our own tool (manifest "recolour"), not remade — free and keeps the approved shapes — cost if wrong: one manifest line.
- Task 6: trail, exhaust and the light under the board take the rider's colour, not the board's — owner asked for coloured trails — boards are then told apart by model only.
- Task 6: RiderPoseMath.Pick also takes the track, since a crouch needs the ramps; braking is told from lost speed, since the state has no brake — a light brake shows no pose.
- Task 6: flips and crashes turn around the middle of the body, not the feet — else heads go into the road — cost: one constant.
- Task 6: an outfit not made yet stays a stand-in instead of wrapping to another outfit — else its colour would be wrong — ends with Task 7.
- Task 6: Cheer and MenuIdle are made by our script too, not Meshy's library — free, and they stand on the board.
- Task 7: the Carver's drawing came back with holes in its deck; repainted by script (deck.png) instead of drawn again — saves credits — cost: none, the raw picture is kept.
- Task 7: bots still all ride the Allround board, as the plan says nothing of it and other boards would change how fast they are — cost: less variety in a race.
- Task 7: Rocket is 2.25 x 0.60 m and Carver 1.60 x 0.95 m, not the 1.8 x 0.7 m of the Global Constraints — the task asks for a long one and a short wide one, told apart from camera B — cost: two numbers in the manifest.
- Task 8: the road mesh repeats its first row at the end and the lap holds a whole number of pictures, so each is about 8 m, not exactly 8 — otherwise the picture breaks at the start line — cost: test RoadMesh_ClosesAtTheStartLine_WithoutDuplicateRows was replaced by Road_HasUvs_ThatMeetAtTheStartLine.
- Task 8: day barriers are pink and cream, not the orange and cream of the concept — the guide says walls carry no rider's colour — cost: one colour in textures.py.
- Task 8: the track name moved from above the start line to beside it — nothing may cross above the road — cost: the old sign test was replaced by Signs_..._BesideTheRoad.
- Task 8: night road is brighter than the old limit (0.25, limit raised from 0.2 to 0.3) — at 0.1 it couldn't be told from the ground — cost: a colour and a test number. The old C# check of the night road's colour was replaced by a check of its texture.
- Task 8: Walls_AreOneMetreHigh now looks 0.9 m out instead of 0.05 m, since barriers are 0.8 m thick with bevelled tops — cost: none.
- Task 8: textures are kind "texture" in the library and manifest, drawn by script, no Meshy credits — cost: none.
- Task 9: the tests and the code were written before the first run, so only three tests plus InstancedToon_IsKeptInBuilds were seen failing — the rest passed on their first run — costs: a weak test could have gone unnoticed; the final reviewer should look at GroundTests, SceneryTests and RestartTests.
- Task 9: SightLine_LowPropBesideTheRoad_DoesNot skips places on or within 2 m of a shortcut — a prop there really is in the way — costs nothing if wrong, the planner keeps off shortcuts anyway.
- Task 9: updated WorldLookTests — the camera now clears to a painted sky, and the new materials are checked — the old test expected one flat colour.
- Task 9: added two saved instanced materials in Resources/ShaderKeep — builds dropped instanced drawing, so no prop showed in the built game — costs a few more shader variants.
- Task 9: extra files RoadMap.cs, WorldView.cs and Haze.hlsl beyond the plan's list — shared by ground, planner and shaders.
- Task 9: Sky Park landmarks and all prop sizes are estimates until Tasks 10 and 11 make the models — the planner then uses each model's own size.
- Task 10: pictures and models were ordered all at once, not in batches of 6 — the style was already approved, and every one was looked at before its model was paid for — cost if wrong: more redos; two were needed (bandstand floor, coaster supports).
- Task 10: themes now have zones along the track with their own props, and the planner allows at most 3 alike in any 52 m — the plan's tests ask for variety and a character for each part — costs nothing known.
- Task 10: Plan_PropsStandOnTheGround now also checks 1 m round each prop's foot — a lamp looked as if it stood in the lake.
- Task 10: prop density raised to 26/32/26 per 100 m for near/middle/far — grass looked bare — low1_fps still 232.
- Task 11: worded signs (ARCADE, BACK ALLEY, NIGHT MARKET, NOODLES, CANAL WAY) are part of the theme and built by SignFactory beside the road — the plan says signs with words come from code — the words can be changed in SceneryThemes.
- Task 11: night props glow only where their paint is bright (new _GlowFrom in Toon.shader) — a whole glowing prop hides its shape and competes with riders — a very pale prop would glow all over.
- Task 11: no new real lights were added; only the riders' six count, the rest is glow and painted light on the ground — inside the limit of 8.
- Task 11: the big wheel came back without spokes twice, so the first model was kept and the spokes are added by tools/art/wheel_spokes.py — two redos is the limit.
- Task 11: the second hall and the second wheel reuse the same models as extra landmarks — more to steer by at no cost.
- Task 12: one Burst class (Views/Effects/Burst.cs) stands for the plan's Shockwave.cs and LandingBurst.cs — a landing, shockwave, crash and splash are the same shards and ring with other numbers — cost if wrong: split later, nothing else depends on it.
- Task 12: RaceEffects.Init gains an optional localRider (-1 for none); OnEvents and Render keep their signatures — the own-rider ring needs it — cost if wrong: none.
- Task 12: bursts, puddles, flame, bubble and ring use two small unlit shaders and Unlit, not Hoverboard/Toon — the constraint names models, roads and props; the item box does use Toon — cost if wrong: repaint.
- Task 12: updated tests of replaced view code: RaceEffectsTests.NoHazards_NoMarkers (pooled children are hidden, not absent), RiderViewTests.Shield_BubbleShowsExactlyWhileTheShieldIsUp (URP keyword check dropped, own shader), RaceRunnerPlayTests.SixBots_OneLapSkyPark (counts puddles, not every child) — cost if wrong: less coverage of those details.
- Task 13: DefaultAction is reduced to ConfirmedByKey for the pause and results screens only, and goes in Task 14 with them — those two are still the old kind and have no selected button — cost if wrong: none after Task 14.
- Task 13: the font ships as two fixed weights cut from the variable file (800 headings, 600 text), names kept — Unity shows only a variable font's default weight; the OFL text reserves no font name — cost if wrong: rename the files' internal names.
- Task 13: new manifest kind "picture" (Art/Pictures) for the menu's pictures, taken in the game by Showcase.Postcards — ground textures must tile and stay within 1024 — cost if wrong: none.
- Task 13: the screens use Unity's EventSystem and InputSystemUIInputModule, so Hoverboard.Game now references UnityEngine.UI (already installed) — one path for mouse, keys and controller — cost if wrong: own input code.
- Task 13: ScreenParts.cs, Sunburst.cs, Theme.tss and Resources/ScreenPanel.asset were added to the plan's files — a build keeps the panel's shaders only through a saved asset — cost if wrong: none.
- Task 13: SignFactory.Padding 0.6 -> 0.9 — the new font is narrower, which moved the sign footprints and put 4 sign towers in one 50 m stretch — cost if wrong: signs a little wide.
- Task 13: picked buttons use a deeper pink (#DB2A78) than the barriers — white text on the barrier pink is hard to read — cost if wrong: one line in Theme.uss.
- Task 13: updated test of replaced view code: WorldLookTests sign font name (LegacyRuntime -> font-heading) — cost if wrong: none.
- Task 14: the arrows for riders behind moved from CameraOverlay (IMGUI) to RaceHud; they stay between the trick keys and their mirror image, and two close ones stand side by side instead of stacked (RearMarkerMath.Row replaced by Beside) — stacked arrows would reach the road's middle — cost if wrong: an arrow's place shows the side a rider is on less exactly
- Task 14: PlayerInputReader.ConfirmPressed removed, every screen's confirm now goes through UI Toolkit — nothing used it any more — cost: none
- Task 14: the results tests stay in HudMathTests, not ScreenTests — they were already there — cost: none
- Task 14: the smoke run now draws the race display, since it is part of a frame — cost: its frame rate is not comparable with runs before Task 14
- Task 14: camera key hints show only for the first 10 s of a race — keeps the screen clear — cost: a player may forget the keys
- Task 15: EnteredShortcut and RaceOver are listed as silent — one is seen, the other comes with the results — cost: a missing cue
- Task 15: RaceRunner got a Ticked event, though the plan doesn't list the file — sounds need each tick's events before the next overwrites them — cost: none
- Task 15: volume is changed with - and + buttons in steps of 10%, not sliders — every screen keeps a button selected for controllers — cost: no finer steps
- Task 15: smoke and showcase runs are silent — they run unattended — cost: their frame rate leaves out the sound, which is small
- Task 15: sound settings are kept in sound.json beside medals.json — cost: none
- Task 15: laps, finishes, pickups and respawns of other riders are not heard, the rest fades out over 60 m — six riders would drown the player's own — cost: a rival's finish is silent
- Task 16: every lookup in the art library (models, clips, sounds, textures, pictures, fonts) is now an error that names the id, not only models — half a fallback would hide the rest — cost: one lost file stops a race from starting instead of looking wrong
- Task 16: also changed ArtLibrary, RiderModel, TrackMeshBuilder, ItemBoxView, SceneryThemes, WorldLook, SignFactory, OutlineMesh, MainMenu, Loadout, RiderPreview, GameSounds and Showcase, which the plan doesn't list; RaceEffects had no fallback left — cost: none
- Task 16: the open-items file keeps its name though it now covers 1b too — links stay valid — cost: a slightly wrong file name
- Task 16: the final review runs before the owner's playtest, so they play the fixed build — cost: none
- Final: reviewer's Minor 1 (resting mouse takes the selection) and Minor 2 (B dead on pause/results) re-graded to Important — a controller player loses a trick or gets stuck — cost: none
- Final: B or Esc on the results goes to the main menu — "back" from there has nowhere else to go — cost: an accidental press skips the results
- Final: Windows shaders and start-up hitches on restart, set aside by the reviewer, stay unchecked — no Windows module here, and restart has shown no stall in tests — cost: possible Windows-only problems

## Deferred minors

Small flaws left as they are. The ones that still apply are in `stage-1a-open-items.md`; the unused grass and paving was solved in Task 9.

- Task 5: mixed pieces can have different skin colours (hands, belly, calves belong to pieces).
- Task 8: grass and paving textures are drawn but not used until Task 9.
- Task 9: props get little of the coloured light on the ground at night; look again once Neon models exist.
- Task 12: the shockwave ring passes through barriers and slopes instead of following them.
- Final: Plan_NeverBlocksCameraB checks the planner with its own rule; the 3 m lag allowance is too small (real lag about 9 m)
- Final: ambient occlusion is computed but the toon shader never uses it
