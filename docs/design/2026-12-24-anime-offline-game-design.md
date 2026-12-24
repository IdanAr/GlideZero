# The offline game in the anime style: design

Date: 2026-12-24
Status: approved by the owner on 2026-12-24, with at most 450 art credits for step 1

**(user)** marks what the owner decided. **(proposal)** marks what Claude suggested and the owner has seen without
objecting. Everything else is Claude's call. This builds on the approved
[anime riding test](2026-12-23-anime-riding-test-design.md): its riding, hits, fairness rules and look stand. It replaces the
bright cartoon look and the menus of [the game design](2026-12-22-glidezero-game-design.md).

## 1. Why

The owner called Back Alleys the "right direction" **(user)**. Everything around it still has the look they turned down as
"a children game": two of the three tracks, the menus, the boards and most riders. This step brings the whole offline game up to
Back Alleys, so that online play is later built on a game the owner likes.

## 2. Goals, non-goals, anti-goals

**It succeeds when the owner** can start the game, see their own rider and board on the home screen, race five rivals on three
anime tracks from easy to hard, and find nothing left that looks like the old game.

**In:** three tracks, six riders in a race, six characters, new boards, new menus that follow what the player equips, perks.

**Not in:** online play, levels, coins, gear drops, market, friends, chat. More than three tracks. Changes to the camera or the
riding rules. A new stance while racing: the riding pose Claude drew for the menu was rejected **(user)**, so races keep theirs.

**Failure even if it works:**
- A menu that shows a different rider or board than the one you race with.
- Empty boxes for things that don't exist yet, or anything that looks like a phone game's shop.
- Riders in poses that look broken, or that look cute or toy-like.
- A crowd of six that makes falls feel like bad luck.

## 3. Approaches

| | 1. One playable step at a time (chosen) | 2. Everything, then show it | 3. New paint on the old tracks |
|---|---|---|---|
| How | Neon city first, judged, then the next step | Build all of it, one big playtest | Keep layouts, change the art |
| For | Mistakes are cheap; this worked for the anime test | Fewer stops | Cheapest |
| Against | The game looks mixed for a while | Repeats the stage 1b mistake | The owner asked for redesigned tracks **(user)** |

## 4. Tracks

![Maps](2026-12-24-offline-game/track-maps.png)

| | Sky ruins | Back Alleys | Neon city |
|---|---|---|---|
| Level **(proposal)** | Easy | Medium | Hard |
| Replaces **(user)** | Sky Park | stays | Neon District |
| Lap | 1,680 m | 911 m | 1,338 m |
| Laps | 2 | 3 | 3 |
| Race, Normal rival alone | about 2:14 | about 1:56 | about 2:48 |
| Road width | 20 m | as today | 16 m |
| Jumps a lap **(user: more)** | 4 | 2 | 4 |
| Shortcuts **(user)** | 2 | none | 2 |
| Bends | 15, wide | 9, five tight | 18, tight |

The exact pieces are in [track-layouts.txt](2026-12-24-offline-game/track-layouts.txt). They were raced in the real simulation by six
Normal riders, 8 races each: everyone finished, with 0.5 falls a rider on Sky ruins, 0.6 on Back Alleys and 1.5 on Neon city.

- **Known rough spots, to fix while building:** Hard rivals touch a wall about twice a race near 940 m on Sky ruins, and about five times on
  Neon city, mostly near 1,035 m.
- **Shortcuts** should save 1-2 s and ask for skill. The 1.3-1.7 s measured so far is an estimate. Rivals on street tracks can't take shortcuts yet;
  they must learn to, and Easy ones should rarely try.
- **Back Alleys** gets one more jump on the home straight **(user)**. Its lap changes, so old best times and medals there no longer count
  and are earned again.
- **New hazards.** Neon city: laser gates that switch on and off, and sliding barriers. Sky ruins: side wind in marked places, and broken edges. Each runs on
  the race clock, so it is the same for every rider. Each shows its rhythm before you reach it, and leaves a 6 m way through at every moment.
- All fairness rules of the anime test hold: seen 1.5 s ahead, nothing within 60 m after a boost pad or a jump, nothing above the road.
- **Looks:** Neon city is a rainy night city with cyan and magenta light and a calm dark road. Sky ruins is floating stone islands with old towers, grass and clouds
  far below. Pictures: `art/concepts/anime/anime-2-neon-track.png` and `anime-3-sky-track.png`. Sign text is never bloomed.

