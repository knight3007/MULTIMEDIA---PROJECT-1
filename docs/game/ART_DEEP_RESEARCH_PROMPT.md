# Deep Research prompt: art for Word Orbit (paste into ChatGPT Deep Research)

---

You are an art director and game-asset researcher. Do deep research on the web and answer in **Vietnamese** (keep asset names, URLs and license names in their original form).

## The product

- "Word Orbit" is a 2D desktop vocabulary-learning game (English/Japanese → Vietnamese) made in **Unity 6, Built-in Render Pipeline, uGUI + TextMeshPro**, 1920×1080. The target hardware is modest (GTX 1650, 16 GB RAM), so effects must be cheap.
- It is a university project, and the source repository is **public on GitHub**.
- Screens:
  - main menu;
  - a vocabulary library shown as a star map (each word pack = one planet);
  - flashcards;
  - a typing shooter "Meteor Defense" (meteors carry words, the player types to shoot them);
  - a results screen;
  - an AI-processing progress screen.

## Art direction (fixed, from the owner's reference image)

- **Flat / vector, soft, calm "night sky" look.** A deep navy (#0B1020) to teal (#0FA890) vertical gradient, glowing at the bottom center. Many small cyan-white stars, some with a 4-point sparkle.
- No photorealism, no noisy textures, and no pixel art. It must not distract from reading words.
- Palette: navy/teal background, cyan accent #59D8FF, mint #83E2B1, soft gold #F2D4A7, sakura pink #F7A8C8.

## What went wrong (avoid this)

- The current planets are photo-textured 3D-looking spheres (Screaming Brain Studios 2D Planet Pack). They clash with the flat vector background and look cheap next to the UI.
- They sit in boxy rectangular cards.
- The background stars only drift and follow the mouse. They have **no glow, twinkle, bloom or sparkle**, so the scene looks dead.

## What I need you to find

1. **Asset packs in ONE consistent flat/vector style** (ideally one artist or one pack family) covering:
   - 10–20 planets, distinct but harmonious; rings, moons, nebula/galaxy blobs;
   - star sprites: a soft round glow, a 4-point sparkle, a shooting star / comet with a trail;
   - a player ship, 3–5 meteor/asteroid variants, a laser, an explosion/hit spark;
   - UI: panels, buttons, progress ring, icons (speaker, flip, back, settings, check/cross), ideally in the same style.
2. **Licenses that allow use in a public repository and in a free academic game.** Prefer CC0, then CC-BY 4.0, OFL (fonts) or MIT.
   - For each pack, open the actual download page and quote the license line.
   - Say whether redistributing the files inside a public Git repo is allowed.
   - Say whether attribution is required and the exact credit text.
   - Exclude "personal use only", "no redistribution", AI-generated packs with unclear rights, and anything paid over 10 USD.
3. **Format and quality:** PNG with alpha at 512 px or more, or SVG. Note sizes, file count, download size and whether sources (AI/SVG/Figma) are included.
4. **Fonts:** one display font for titles that fits a calm space theme (OFL) and pairs with Noto Sans / Noto Sans JP. Vietnamese diacritics support is required. Check it.
5. **How to make the background feel alive in Unity Built-in RP, cheaply:**
   - twinkle, additive glow sprites, fake bloom without post-processing (or the Post Processing Stack v2 bloom cost on a GTX 1650);
   - parallax, shooting stars, a slowly rotating nebula, glints on planets.
   - Give concrete techniques: additive/soft-particle materials, `ParticleSystem` settings, a sprite glow shader (shader name or GitHub link + license), and frame-cost notes.
6. **5 reference games or websites** with a similar calm vector space look. Examples to check: Kurzgesagt-style illustration, *Alto's Odyssey*-like flat lighting, *Mini Metro* restraint, *Outer Wilds* menus, *Ztype* typing feedback. For each, say what to borrow (composition, glow, color, motion).

## Output format

- **Table 1, candidate asset packs (best first):**

  | Pack | Author | URL | License (quoted) | Public-repo OK? | Attribution text | Contents | Format/size | Style fit 1–10 | Why |
  |---|---|---|---|---|---|---|---|---|---|

- **Recommendation:** the single best combination, with at most 2–3 packs that look like one set, plus what is still missing and how to fill it (for example, a simple vector you can draw in Inkscape, with a short spec).
- **Table 2, fonts:** name, URL, license, Vietnamese support (yes/no, verified).
- **Section, Unity techniques:** a numbered list with settings and cost.
- **Section, references:** five items with a link and what to borrow.
- Mark anything you could not verify as **UNVERIFIED**. Do not invent URLs or licenses.

---
