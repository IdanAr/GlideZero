# GlideZero game: design

Date: 2026-12-22
Status: draft, awaiting approval
Title: **GlideZero**, chosen by the owner on 2026-12-24; until then its codename was `hoverboard`. Whether the name is free to use on Steam and as a trademark is still to be checked. The name must not be "Hoverboard ASDF" or anything close to it.

Research on the original game: [docs/research/hoverboard-asdf.md](../research/hoverboard-asdf.md).

How to read this document: anything marked **(user)** was decided by the project owner in conversation. Anything marked **(proposal)** was proposed by Claude and accepted without objection; it can still be changed. Anything marked **(builder's call)** is left to whoever plans and builds it.

---

## 1. Intent and why

The owner loved *Hoverboard ASDF* (Anipark, Korea, 2004–2005) as a child and played it for whole afternoons and weekends. The game shut down in 2005. Their memory of its features is vague. They want to build a new online hoverboard racing game in its spirit: **a fresh take, not a remake (user)**.

What made the original worth whole weekends, and what this game must keep:

- **Rider growth (user).** Grinding, levelling up, learning and upgrading tricks, chasing equipment.
- **Team play (user).** Team modes, especially Rugby, where teammates pass a ball.
- **A social world (user).** Strangers meet in rooms, add each other as friends, reconnect across sessions and grow a circle.
- **Trading (user).** An inventory, and a marketplace where players sell and trade outgrown gear.

The quality bar is "top-notch" **(user)**: it must not look or feel cheap. That ruled out a browser game.

## 2. Goals, non-goals, anti-goals

**Goals**
- A downloadable desktop game for Windows and macOS, released on Steam **(user)**.
- Races of up to 6 riders, solo and 3v3 team modes **(user)**.
- A growth loop where a fully built rider has a small, capped edge **(user)**.
- Rooms and friends that make strangers into regulars **(user)**.
- A coins-only player marketplace **(user)**.

**Non-goals (for now)**
- Consoles, mobile and browser.
- Ranked matchmaking (possible after launch) **(proposal)**.
- Clubs or guilds (possible after launch) **(proposal)**.
- Voice chat.

**Anti-goals: failure even if it technically works**
- **Pay-to-win.** Real money never buys speed, directly or through trading **(user)**.
- **Looking cheap or pieced together.** AI-made art in clashing styles counts as failure.
- **A newcomer can never win.** Skill must beat gear: one missed trick costs about as much as the whole gear edge **(user approved)**.
- **Empty rooms.** A player who wants to race should be racing within about a minute **(proposal)**.
- **A broken economy.** Duplicated items, runaway inflation or faked race rewards.
- **A clone.** No reuse of Anipark's name, art, tracks, characters or text.

## 3. Constraints

- **Who builds it:** Claude, working with AI tools, directed by the owner. There are no human artists, and no art packs are bought **(user: "AI plus you")**.
- **Engine:** Unity 6 **(user)**. Unity Personal is free until US$200K revenue in 12 months, then Unity Pro at $2,310 per seat per year.
- **Development machine:** the owner's Mac. Windows builds must still be tested on Windows (how is the builder's call: a Windows machine, VM or cloud runner).
- **Legal:** the original's rights are unclear and no reuse licence was found. Everything is original.

## 4. Approaches considered

| | Unity 6 (chosen) | Unreal Engine 5 | Godot 4 |
|---|---|---|---|
| Cartoon look | Strong, widely used for stylised games | Best visuals, aimed at realism | Good, behind the others in 3D polish |
| Online play | Good add-on libraries | Best built in | Weakest tooling |
| Building with AI | Official Claude Code plugin and MCP (beta). C# code | Official plugin, but Blueprints are visual, binary assets that are hard to edit as text. Slow C++ builds | Community MCPs only. Everything is plain text |
| Cost | Free under $200K revenue a year | Historically a 5% royalty above a threshold (current terms unconfirmed) | Free |

**Chosen: Unity 6 (user)**, because it balances the cartoon quality bar with how much of the work Claude can do directly. A browser game (three.js/WebGPU) was considered first and rejected by the owner as looking cheap.

Common to every engine option, and therefore decided:
- **Race servers decide results (proposal).** Clients send inputs; a server we run simulates the race and decides positions, coins and drops.
- **Backend: Nakama (proposal),** an open-source game server (Apache 2.0), for accounts, friends, chat, groups, room lists, matchmaking, storage and leaderboards. Inventory, marketplace and coin rules are custom server code on top of it. Before stage 3, confirm in Nakama's docs that its friends and wallet features cover what section 5.7 and 5.8 need.

