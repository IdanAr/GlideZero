# Style guide

## The anime direction (from 2026-12-23)

The owner played the cartoon style below and turned it down as childish. New riders follow this section. The pictures are
`art/concepts/anime/street-rider*.png`; the owner called the characters great (2026-12-23) and wants them, and their boards, bigger in the
race without moving the camera: twice the stage 1b size (`art/concepts/anime/rider-size.png`).

- **Body:** about seven heads tall, long legs, sharp face, a serious young adult, normal hands and shoes. Never cute or toy-like.
- **Hair and clothes:** layered hair; an open street jacket and loose trousers that can swing in the wind. Riders differ in
  hair and jacket shape, not only in colour.
- **The four so far** (`art/concepts/anime/street-riders-four.png`): Kei, cropped orange jacket; Rin, hooded blue jacket; Taro, broad, green
  padded vest and a red top knot; Sora, slight, long white raincoat and blunt black hair. Each reads by shape alone from behind.
- **Colour:** player orange `#FF7A1A`, rival blue `#2F6BFF`. Trousers are light, so the legs stand out from the grey road.
- **Drawing:** two hard tones of light and shadow, thin ink lines.
- **Prompts end with:** "Sharp two-tone cel shading, thin confident ink lines, detailed clothing folds, serious sports-anime style,
  not cute, not toy-like. Plain white background, no text, no logos."
- Colour, world, road, budget and originality rules below still hold. The body rule and the prompt core below don't.

## The cartoon style of stage 1b

One page that every model, texture and picture follows. **Approved by the owner on 2026-12-23: the mix of directions A and B.**

## Rules for every direction

- **Seen from above.** Camera B looks down at about 50°, and a rider is 40-60 pixels tall. Shapes must read at that size. Fine detail shows only in the menus.
- **Body:** 3.5 heads tall, 1.8 m standing. Big hands and shoes, a simple face, no fingernails or fine folds. Every outfit has its own hair or hat shape and strong shoulder colour.
- **Colour:** one main colour, one support colour and one accent for each model. No large areas of pure black or white.
  - Outfits: orange `#FF7A1A`, blue `#2E8BFF`, green `#3DDC5A`.
  - Boards: ice `#E8F1FF`, red `#FF2E4D`, yellow `#FFD21F`.
- **World:** grass, water, road and props each keep to their own brightness band. The road is the calmest surface, so riders always stand out from it.
- **Outline:** 2 px for riders and boards, 1.5 px for items, 1 px for props, none on the ground.
- **Detail:** flat painted colour. No realistic textures, no baked shadows, no text inside textures.
- **Night:** sign text is never bloomed. It sits on a dark panel, and only the frame glows.
- **Over the road:** nothing. No arches, bridges, banners or roofs.
- **Boards:** no wheels. Each has its own outline shape: Allround rounded (1.8 x 0.7 m), Rocket long and pointed with a twin tail (2.25 x 0.6 m), Carver short with side wings (1.6 x 0.95 m).

## Budgets

| Model | Triangles | Texture |
|---|---|---|
| Rider with outfit | 15,000 | 2048 |
| Street rider with outfit | 30,000 | 2048 |
| Board | 3,000 | 1024 |
| Small prop | 2,000 | 512 |
| Medium prop | 6,000 | 1024 |
| Landmark | 20,000 | 2048 |

One material per model, except riders: one per outfit piece, plus the body.

## Originality

Prompts describe shapes, colours and materials. They never name an artist, studio, game, film, brand or real person. A picture that resembles an existing character or brand is dropped.

## Prompt core

Every prompt ends with this, word for word:

> Bold chunky cartoon style, big simple inflated shapes cut with a few crisp angular edges, flat colours in two hard-edged tones, thick clean dark ink outline, energetic and cheeky. No text, no logos.

- **Riders:** chunky proportions, angular shoulders and hair, zigzags as an accent, light trousers or shorts.
- **Ground:** calm plain grass. Patterns only in small plazas.
- **Road:** a calm greyed blue. Its walls carry no rider's colour.
- **Night:** bold neon tubes on walls, tents and rides.

The pictures are `art/concepts/stage-1b/ab-*.png`. The other files there are the directions that were not chosen.

## Working with Meshy's pictures

Meshy cuts the background out of every picture. A scene must be asked for as one solid object, "a single solid tabletop diorama", or it comes back empty. Pale roads get cut out too; the comparison sheet has them painted back in.
