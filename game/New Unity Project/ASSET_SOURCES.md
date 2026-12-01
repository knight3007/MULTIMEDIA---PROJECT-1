# G-003 imported asset sources

Status: **PROVISIONAL sandbox candidates** (G-002 visual Option A is not owner-approved). Copied 2026-11-27 from the read-only library `game/UXUI/`; originals, ZIPs and licenses there are unchanged (tree fingerprint before = after `1e24458e…d590c1d1`, 1,580 files). No file was edited or upscaled.

| Imported path (`Assets/…`) | Source (`game/UXUI/…`) | Pack / license |
|---|---|---|
| `Art/Sprites/Ship/playerShip2_blue.png` | `kenney_space-shooter-remastered/PNG/playerShip2_blue.png` | Kenney Space Shooter Remastered, CC0 (`Art/Licenses/kenney_space-shooter-remastered_license.txt`) |
| `Art/Sprites/Meteors/meteorGrey_big1.png`, `meteorGrey_big2.png`, `meteorBrown_big1.png` | `kenney_space-shooter-remastered/PNG/Meteors/…` | same |
| `Art/Sprites/Enemies/ufoBlue.png`, `enemyBlack5.png`, `enemyRed1.png`, `enemyRed2.png`, `enemyRed3.png` (boss art, D-083, 2026-11-30) | `kenney_space-shooter-remastered/PNG/ufoBlue.png`, `PNG/Enemies/…` | same |
| `Art/Sprites/VFX/laserBlue01.png` | `kenney_space-shooter-remastered/PNG/Lasers/laserBlue01.png` | same |
| `Art/Sprites/VFX/shield1.png`, `fire00.png`, `star1.png` | `kenney_space-shooter-remastered/PNG/Effects/…` | same |
| `Art/Sprites/UI/buttonBlue.png`, `playerLife2_blue.png` | `kenney_space-shooter-remastered/PNG/UI/…` | same |
| `Audio/SFX/sfx_laser1.ogg`, `sfx_zap.ogg`, `sfx_twoTone.ogg`, `sfx_shieldDown.ogg`, `sfx_lose.ogg` (last three G-008) | `kenney_space-shooter-remastered/Bonus/…` | same; **not listened to yet** |
| `Art/Sprites/VFX/jam_orb.png`, `jam_spark.png`, `jam_bolt.png` (jam shots, S8, 2026-11-30) | `kenney_particle-pack/PNG (Transparent)/magic_03.png`, `spark_02.png`, `spark_06.png` | Kenney Particle Pack, CC0 |
| `Audio/SFX/sfx_jam.ogg`, `sfx_jam_fire.ogg`, `sfx_alarm.ogg` (S8, 2026-11-30) | `kenney_sci-fi-sounds/Audio/computerNoise_001.ogg`, `laserRetro_002.ogg`, `forceField_002.ogg` | Kenney Sci-Fi Sounds, CC0 |
| `Art/Sprites/UI/crosshair_color_a_double.png` | `kenney_ui-pack-space-expansion/PNG/Blue/Double/crosshair_color_a.png` (2× of the recommended Default file) | Kenney UI Pack Space Expansion, CC0 (`Art/Licenses/kenney_ui-pack-space-expansion_License.txt`) |
| `Art/Sprites/UI/panel_rectangle.png` | `kenney_ui-pack-space-expansion/PNG/Extra/Default/panel_rectangle.png` | same |
| `Fonts/NotoSansJP-Regular.ttf`, `NotoSansJP-Medium.ttf` | `Noto_Sans,Noto_Sans_JP/Noto_Sans_JP/static/…` | SIL OFL 1.1 (`Fonts/Licenses/NotoSansJP_OFL.txt`) |
| `Fonts/NotoSans-Regular.ttf` | `Noto_Sans,Noto_Sans_JP/Noto_Sans/static/NotoSans-Regular.ttf` | SIL OFL 1.1 (`Fonts/Licenses/NotoSans_OFL.txt`) |

## Import settings (set by `Assets/Editor/G003Builder.cs`)

Sprites: Texture Type Sprite (Single), 100 pixels per unit (camera orthographic size 5.4 = 1080 px tall), Bilinear filter, no mipmaps, Uncompressed, Alpha Is Transparency, Clamp, centre pivot, Full Rect mesh. 9-slice borders: `buttonBlue.png` 10 px, `panel_rectangle.png` 16 px.

Fonts: three TextMeshPro **Dynamic** SDF font assets (`Fonts/* SDF.asset`, 72 pt sampling, padding 7, SDFAA, 1024×1024, multi-atlas on, dynamic data cleared on build). Glyphs are added on demand, so imported vocabulary needs no pre-baked CJK atlas. `NotoSans-Regular SDF` falls back to `NotoSansJP-Regular SDF`.