## 5. The game

### 5.1 Look and camera

- **Camera: high chase (user).** It sits behind the rider, raised, and turns with them. Starting values from the approved mockup: 17 m behind, 15 m up, looking 9 m ahead of the rider, 60° vertical field of view, and the camera's heading smooths toward the track direction (lerp factor about 0.06 per frame at 60 fps). All tunable.
  - **After playtest 3 the owner chose the raised chase (camera B), which was the default until 2026-12-24 (user):** 18 m back, 22 m up, look-ahead 0 m (the rider is at the centre of the screen), 60° vertical field of view. It replaces the starting values above.
  - **Look back (user):** holding B or pressing the right stick in faces backwards from the same raised position.
  - **Rear markers (user):** an arrow in their colour, with the distance, for the 2 nearest riders behind, only within 20 m and only when out of view.
  - Camera A (quarter view) and camera C (the lower chase, with the starting values above) remain as switchable alternatives for now.
  - **Camera A shows at least twice the road it first did (user, 2026-12-24, after playing the menus):** 90 m back, 128 m up, 22° vertical field of view; the rider stays in the middle and the view never turns. The user's example is a video of the 2004 game. Only its framing was followed: a fixed diagonal view from far off, with about a second of road ahead. **Camera A is now the default (user, 2026-12-24).** It has no look back and no rear markers: the view already shows what is behind.
- **World: a bright cartoon world (user)** with saturated colours, theme-park rides, balloons, tents and trees. Every world also has **at least one neon night track (user)**.
- **Night readability rules:**
  - Sign text is never bloomed. Text sits on a dark panel and only the frame glows **(user)**.
  - Boards, light trails and the ball glow in team colours. Track edges and ramps are outlined in neon. Riders are lit slightly brighter than their surroundings **(proposal)**.
- Throwaway mockups of the camera and both looks exist in `.superpowers/brainstorm/` (camera.html, world.html). They show framing and mood only. The owner explicitly dislikes their low-detail graphics; the real game must look far better.

### 5.2 How the art gets made (proposal, within "AI plus Claude")

