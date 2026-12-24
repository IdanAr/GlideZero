# Equipment, coins and the shop: design

Date: 2026-12-24
Status: approved by the owner on 2026-12-24, including the board changes. No art credits. The approval also covered a restart of best times; that is
dropped, because Claude's reason for it was wrong (section 5).

**(user)** marks what the owner decided. **(proposal)** marks what Claude suggests; approving this document approves those too. Everything else is
Claude's call. It builds on [the offline game design](2026-12-24-anime-offline-game-design.md), section 13, and
[the game design](2026-12-22-glidezero-game-design.md), sections 5.5 and 5.8.

## 1. Why

"Each user in the real game will choose and customize his own player, there will be an inventory and equipments, and they'll give some advantage" **(user)**.
Today a rider is one of four fixed characters, and there is no reason to race again once a track is beaten. This step gives players a rider of their own and
something to race for, and shows whether collecting is fun before anything is built online.

## 2. Goals, non-goals, anti-goals

**It succeeds when the owner** builds a rider nobody else in the race looks like, earns coins, buys a piece after a few races, and can feel or see what it changed.

**In:** a chosen head, twelve pieces of clothing in four sets, coins, a small shop, an inventory, rivals in the same clothes, and boards that are fairer to each other.

**Not in, but planned for:** levels, stronger sets, stat points, rare drops, upgrades, selling, trading, new heads, anything online.

**Failure even if it works:**
- Equipment wins races that riding should win.
- One set is best everywhere.
- It looks or behaves like a phone game's shop: no timers, offers, chests, red dots or real money.
- Clothes with visible gaps or tears.

## 3. The rider

![The four sets](2026-12-24-equipment/sets.png)

- **A rider is a head plus clothes (user).** Kei, Rin, Taro and Sora are the first four heads: face, hair and skin colour. All are free and can be changed at any
  time. A head never changes how you ride. The hands take the skin colour of the head.
- **Three pieces of clothing (proposal):** top, trousers, shoes. The board stays its own choice. Gloves are part of the top, because the hands are.
- **Each set improves one stat, and clothes have no downside (user).** Choosing one stat already means not choosing another.

| Set | Stat | Made from | What the stat does |
|---|---|---|---|
| Slipstream | Speed | Rin's outfit | A higher top speed |
| Kickstart | Acceleration | Kei's outfit | Back to full speed sooner |
| Switchback | Cornering | Taro's outfit | Drifts cost less speed, more grip in bends |
| Counterweight | Balance | Sora's outfit | Up sooner after a stumble or fall, easier landings, harder to shove |

- **Pieces mix freely (user).** There is no extra bonus for a full set, so mixing is never a mistake (proposal).
- Each piece has the two colours its outfit has today, and both come with it. The board's glow follows the top.
- **The start (proposal):** you pick a head and one full set, which is yours for free. The first start after this update asks once, with the current rider already picked.
  So every rider always wears three pieces, and no plain starter clothes need to be made.

## 4. How strong it is

**The limit from before still holds:** everything together is worth at most about 3 seconds in a 2-minute race. This is how it is shared **(proposal)**:

| | Seconds in 2 minutes |
|---|---|
| The best clothes there will ever be, with stat points | 2.0 |
| The best board for a track, against Allround | 1.0 |
| A full first set, against no bonus at all | about 0.7 |

A first piece gives **+5** of its stat, so a full set gives +15. The scale ends at +45, which leaves room for the owner's plan: 3 or 4 new sets every five levels, each
tier +1 a piece better: +6 at level 5, up to +15 at level 50.

**What was measured.** A lone test driver rode 300 races for each setting, without perks. The game already has these four stats, at zero for everybody.
Numbers are seconds gained in 2 minutes with a stat at its full value.

| | Back Alleys | Neon city |
|---|---|---|
| Speed | 2.0 | 3.5 |
| Acceleration | 0.9 | 4.0 |
| Cornering | -0.3 | -0.9 |
| Balance | 0.2 | 1.1 |
| Rocket board | **4.5** | 2.2 |
| Carver board | **-3.6** | -5.7 |

Neon city's numbers are less certain, because this driver falls about seven times a race there. The driver also takes bends more neatly than a person, so Carver and Cornering are
probably worth more to a person than this shows. Two things still have to change:

1. **Cornering and Balance must be worth having.** They get the effects in the table of section 3. Each stat is then tuned to about 2.0 seconds at full value, on the
   average of both street tracks.
2. **The boards must be brought closer together.** Rocket alone is over the whole limit. Each board ends within 1.0 second of Allround on the average of both tracks,
   and no board is best on both. They keep their characters: Rocket fast and hard to turn, Carver slower and sharp.

The measuring driver gets a second, clumsier version that brakes for bends, stumbles and drifts, so that all four stats are measured and not guessed.

**Rivals (proposal)** wear a random mix of the same pieces, so each has +15 like the player. No two riders in a race look the same, and none looks like the player.
In this version clothes make nobody
stronger than anybody else. Rivals keep the Allround board.

**Sky Park** keeps its old riders and rules, so clothes neither show nor count there. It still pays coins.

