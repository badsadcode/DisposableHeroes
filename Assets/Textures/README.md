# Disposable Heroes · Jungle Fever texture pack

Eight 512 × 512 RGB PNGs, sRGB base color only. Each tile was prepared for repeat wrapping and checked in a 2 × 2 preview. These are new optional assets. No scenes or materials were changed.

| Texture | Start with | Suggested Godot roughness |
| --- | --- | --- |
| jungle_grass | Main playable ground | 0.9 |
| packed_dirt | Trails and cleared patches | 0.85 |
| river_mud | A narrow strip along the banks | 0.65–0.78 |
| leaf_litter | Tree bases and overgrown edges, not the entire map | 0.95 |
| timber_planks | Hut walls and plank debris | 0.9 |
| corrugated_roof | Roofs, grain running downhill | 0.7 |
| weathered_concrete | Foundations and utility blocks | 0.9 |
| tropical_bark | Tree trunks and logs | 0.95 |

## First pass for AntiGravity

1. Test in OP-02 Jungle Fever. Keep the existing layout, collision, HUD, squad rings and pickup markers. Duplicate shared materials before swapping any textures.
2. Use the PNGs as Albedo in per-surface materials, beginning with a white tint. Enable repeat and mipmaps; keep filtering smooth enough to avoid shimmer at the gameplay camera. Start around 3 m per ground tile and tune at the actual zoom. Mix grass, dirt and leaf litter in broad irregular patches to break up distant repetition. Wet mud is for the shoreline; do not make the entire level shiny.
3. Give walls, roofs and foundations different materials. For non-metal surfaces use zero metallic. Keep roof metallic modest until a dedicated metalness mask exists for exposed metal vs. rust. The PNGs are not height, normal or roughness maps.
4. Check the texture pass before changing lighting or FX. For a separate rendering pass, soften the harsh shadows, break up the perfectly straight bright cyan water edge with the muddy shore material and water shading, and make short-lived dust and smoke effects clear without burying soldiers or selection rings. No shader, effects, or in-game testing is included in this pack.

## Image generation prompts

Built-in image generation: two four-tile atlas prompts, followed by separate crops and wrap-edge cleanup.

```text
Generate a game MATERIAL ATLAS, square image directly facing surface with exactly FOUR separate square textures, clean exact TWO BY TWO equal quadrants, hard borders at x=50% and y=50%, absolutely no gutters or margins, no labels, no props, no perspective, just flat color maps, no baked shadows, no highlights. Four textures are isolated, do not blend one into the next. Top-left: desaturated olive green tropical short grass ground with fine organic clumps and dusty brown undertones, low contrast. Top-right: compressed earthy umber jungle footpath, tiny sand and embedded pebbles, no tracks. Bottom-left: muted dark taupe damp silty shore mud, subtle aggregate, sparse very small smooth stones, no water painted in. Bottom-right: subdued forest-olive leaf litter, short scattered muted ochre fallen leaves on loamy soil, no large leaves. Original deliberately art-directed stylized low-poly game albedo: shades like flat subtle opaque painted fragments with controlled detail, matte realistic colors, not cartoon/neon/photographic; composed to look clean at top-down strategy-camera distance, soft contrast and no conspicuous individual repeat motifs. All edges evenly populated with texture, seamless-looking in each quadrant. These are base colors for lighting later, not rendered materials.

Generate a game MATERIAL ATLAS, square image directly facing surface with exactly FOUR distinct square material swatches in an EXACT TWO BY TWO equal quadrant layout, hard borders at x=50% and y=50%, absolutely no gutters or margins, no text, marks, nails, objects or perspective. Each quadrant is only a full-bleed front-on diffuse albedo texture, uniform illumination, no shadows or specular. Top-left: sun-weathered muted honey-brown VERTICAL rough timber wall boards with staggered subtle grain, periodic straight narrow seams, simple distinct hue shifts. Top-right: weathered desaturated blue-grey corrugated steel roof with VERTICAL equal-width corrugations, subtle patchy brown oxidation (few small stains), no large obvious rust blobs, no painted glare. Bottom-left: greige-grey rough poured concrete with very subtle pores separated by no seams, pale olive weathering; no cracks that would tile obviously. Bottom-right: dry deep warm grey-brown tropical tree bark, low contrast vertical fissures, restrained patches of muted olive lichen. Original art-directed stylized low-poly game albedo: hand-painted muted matte colors, softened squared clusters, visible materials at top-down game camera view, no photorealistic lighting, no scene, no diagonal camera. Uniform materials to each edge, and repeat friendly.
```