1. **Style guide first:** one page covering body proportions, palette, outline thickness, level of detail and polygon budgets. Approved by the owner on a few test characters before anything is mass-produced.
2. **Generate** riders, boards, clothing and props from text or reference images with **Meshy, on the Premium plan (user, 2026-12-23)**. Its paid plans give private, customer-owned models with full commercial use. Claude drives it through Meshy's official MCP connector.
3. **Clean up in Blender** with scripts run from the command line, so every step can be repeated and tested **(Claude's call; replaces Blender MCP)**: polygon budget, consistent scale, pivots and export. Riders get one shared humanoid skeleton, so every animation works on every rider.
4. **One shared toon shader in Unity URP**, used by every model, so assets from different sources look like one game.
5. **Clothing fits one body shape** and is swappable, because gear chasing is core.

### 5.3 Controls and race feel

From the original, adapted:

| Input | Action |
|---|---|
| Arrow keys / left stick | Steer, accelerate, brake |
| A, S, D, F | Tricks, one per slot. Press on a ramp; press twice for the bigger version |
| R | Spend boost |
| Space | Use item |
| G | Pass the ball (Rugby) |

Controllers are supported **(proposal)**; Steam players expect it.

- **Tricks:** a player learns many tricks and carries 4. Harder tricks take longer in the air, pay more boost and are riskier. A landed trick fills the boost bar. A failed landing is a crash costing about 1 second, not the race **(proposal)**.
- **What makes a trick land (Claude's call, tuned by playtesting):** the player presses a trick key during a short take-off window at the ramp lip. Pressing it twice inside the window picks the big version. The trick lands if its animation finishes before touchdown, so the risk is choosing a trick too long for that ramp's airtime. The Balance stat slightly widens the landing tolerance. Bots choose tricks by the same rule.
- **Items:** one slot; you cannot pick up another until you use yours (original). Three families (original), with these starting items **(proposal)**:
  - Attack: *Shockwave* (wobbles nearby riders), *Slick* (dropped behind you, slows whoever hits it).
  - Defence: *Shield* (blocks one attack).
  - Self: *Boost* (short speed burst), *Magnet* (Rugby only: pulls a loose or passed ball to you).
  - Riders further back get better items, to keep races close.
- **Feel (proposal):** hovering drifts slightly on turns; tracks have risky shortcuts; a race lasts about 2 minutes.
- **HUD:** lap, position, minimap, boost bar, item slot, the 4 trick keys.

### 5.4 Modes (user)

| Mode | Rules |
|---|---|
| Solo | Every rider for themselves, 2–6 riders |
| Team Point | 3v3. Finishing places become points, summed per team |
| Rugby | 3v3. One ball per team. The team whose ball carrier finishes first wins. Pass with G to a highlighted nearby teammate. Holding the ball slows you |
| Relay (reworked) | 3v3. Everyone rides the whole race, but each teammate scores only during their own lap. The others block for and boost whoever is scoring **(user picked; rules are a proposal)** |
| Time Attack | Alone against the clock. Medals per track unlock higher channels |

Computer riders fill empty spots in every mode **(proposal)**.

### 5.5 Growth (user approved the playback)

- **Loop:** race → XP and coins → level up → stronger or new tricks → tougher channels. Last place still earns something.
- **Four stats:** top speed, acceleration, cornering, balance. The player chooses where points go.
- **Tricks:** learn many, carry 4.
- **Gear:** boards that ride differently, plus clothing. Bought with coins, with rare drops after races.
- **Upgrades** never fail, but each costs more than the last.
- **The cap:** stats, gear and tricks together give a fully built rider about a 3-second edge in a 2-minute race over an equally skilled newcomer. One missed trick costs about the same.
- **Time Attack medals** unlock channel tiers (kept from the original).

### 5.6 Rooms and lobbies (user: room list plus Quick join)

- **Channels by tier**, unlocked by Time Attack medals.
- **Rooms** show mode, track, players and whether a race is running. The host picks mode and track, can set a password and kick players. Players stay in the room between races. Room chat.
- **Quick join:** pick a mode and land in an open room that fits your tier, or a new one.
- **Computer riders** fill empty spots after a short countdown.

### 5.7 Social (user goal; features are proposals)

- Friends list with online status and "Join" to go to a friend's room.
- Recent players: everyone you raced with lately, so you can add them.
- Parties of up to 3 that join rooms together and always share a team.
- Direct messages between friends.

### 5.8 Inventory and marketplace (user)

- **Inventory:** everything owned, with stats, rarity and "compare to equipped".
- **Sell to store:** instant, at a fraction of the purchase price.
- **Player marketplace:** list at your own price; search and filter by slot, rarity, stats and level; a small fee per sale removes coins from the economy to limit inflation **(proposal)**.
- **Direct trade:** a two-sided trade window; both players confirm.
- **Coins only (user).** Nothing trades for real money, so money never buys speed.
- **Protections (proposal):** server-side transactions (no duplication), trade limits for new accounts, flagging of suspicious prices.

### 5.9 Money

Real money never buys speed **(user)**. Whether the game sells anything at all (a purchase price, or cosmetics-only extras) is **not decided**. It doesn't affect stages 1–2; it must be decided before stage 3.

## 6. Stages (user agreed to this order)

1. **Racing core, offline.** Detailed in section 7.
2. **Online races.** Race servers, rooms with chat, Quick join, all five modes, computer riders filling spots.
3. **Accounts and growth.** Steam sign-in, Nakama, levels, stats, tricks, coins, gear, drops, inventory and store, all server-side.
4. **Social.** Friends, recent players, parties, direct messages.
5. **Marketplace.** Listings, search, fees, direct trades, abuse checks.
6. **Content and Steam release.** More worlds and tracks, store page, launch.

Each later stage gets its own short design pass before it is planned.

## 7. Stage 1 in detail: the offline racing core

**Purpose:** answer "is riding fun?" before anything online is built. The owner plays it and decides.

**Two phases (user: "rough first, then art"):**
- **1a, feel:** riding, tricks, items, bots, camera and both track layouts built with simple stand-in shapes. Checkpoint: the owner plays it and judges whether riding is fun. Rework happens here, before any art time is spent.
- **1b, art:** the style guide, the art pipeline (section 5.2), and real art replacing the stand-ins. Checkpoints: the owner approves the style guide's test characters, then the finished tracks.

**Spending (decided 2026-12-23):**
- **Meshy Premium: yes (user).** The owner buys it. Credits reset every month and don't roll over, so it starts only when the first pictures are due, not while the tools are being built.
- **Apple Developer Program: later (user).** Until then the Mac build opens with right-click → Open.
- How Windows builds get tested (a PC the owner has, a VM or a cloud machine) is settled when the first Windows build is due.

**Done when:**
- A Windows build and a macOS build run (the Mac build from a double-click only if the Apple Developer Program has been bought; see Spending).
- From a simple menu, the player picks a track and a mode (Solo against 5 computer riders, or Time Attack), races and sees results.
- Both tracks hold 60 fps at 1080p on a mid-range machine (builder sets a concrete reference machine; the owner's Mac is one test target).
- Keyboard and controller both work.
- The owner has approved the style guide's test characters.

**Content**
- **Two tracks:** a day track in a theme-park world and the same world's neon night track. Each has 3 laps of about 40 seconds, at least 3 ramps, boost pads, item boxes and at least one risky shortcut. The tracks may share a layout or not **(builder's call)**.
- **Riders:** one body with at least 3 outfits, and at least 3 boards that ride differently.
- **Tricks:** at least 8 tricks to choose 4 from (a pre-race loadout screen), with small and big versions.
- **Items:** Shockwave, Slick, Shield and Boost. Magnet waits for Rugby in stage 2.
- **Time Attack medals** (bronze, silver, gold) saved locally.

**Computer riders:** follow racing lines with variation, take ramps and do tricks, use items, and have at least 3 difficulty levels. They should feel like players, not like rails.

**Tuning hooks for growth:** the four stats exist as rider and board parameters with a debug panel, so the capped edge (about 3 s per 2-minute race) can be tuned now, before stage 3 builds the real progression.

**Architecture requirements that stage 2 depends on (proposal):**
- The race simulation is separate from presentation. It runs at a fixed tick, takes player inputs as commands, and never reads frame time, the camera or rendering state. Stage 2 must be able to run the same simulation on a headless server and replay inputs.
- Simulation results (positions, finish times, trick outcomes) are produced by the simulation alone. Clients never decide them.
- The movement model is arcade-style: a custom controller over the track surface, not free rigid-body physics **(proposal)**, so behaviour is predictable for netcode and bots.
- **Network model for stage 2 (Claude's call):** server-authoritative with client-side prediction and server correction. The server runs the simulation; clients predict locally and accept corrections. So the simulation does **not** need bit-identical results across Windows and Apple Silicon: ordinary floating point is fine, and it only has to replay inputs identically on the same build and machine type. Lockstep and rollback are ruled out.
- Which netcode library is used (Netcode for GameObjects, Netcode for Entities, FishNet or Mirror) is decided in stage 2's design pass. Stage 1 must not depend on any of them.

**Left to the builder:** project and folder structure, Unity render settings within URP, audio and music (placeholder is fine), menus' look, test strategy (at least automated tests for the simulation), and how AI-generated assets are versioned (Git LFS or similar).

### 7.1 Phase 1b in detail

Decisions here are Claude's proposals unless marked **(user)**. The build plan is `docs/plans/2026-12-23-stage-1b-art.md`.

**What camera B means for the art.** The camera looks down at about 50°. At 1080p a rider is roughly 40-60 pixels tall, the horizon is never in view, and the road is visible for only about 40 m ahead of the rider. So:
- Riders need big, simple shapes, strong colours on the head, shoulders and board, and a dark outline. Fine detail shows only in the menus, where the same models appear close up.
- The ground beside the road, and the tops of things, matter more than sky or distant scenery.
- Nothing tall may stand between camera B and the road, including when looking back.

**Riders.** One body and one skeleton. An outfit is four separate pieces (head, top, legs, shoes), so pieces can be mixed when gear arrives in stage 3. In 1b the player still picks a whole outfit out of three. The three boards get clearly different shapes as well as colours. Each of the 8 tricks gets its own pose.

**The world.** Both tracks belong to one theme park:
- **Sky Park** is the park by day: rides, tents, balloons, gardens and a lake.
- **Neon District** is the park's night quarter: arcades, food stalls, canals and lit rides. The layouts and names don't change.
- Both shortcuts run over water on open planks. That shows at a glance why their edges have no walls and why a rider can fall.

**Screens.** The stand-in menus and race display are replaced by a real, themed interface that works with mouse, keyboard and controller. The outfit and board screen shows the rider in 3D.

**Sound.** Simple placeholder effects and one music loop per track, with volume settings. Final audio comes later.

**Owner checkpoints**
1. **Pictures:** the owner picks the art direction from drawn options, before any 3D is made.
2. **Test characters:** two riders, a board and two props, shown inside the game by day and by night. Nothing is mass-produced until the owner approves them.
3. **Finished tracks:** a playtest, including the question 1a could not answer: is it fun?

**Steam.** AI-made art that ships must be declared on the store page, so the tool, prompt and licence behind every asset are recorded from the start.

## 8. Open questions to settle later

- The game's name (before the Steam store page, stage 6).
- Whether anything is sold, and how (before stage 3).
- Exact trick list, item balance and stat numbers (tuned through playtesting).
- Netcode library (stage 2 design pass).
- Hosting for race servers and Nakama (stage 2 design pass).