## 5. Coins

![Coins after a race](2026-12-24-equipment/results.png)

**Races against rivals pay coins (user).** The amounts are proposals, to be adjusted after playing:

| Place | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| Against Easy rivals | 75 | 70 | 65 | 60 | 55 | 50 |
| Normal | 100 | 90 | 80 | 70 | 60 | 50 |
| Hard | 130 | 115 | 100 | 80 | 65 | 50 |

- *Changed on 2026-12-24:* the approved amounts were 100/80/65/50/40/30, x1.25 on Normal and x1.5 on Hard. 1,500 simulated player lives showed that they paid good players for staying
  on Easy and let beginners wait up to 13 races. Now last place always pays 50, and third place against harder rivals pays at least what winning a level below does.
- Leaving a race or not finishing pays nothing.
- **Medals pay once each:** bronze 50, silver 100, gold 200 on every track. A gold at the first try pays all three. Medals won before this update are paid at its first start.
- **Prices:** a top 400, trousers 300, shoes 300. The nine pieces not owned at the start cost 3,000.
- So everybody can buy something after 4 to 6 races, and owns everything after about 25 (an expert) to 60 plays (a beginner).

**Races pay coins, Time Attack gives medals.** Medals and best times already come only from Time Attack. There clothes show but don't count, and boards do, so
times stay comparable. Medals and best times stay as they are. The next goal on the home screen names Time Attack.

*Corrected on 2026-12-24:* this section first said that races give medals and best times too, and that best times therefore had to start again. The code has never
saved either from a race.

## 6. The screens

![Your rider](2026-12-24-equipment/outfit.png)

**The Rider tab** gets one line for each choice on the left: head, top, trousers, shoes, board, tricks. The chosen line opens on the right. Nothing there today is
lost; board and tricks are one press further away. The lists scroll, so they can grow. The handling bars show the four stats, board included.

![Trying something on](2026-12-24-equipment/shop.png)

**The shop is the second half of the same list**, not a place of its own (proposal):

- "Yours" has the pieces you own; one press wears one. "Shop" has the rest with their prices.
- Selecting a piece in the shop puts it on the rider in the middle, with a clear label, and the bars show what would change. This is the one exception to the rule that the
  menu shows the rider you race with. Leaving the list takes it off again.
- Buying asks once more, then wears the piece. Without enough coins, the button says how many are missing.
- When a slot's shop is empty it says "You own them all".

Coins are shown at the top right, on the Rider tab and in the results only. Everything works with keyboard, mouse and controller.

## 7. The art

**No credits are needed.** The four riders already share one skeleton. In a throwaway test Claude cut each into head, top, trousers and shoes and put them on each other. The riders in all
pictures here were made that way, and mixed clothes also held together in a crouch, a drift and a backflip.

Left to do when it is built:
- Shoes are cut too high and take the trouser cuffs with them.
- A few hems and waists show small jags close up. Trousers must be narrower wherever a top covers them.
- All 64 mixes of clothes are checked standing and in every move, from the menu's distance and from the race cameras.
- A rider becomes four models instead of one. Six riders must keep at least 60 frames a second on Neon city.

New sets later cost about 35 credits each, as the riders did. New colours cost nothing.

## 8. Approaches

**Who the rider is.** A head plus any clothes, or named characters with their own clothes. The owner chose the first: no two players need to look the same.

**How equipment is earned.** Coins and a shop, a fixed piece for each medal, or everything unlocked. The owner chose coins and a shop: a reason to race again.

**What makes a piece better.** Every piece gives and takes, dearer pieces are simply better, or a mix. The owner replaced all three: the set decides which stat, the level decides how much.

**How the clothes are made.** Cutting the riders we have costs nothing and is proven by the test. A new body with separately made clothes would give cleaner seams, but
costs credits for every piece and changes riders the owner already likes. Claude picks cutting. If the seams can't be made clean, this comes back to the owner before any credit is spent.

## 9. For the builder

- The simulation already takes `RiderStats` per rider and `StatModel` turns them into handling; +45 is a stat of 1. The new effects of Cornering and Balance belong there, not in the views.
- A catalogue in one place lists every piece: id, slot, set, stat, points, price, colours. Menus, rivals and prices all read it. Adding a set needs no new code.
- `EquippedSet` keeps head, three pieces with a colour each, board and tricks, by id. An old file becomes the head and set of its rider.
- Coins and owned pieces are one file, saved like the medals. A purchase is saved as one step, so a crash never takes coins without giving the piece. A damaged or missing file starts
  again and never blocks the game. An unknown piece is kept but not shown.
- **Offline coins and pieces never go online.** Players can change files on their own computer, so the online game will start fresh.
- Replays and the race's hash must include whatever new state Balance and Cornering add.
- Free to choose: exact effects within the limits above, wording, sounds, how a purchase is celebrated, the names of the pieces.

## 10. What the owner will be asked to try

Build a rider, race until the first purchase, and say whether it came too soon or too late, whether the new piece can be felt, and whether the boards still ride the way they should.