## 5. Riders and rivals

- **Six in every race (proposal):** the player and five rivals, on all three tracks. Time Attack stays alone.
- **Six different characters, in steps (user).** Orange and blue exist. Two come with Neon city, two with Sky ruins. Until then some rivals
  repeat in other colours.
- Characters differ in face, hair, build and clothes, not only colour, and can be told apart from behind at racing size. Same serious
  street style for all.
- **A character changes only the look, never the speed.** Boards change how you ride, as today.
- Rivals never wear the player's character in the same colours.
- The rival levels keep their names. "Bot level" becomes "Rival level".

## 6. What you equip is what you see

The owner's rule: when the player equips another rider style or board, the menu shows it **(user)**.

**Equipped** means one saved set: character, its colours, board, and four tricks. There is only one, and everything reads it:

| Place | Shows |
|---|---|
| Home | The equipped character holding the equipped board |
| Rider tab | The same, changing at once as you choose |
| Race | The same character on the same board |
| Results | The winner, with the winner's own character and board |

- Choosing something equips it. There is no separate save button.
- The set is remembered after the game is closed. **Today it isn't**, and on Back Alleys you can't choose a rider at all: the player is always
  orange. Both change.
- A missing or damaged save gives the starting set (orange, Allround, today's four starting tricks), never an error.
- **Any character must fit any board.** Each board knows where a hand holds it and how long it is, and the arm reaches for that place. So a new character
  or board needs no new pose. An automatic check goes through every pair: the hand is on the board, and the board is not through the leg or the floor.
- Later gear (online) joins the same set, so the menu will follow it too.

**One exception for a while:** until Sky ruins replaces it, the old Sky Park keeps its old rider. Its card says "old version".

## 7. Boards

The three boards keep their names and handling (Allround, Rocket, Carver) and get new looks: slim, dark, with a glowing edge and glowing
hover pads. The old teal ones go; the owner didn't like them **(user)**.

- Each has its own outline, so they can be told apart: Allround rounded, Rocket long and narrow, Carver short and wide.
- The glow takes the colour of the character's outfit **(proposal, shown in the pictures)**.
- They are modelled by script, like the sketches, so they cost no art credits.
- In a race they stay as big as today's boards. At the rider's side the board is drawn about a fifth shorter, or it would be as tall as the
  rider.

## 8. Menus

Style 2, "night" **(user)**: dark see-through panels, narrow capital letters, one orange accent. Laid out like a computer shooter's menu
**(user)**: tabs on top, the rider in the middle, few and large cards. Only the general layout is borrowed: no artwork, icons, fonts or
wording from any game.

**Home**

![Home](2026-12-24-offline-game/home-orange.png)
![Home with another rider and board](2026-12-24-offline-game/home-blue.png)

- The rider stands relaxed, facing you, the board upright at their side with one hand on it **(user)**. They breathe, shift their weight a
  little, and hair and clothes move. They don't spin, and there is no podium.
- Behind them: the chosen track, blurred and dimmed.
- Left: Solo race, Time Attack, and the next goal (the nearest medal). Right: the chosen track, and Start, always bottom right.
- Tabs: Play, Rider, Records, Settings.

**Tracks**

![Tracks](2026-12-24-offline-game/tracks.png)

- The chosen track fills the screen, with its map, level, laps and your best time.
- Tracks are one row that scrolls, so 3 or 50 both work **(user: must scale)**. Filters for world and level appear once there are more than
  six tracks. The menu is built from the track list: a new track needs no menu work beyond its pictures.

**Rider:** character, colours, board with its handling bars, and four tricks. Choosing a trick shows it: the rider steps on the board, does it, and
takes the board back to their side.

**Records:** best time and medal for each track. **Settings:** sound and controls. The race display, pause and results get the same style.

Everything works with keyboard, mouse and gamepad, and stays readable from 1280 x 720 up to wide screens.

**Left out on purpose (proposal):** event cards, draws, season pass, a second currency, "new" badges, worldwide chat. When online
comes, modes, friends, rooms and the market [fit the same frame](2026-12-24-offline-game/home-online-later.png).

## 9. Perks

Shield, shockwave, slick and boost come to all three tracks, after the owner has judged Neon city without them **(user)**.
A fifth joins them: a lightning ball that flies at the rider one place ahead and hits three times out of four. It slows them down to half and shakes them, but they stay on the board. The boost lasts 2 seconds **(user, 2026-12-24)**.

- Rivals on street tracks learn to use them.
- Strengths are set again for heavy hits. A shockwave alone never knocks a rider down: it shoves, and a wall may do the rest.
- The 1.5 s of safety after a fall also holds against perks.

## 10. Order of work

| Step | What the owner gets to play | Art credits, estimate |
|---|---|---|
| 1. Neon city | The new track, six riders, two new characters, rivals that take shortcuts, the extra jump on Back Alleys, choosing your rider on street tracks | about 350, limit 450 |
| 2. Menus and boards | Home, tracks, rider, records, settings, race display; new boards; everything follows what you equip and is remembered | 0 |
| 3. Perks | Perks on Back Alleys and Neon city | 0 |
| 4. Sky ruins | The easy track, with perks, and the last two characters. Old Sky Park goes | about 400, limit 500 |

Each step ends with a playable build and the owner's verdict, and gets its own build plan. In step 1 the owner sees pictures of the two characters before any
3D model is paid for.

**Credits.** About 540 are left of the 2,700 the owner allowed. Step 1 fits; it covers two characters (about 56 each) and eight city props (about
29 each), and the limit leaves room for failed tries. **Step 4 would not fit** and needs a new limit from the owner before it starts.
Prices are looked up again before each batch. Claude never buys credits.

## 11. How it is built

- Failing test first. The race simulation stays deterministic and allocates nothing, and every new `RiderState` field goes into the state hash.
- New hazards are part of a track's definition and follow the race clock.
- The equipped set is one object, saved beside the medals in the same safe way. Menus and races read it; neither keeps a copy.
- New characters move onto the shared street skeleton, as the blue one did. The holding pose is one clip on that skeleton.
- The orange rider has skin colour on some hair tips, visible at menu size. It is repainted by script.
- The old riding rules, riders, boards and props are deleted with Sky Park in step 4, not before.
- Work stays on the current branch. Nothing is merged or pushed without the owner's word.

## 12. Left to the builder

Exact shortcut places, hazard timing, medal times (from measured laps), prop lists, board details, menu sizes and movement, sounds, how
rivals weigh a shortcut, and the names of the characters until the owner wants to choose them.

## 13. Added after the owner played step 1 (2026-12-24)

**Verdict (user):** the look is "nice for now", the lap is "great", six riders "feels ok", the riders "are ok". Some shortcuts feel unfair but stay
for now. The red gates were easy to miss when up, so they are now 2.6 m high with bright lines.

**Every player makes their own rider (user).** In the real game each player chooses and customises a rider. There is an inventory, and equipment gives
advantages such as speed, acceleration and grip. This replaces "a character changes only the look" for what is *worn*; faces and hair still change nothing.

What was already agreed in [the game design](2026-12-22-glidezero-game-design.md), sections 5.5 and 5.8, still holds:

- Stats, equipment and tricks together are worth at most about **3 seconds in a 2-minute race**. One missed trick costs about the same, so skill beats equipment.
- Real money never buys speed.

Claude's proposals, not yet decided:

- **Slots:** board, jacket, trousers, gloves, shoes. A piece makes one thing better and another a little worse, as the boards do, so there is no single best set.
- **Time Attack** medals and records count without equipment bonuses, so that times can be compared.
- **When:** its own design and step after perks. Step 2 gets everything ready for it: one saved set that a list of worn pieces can join, and handling bars that show the
  rider's real numbers, whatever they come from. No empty boxes until there is something to put in them.

**Update:** [the equipment design](2026-12-24-equipment-design.md) takes over from here. A test showed that today's riders can be cut into pieces after all.

**A cost to know about.** Today's four riders are each one solid model, so their clothes can't be swapped. A rider that players dress themselves needs new art: one
shared body, heads and hair, and clothes as separate pieces. Step 4 plans art credits for two more riders of the solid kind. It is better to decide before then whether to put
those credits into the rider that players dress.
