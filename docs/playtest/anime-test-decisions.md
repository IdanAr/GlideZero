# Anime riding test: every decision made along the way

Copied from the build ledger. Each line says what was decided, why, and what it costs if it was wrong.

## Rulings I made

- SlideRules.Turn also takes the assist rate; the assist fades with steering — otherwise it fights a held turn and 90 deg/s is never reached — cost: small feel change on street only
- a tap up to 0.2 s before steering still kicks — fingers aren't exact — cost: none known
- a shove takes 15% of speed, not half — halving means nobody shoved can still be above 12 m/s and fall at a wall — cost: shoves cost less than wall stumbles
- riders touch as an ellipse 3.2 m long, 1.9 m wide — boards are 3.6 x 1.4 m, a circle leaves a visible gap — cost: BumpRadius 1.6 means length only
- hits below 6 m/s are scrapes — so a slow rider facing a block never falls again — cost: none
- SlideSpeedLoss 0.47, not 0.39 — at 0.39 a clean 20 m corner cost 9%, the target is 10-20% — cost: corners a touch slower
- GameFlowTests.EqualsDefaults_FalseWhenAnyFieldDiffers edited — it cast every field to float and TuningSet now has switches; it still checks every field — cost: none
- a drift has its own DriftSpeedLoss 0.25 — with the slide's loss a drift round a hairpin would be slower than braking — cost: drifts feel faster than in the original
- RiderState has KickWindow (seconds left in which steering turns a tap into a drift) and Straightening (the nose returns after a drift) besides the plan's fields — both needed by the plan's own rules — cost: none
- leaving the ground mid-drift ends it and pays what was earned — cost: none
- drift events are listed as silent until Task 9 gives them sounds — cost: none if Task 9 lands
- a rider stopped by the front of a block is moved sideways round it at 5 m/s, also while down — at a standstill the board can't steer, so they would be stuck — cost: looks like a tumble to the side
- tyres throw a rider back at no more than the reversing speed (8 m/s) — 17 m/s backwards costs 3 s and looks silly — cost: tyres hurt less
- Task 6: Back Alleys joins TrackLibrary.All only once it is dressed (Task 8) — tests over All need its pictures, music and scenery — until then the menu can't reach it
- Task 6: the lap is about 920 m, not 650-750 — the plan says to fit 35-40 s by length; Hard rides about 37 s a lap — if wrong, laps feel long
- Task 6: the camera-view test is in Tests/Game (the simulation can't see the camera); the puddle between the hairpins moved to where camera B shows it 1.5 s ahead
- Task 6: the rival follows a line worked out once per race (about 20 ms) and steers every tick; ReactionSeconds is the time between looks — steadier than sampling; if wrong, Easy reacts too well in steering
- Task 6: CornerShare also caps an unsure rival's speed in tight bends, squared — without it the levels were not 2 s apart
- Task 6: a hairpin's radius is measured at mid-bend; trick code moved to BotTricks, shared by both brains
- Task 6: rival tests race alone in Time Attack with the brain driving a player's entry — Solo needs two riders and Time Attack refuses bots
- Task 7: Pillow is not installed; the art tests run through uv's cached copies (uv run --offline --no-project --with pillow --with numpy) — nothing downloaded — cost: plain `tools/test.sh art` still fails on this Mac
- Task 7: no separate rider-street base; the orange rider's skeleton is street_rig and the blue body is moved onto it — saves credits — cost: a third rider must be moved onto it too
- Task 7: a street rider is one mesh, not four pieces — mixing pieces is out of this test — cost: outfits for street riders need work later
- Task 7: test_fit_outfit covers only hb_rig outfits; street ones have test_street — cost: none
- Task 7: ArtLibrary keeps Outfits (classic) and StreetOutfits apart, chosen by the track's rules — cost: none
- Task 7: loose parts are also blown back by speed, with a flutter — a pure lag shows nothing at steady speed — cost: none
- Task 7: shield, flame and own-rider ring grow with the rider — they are drawn around it — cost: none
- Task 7: ArtBudgetTests also walks StreetOutfits — cost: none
- Task 8: the anime shadow and thinner ink are scene-wide shader values, not copies of materials — riders and props join in, and no other track's material changes — cost: none
- Task 8: graffiti comes from a Meshy picture, not drawn in textures.py — more detail, 18 credits with the failed first one — cost: none
- Task 8: walls and wire fence are built in code (AlleyWalls); an eighth prop, prop-alley-building, was added — cost: none
- Task 8: the obstacle views' tests and code were written together, so the first run was not seen failing; the first build then showed no standing obstacles (a build cannot read a model's points); fixed, with a test whose failure on the old code was not watched, the proof being the game's log before and after — cost: a weak test could go unnoticed
- Task 8: a tipped barrel flies over the barrier — it must leave the road — cost: looks lighter than steel
- Task 8: the content, balance, bot-level and shortcut tests run over the classic tracks only; Back Alleys has its own (no shortcut, boxes or gear yet) — cost: none
- Task 8: on a street track the loadout hides the outfits and the menu says "1 rival" — the track has one rider in two colours — cost: no choice of colour in the test
- Task 8: menu cards are narrower and the time stands under the medal — three cards did not fit — cost: none
- Task 8: ground is worn grey concrete under a blue sky, not sand — the first version looked like a desert — cost: colours
- Task 9: hits reach the camera through RaceRunner.Ticked, so RaceRunner itself did not change — cost: none
- Task 9: shake and flash happen on street tracks only — the classic tracks stay as judged — cost: none
- Task 9: a bad trick landing on a street track counts as a fall for the flash — it looks the same — cost: one more flash
- Task 9: SoundTests and ArtLibraryTests ask with event value 1, since a drift that pays nothing is silent — cost: none
- Task 9: flash and shake run on the real clock, so they end while paused — cost: none
- Task 9: on the street track bursts are thin sparks and dust, no pink petals — at twice the size the old ones hid the rider and looked childish, which the owner rejected — cost: colours
- Task 9: Tasks 8 and 9 land in one commit — they share the sound script, manifest, library and showcase, and a half of either would not build — cost: a longer commit
- Task 10: the whole race was pictured with a new -race switch of the showcase, both riders driven by the hard rival — cost: none

## Final review

- Final review: self-review (the plan allows a fresh reviewer only if the owner agrees, and they have not been asked yet); found and fixed: flash made at the first fall — Flash_NeverStopsTheRace_AndIsGoneAfterARestart RED→GREEN

## Left for later

- Final: minor (deferred): the props beside the road repeat, and the green trees come from the older, rounder set.
- Final: minor (deferred): the menus keep the old look.
- Final: minor (deferred): `tools/test.sh art` needs Pillow, which isn't installed on this Mac; the art tests were run with a copy already on the machine.
