# Style guide

One page that every model, texture and picture follows. **Status: draft, waiting for the owner to pick a direction.**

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
- **Boards:** 1.8 m long, 0.7 m wide, no wheels. Each of the three has its own outline shape.

## Budgets

| Model | Triangles | Texture |
|---|---|---|
| Rider with outfit | 15,000 | 2048 |
| Board | 3,000 | 1024 |
| Small prop | 2,000 | 512 |
| Medium prop | 6,000 | 1024 |
| Landmark | 20,000 | 2048 |

One material per model, except riders: one per outfit piece, plus the body.

## Originality

Prompts describe shapes, colours and materials. They never name an artist, studio, game, film, brand or real person. A picture that resembles an existing character or brand is dropped.

## Prompt core, by direction

- **A, Toy Park:** chunky toy-like cartoon style, soft rounded inflated shapes, smooth flat colours in two tones, clean dark outline, cheerful and simple
- **B, Street Ink:** bold street cartoon style, sharp angular shapes with exaggerated tapers, flat colours in two hard-edged tones, thick uneven ink outline, energetic and cheeky
- **C, Sky Circus:** storybook adventure cartoon style, sweeping curved shapes with crafted wood, canvas and brass details, warm flat colours in two tones, fine dark outline, wondrous and handmade
- **Mix of A and B (asked for by the owner):** bold chunky cartoon style, big simple inflated shapes cut with a few crisp angular edges, flat colours in two hard-edged tones, thick clean dark ink outline, energetic and cheeky
  - From A: chunky proportions, light trousers, calm plain grass.
  - From B: angular shoulders and hair, zigzags as an accent, ink outline, bold neon at night.
  - To fix when building: no rider colour on the road's walls, and a greyer road, so the orange and blue riders stand out.

## Working with Meshy's pictures

Meshy cuts the background out of every picture. A scene must be asked for as one solid object, "a single solid tabletop diorama", or it comes back empty. Pale roads get cut out too; the comparison sheet has them painted back in.