Not copied into Assets: Content Pack media. `MediaProbe` reads the private test pack `reports/EXCEL_15_SMOKE/run-bc2d5460-…/content_pack_v46/` from disk (items stay `needs_review`, `test_only`).

Procedural (no asset): background gradient and star dots (`GalaxyBackground`). `Backgrounds/blue.png` was **not** used, so it does not replace the protected background concept.

## R5 planets (2026-11-29, owner-chosen art)

| Imported path (`Assets/…`) | Source (`game/UXUI/…`) | Pack / license |
|---|---|---|
| `Art/Sprites/Planets/planet_01.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Ocean - Clouds/256x256 Ocean - Clouds 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_02.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Alpine/256x256 Alpine 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_03.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Alpine - Clouds/256x256 Alpine - Clouds 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_04.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Cracked/256x256 Cracked 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_05.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Desert/256x256 Desert 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_06.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Ice/256x256 Ice 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_07.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Moons/256x256 Moon 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_08.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Ocean/256x256 Ocean 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_09.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Poison/256x256 Poison 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_10.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Radiated/256x256 Radiated 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_11.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Red Planet/256x256 Red Planet 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_12.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Rocky/256x256 Rocky 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_13.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Tropical/256x256 Tropical 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_14.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Tropical - Clouds/256x256 Tropical - Clouds 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Planets/planet_15.png` | `sbs_2d_planet_pack_1/small/Small 256x256/Volcanic/256x256 Volcanic 1.png` (circular alpha mask added) | Screaming Brain Studios 2D Planet Pack 1, CC0 |
| `Art/Sprites/Ship/playerShip2_red.png`, `Art/Sprites/VFX/laserRed01.png` (R6 menu ship) | `kenney_space-shooter-remastered/PNG/…` | Kenney Space Shooter Remastered, CC0 |
| `Art/Sprites/Planets/kenney_planet02/06/08/09.png` (R7) | `kenney_planets/Planets/planetNN.png`, cropped to the disc with a circle mask | Kenney Planets, CC0 |
| `Art/Sprites/Planets/gen_planet_00..17.png`, `ring_back.png`, `ring_front.png` (R7) | composed by script from `kenney_planets/Parts` (noise, sphere, light) with project palettes; rings drawn by script | Kenney Planets, CC0 / project-made |
| `Art/Sprites/UI/hud_*.png`, `ring_solid.png`, `route_dot.png`, `white.png` (R7) | drawn by script | project-made |
| `Audio/SFX/ui_tick.ogg` (R7) | `kenney_interface-sounds/Audio/tick_002.ogg` | Kenney Interface Sounds, CC0 |
| `Art/Sprites/UI/sheen.png`, `hud_tab_fill.png`, `hud_tab_stroke.png`, `hud_ruler.png`, `spinner_arc.png` (R7b) | drawn by script | project-made |
| `Audio/SFX/ui_lock.ogg`, `ui_flip.ogg`, `ui_known.ogg`, `ui_unknown.ogg` (R7c) | `kenney_interface-sounds/Audio/confirmation_001`, `switch_002`, `confirmation_002`, `drop_002` | Kenney Interface Sounds, CC0 |
| `Art/Sprites/UI/chip_fill.png`, `chip_stroke.png` (R8) | drawn by script | project-made |
| `Art/Sprites/UI/playerLife2_red.png` (R8) | `kenney_space-shooter-remastered/PNG/UI/playerLife2_red.png` | Kenney Space Shooter Remastered, CC0 |
| `Art/Sprites/Meteors/gen_meteor_*.png` (R8b, 18 files) | generated by `Tools/gen_meteors.py` | project-made |
| `Resources/Music/music_menu.ogg` (R10) | OpenGameArt "Galactic Temple" by yd, https://opengameart.org/content/galactic-temple | CC0 |
| `Resources/Music/music_game.ogg` (R10) | OpenGameArt "Exploration Theme" by CleytonKauffman, https://opengameart.org/content/exploration-theme | CC0 |
| `Art/Sprites/VFX/vignette_edge.png` (S8 final-wave edge glow) | generated with PIL (white edge alpha ramp) | project-made |
| `Audio/SFX/sfx_power.ogg` (S8b power-up pickup, 2026-11-30) | `kenney_sci-fi-sounds/Audio/forceField_000.ogg` | Kenney Sci-Fi Sounds, CC0 |
| `Art/Sprites/Power/power_bubble.png`, `power_recall.png`, `power_guard.png`, `power_spark.png`, `power_shield.png` (S10 power slots, 2026-12-01) | `kenney_space-shooter-remastered/PNG/Power-ups/powerupBlue_star.png`, `star_gold.png`, `shield_gold.png`, `bolt_gold.png`, `powerupBlue_shield.png` | Kenney Space Shooter Remastered, CC0 |
