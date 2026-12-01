# Latest handoff — G-007 Gameplay Configuration, Difficulty & Answer Modes

## R-004 S10 checkpoint (2026-12-01)

2026-12-01, `feature/unity-g008-baseline` / `6940b03` + uncommitted: **R-004 S10 (D-088).** Jam 1.5 s, faster first wave, an event every wave from wave 2, stored power-ups on keys 1-4, a 4-pass UFO with an escape penalty, combo-driven pressure. Codex implemented from Claude's spec; Claude reviewed, added the owner's follow-ups and verified. Build `Builds/G011_S10_Win64`. Not committed.

## Difficulty ladder checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **Difficulty ladder (D-087).** Normal is a little harder, Hard keeps three meteors on screen, Expert uses the old Hard numbers. Claude implemented and verified (tests, bots per difficulty). Build `Builds/G011_S9_Win64`. Not committed.

## R-004 S8 jam polish checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **R-004 S8 jam polish (D-085) and S8b Eclipse/power-up visuals (D-086).** Shots are targetable orbs with effects; fragments jam when they land; the last wave is a tense ĐỢT CUỐI; the answer console shows the current target; Eclipse shows choice cards in slow motion; power-ups have visible effects (D-086). Codex implemented from Claude's spec; Claude reviewed, fixed and verified (tests, EN/JA win bots, captures). Build `Builds/G011_S8_Win64`. Not committed.

## R-004 S7 jamming shots checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **R-004 S7 boss jamming shots (D-084).** Mothership drawn smaller; bosses fire one-character shots that one key destroys and that scramble meteor clues for 3 s when they land. Codex implemented from Claude's spec; Claude reviewed, fixed visuals and verified: EditMode 218/218, PlayMode 105/105, EN/JA win bots, jam captures. Build `Builds/G011_S7_Win64`. Not committed.

## R-004 S6 and boss art checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **R-004 S6 + boss art (D-082, D-083).** Adaptive pressure for Normal/Hard, extra session telemetry, flash intensity and slow-vocabulary settings; bosses now drawn as a UFO and an enemy mothership. Codex implemented both from Claude's specs; Claude reviewed, fixed the boss layout and verified: EditMode 215/215, PlayMode 102/102, EN/JA win bots and Hard lose bot, boss captures. Build `Builds/G010_S6b_Win64`. Not committed.

## R-004 S5 bosses checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **R-004 S5 bosses (D-081).** Comet Warden before wave 3 (3 sideways passes) and Lexicon Leviathan after the last wave (descending body, 3 nodes → 3-word core → escorts + final word; victory held until it ends). Codex implemented from Claude's spec; Claude reviewed, fixed the layout and verified: EditMode 210/210, PlayMode 100/100, build `Builds/G010_S5_Win64` (replaces G010_S4, deleted). Next: S6. Not committed.

## R-004 S4 power-ups checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **R-004 S4 power-ups (D-080).** Shield Cell, Time Bubble, Recall Beacon (75% assisted), Combo Guard, Chain Spark, won from Supply Cache (always) and Rescue Beacon (when HP is full). EditMode 204/204, PlayMode 95/95, build `Builds/G010_S4_Win64` (replaces G010_S3, deleted). Next: S5 bosses, through Codex. Not committed.

## R-004 S3 run events checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **R-004 S3 run events (D-079).** Seeded `EventDirector`; Meteor Shower, Rescue Beacon and Supply Cache pods (+1 HP), Eclipse choice (Dark Side ×1.5), Quiet Orbit (combo kept), Memory Echo (cued missed words). EditMode 198/198, PlayMode 91/91, build `Builds/G010_S3_Win64` (replaces G010_S2, deleted). Next: S4 power-ups. Not committed.

## R-004 S2 meteor kinds checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **R-004 S2 meteor kinds (D-078).** Shielded (from wave 2: break a short other word first, half points, then the core word) and Splitter (from wave 3: 2 slower fragments with other words; a fragment breach costs no HP). EditMode 190/190, PlayMode 87/87, build `Builds/G010_S2_Win64` (replaces G010_S1, deleted). EN and JA win bots at Hard: Victory with 6 shields, 14 fragments, no exceptions. Next: S3 events. Not committed.

## R-004 S1 gameplay checkpoint (2026-11-30)

2026-11-30, `feature/unity-g008-baseline` / `b565f4b` + uncommitted: **R-004 S1 gameplay (owner answered Q1–Q5, D-074–D-077).** Normal/Hard/Expert 5 waves (50 meteors), Easy 3; combo tiers 5/10/20 (×1.1/1.25/1.5), a miss drops one tier; a breached word echoes once after ≥4 spawns, never two echoes in a row; dev flag `-g006Invincible`. EditMode 183/183, PlayMode 85/85, build `Builds/G010_S1_Win64`. Builds kept: G009_R10 (report build, main), G009_R4 (fallback), G010_S1 (work in progress); R2/R3 deleted. Plan: `docs/game/METEOR_GAMEPLAY_PLAN_v0.1.md`. Next: S2. Not committed.

## R10 owner feedback round: job button, rename, growing flashcards, music, settings, Expert cross clue (2026-11-30)

2026-11-30, uncommitted on top of `b565f4b` (includes R8, R8b, R9):
- Library: the "Đang tạo bộ từ" button fills with the job progress (`RunProgress.Fraction`) and is hidden when no job runs; the Library now polls the job state every 5 s so a finished job stops showing as running. Planets are unique per pack (`PlanetSlot`, PlayerPrefs `mp1.planet_slots`; a new pack takes a free sprite). The locked pack can be renamed in the target drawer (click the name or "Đổi tên"; PlayerPrefs `mp1.pack_name:<key>`; empty restores the default; Esc cancels without leaving the Library). NEW stays only in the Library; the job screen no longer says "gắn nhãn NEW".
- Learn while loading (D-072): the runner rebuilds `content_pack_partial` after every 2 more ready words (not for the last word) by building `content_pack_partial.next` and swapping folders; Unity ignores the swap folders. Flashcards on a partial pack check every 3 s and append new words at the end of the deck. Needs a rebuilt Docker image (`docker compose build pipeline`) before a real run uses it; not rebuilt yet.
- Expert cross clue (D-073): GameSetup custom panel shows "Gợi ý chuyên gia" only at Expert: Vietnamese meaning, show Japanese type English, or show English type Japanese (switches the learning language). `GameConfig.CrossClue`, `LearningItem.CrossText`.
- Music: `MusicPlayer` (persistent, crossfade, silent in batch mode) plays `Resources/Music/music_menu.ogg` (Galactic Temple by yd, CC0) and `music_game.ogg` in Meteor Defense (Exploration Theme by CleytonKauffman, CC0). Settings console on the main menu (`SettingsView`, `GameSettings`): master and music volume in 10 steps, reduced motion (persisted), fullscreen.
- Verification: EditMode 178/178, PlayMode 85/85, Python 244/244; build `Builds/G009_R10_Win64` (R9 and R6dev removed). Not checked live: music playback and volume by ear, rename typing with IME, growing flashcards in a real Docker run.

## R9 Excel import as a planet scan (2026-11-30)

2026-11-30, uncommitted on top of `b565f4b` (includes R8 and R8b):
- New `Scripts/UI/PlanetLoader.cs`: a dim planet spins while its lit copy fills from the bottom with progress (RectMask2D), glowing surface line, outer progress ring and percent; while the system boots a scan arc sweeps instead. Unscaled time; F2 stops motion.
- ImportExcel: "Trạm quét // Tìm hành tinh mới", system console (scanner planet, status, choose workbook) and signal console (preview rows, diagnostics as signal noise, start "Bắt đầu nạp hành tinh"). Docker start plus AI warm-up reads as "Khởi động hệ thống"; ready text is `ImportExcelController.ReadyText`.
- PipelineJob: big planet loader on the left, stage list grouped as KHỞI ĐỘNG HỆ THỐNG (Docker, Qwen warm-up) and NẠP HÀNH TINH (scan words, images, audio, add to Library with NEW). The planet sprite is keyed on the job id, and the Library uses the same key for imported packs, so the loaded planet looks the same there.
- Library: imported packs show a NEW chip and "MỚI" next to the sector until the player locks onto them once (PlayerPrefs `mp1.seen_imports`, EditMode tested).
- Verification: EditMode 171/171, PlayMode 84/84; build `Builds/G009_R9_Win64` (superseded by R10 and removed; R8b and R6dev removed). Job screen checked with a fake running/starting job in a temp jobs root, no Docker run. The ImportExcel capture started Docker Desktop through the normal flow; it was stopped right after. No real import was run.

## R8b results charts, meteor art, harder Normal/Hard (2026-11-30)

2026-11-30, uncommitted on top of `b565f4b`:
- Results screen (`Scripts/Game/ResultsView.cs`, new): three animated rings (word accuracy, typing accuracy, vocabulary coverage), eight count-up stat tiles, an outcome bar for the 30 spawns (correct / missed / unresolved), a per-word error chart (missed / wrong Enter / typos, 6 worst words) and a grade badge S-D (`GradeFor`, EditMode tested). Unscaled time; F2 shows the final state. `ResultsText()` (D-049 text) is still built for tests and logs, its label is hidden.
- Meteors: 18 original cel-shaded sprites from `game/New Unity Project/Tools/gen_meteors.py` (rock, dust, ice, molten, gold, amethyst; 3 shapes each), glow aura per kind, random rotation. Kenney flat meteors and the photo-real OpenGameArt packs were tried and dropped (owner: "hơi chán", then "hơi real quá"). Size and hit radius unchanged.
- Difficulty D-071: Normal fall 15 to 13 s, spawn 6 to 5 s; Hard fall 12 to 10 s, spawn 5 to 4 s; Expert fall 10 to 8.5 s, spawn 4 to 3.5 s so it stays above Hard. GameConfig defaults follow Normal.
- Verification: EditMode 170/170, PlayMode 84/84; build `Builds/G009_R8b_Win64` (superseded by R9 and removed); drafts R6dev and R8 removed. Owner has not played the new difficulty; the dev bot now loses Normal at time scale 2-6, so bot captures show a lost game.

## R8 Meteor Defense console pass (2026-11-30)

2026-11-30, uncommitted on top of `b565f4b`:
- Gameplay: top HUD console plate (shield HP as red ship icons, header, wave/combo, score, progress), pill Back/Pause, console answer box with chip input. Meteor clue/answer labels are chamfered chips (`UI/chip_fill`/`chip_stroke`) with edge colour for idle/selected/wrong; the target gets a slowly turning tick ring plus closing lock-on brackets. Glowing, humming shield line; red ship and red lasers (same ship as the menu) with an engine glow; glow flashes on hits and on destroy.
- Pause/End/Error overlays use the console plate and pill buttons; results ring is `ring_solid` with a faint track. Console decorations ignore layout groups.
- GameSetup: console panels, title tag, pill options with a lit selected state (teal fill, cyan text, bold underline), ghost custom toggle (`+ Tuỳ chỉnh`, the ▾ glyph was missing in the font), chip preview, primary Start pill.
- Verification: EditMode 161/161, PlayMode 84/84; build `Builds/G009_R8_Win64`; drafts R6dev and R7d removed. Motion (lock-on, flashes, shield hum) and sound not seen live.

## Checkpoint 2026-11-29 (end of day)

Branch `feature/unity-g008-baseline`: commits `1db1601` (furigana pipeline) and `4a489a3` (Unity UI redesign R4-R7d) plus this docs commit; not pushed. Latest build `Builds/G009_R7d_Win64`; demo fallback `G009_R4_Win64`. Next (2026-11-30, owner): apply the same art direction to Meteor Defense, then Results and the AI job screen; delete draft build `G009_R7c_Win64` once it is closed. Left out of commits on purpose: README.md, comand.txt, unified_dataset_v1.json, integration_notes.md, schedule/, Noto SDF font assets, .claude/, the Kaggle notebook, game/UXUI/, the background image, reports/.

## R7d keyboard map (2026-11-29)

2026-11-29, uncommitted on top of R7c: owner said the arrow keys were unfinished.
- Library `Navigate()`: chart up/down along the route, up from the top planet to Rescan, right into the target console, left to Back; header Back · Import · Job with left/right, down into the chart or console; console EN|JA over Learn over Play, left back to the chart. Disabled or hidden buttons are skipped; Library buttons use navigation None so only this map moves focus.
- `ButtonFx`: keyboard focus plays the same tick as hover (not on the scene's first focus or on mouse clicks).
- Flashcard: buttons never keep focus (no double action from Enter/arrows); ↑ ↓ also flip; key hint row at the bottom.
- Tests: new PlayMode `ArrowKeysWalkChartHeaderAndTargetConsole`. EditMode 161/161, PlayMode 84/84. Build `Builds/G009_R7d_Win64`; draft R7b removed; R7c is still open (file in use) and stays until it is closed.

## R7c keyboard, ship and flashcard pass (2026-11-29)

2026-11-29, uncommitted on top of R7b:
- Library keyboard: arrows move the scan focus along the route with a tick (no lock); Enter locks the focused planet (`ui_lock.ogg`); Enter on the locked planet opens its flashcards (`Confirm()`). Rows have navigation None so Unity's own arrow navigation no longer fights the chart; arrows still walk buttons when a button has focus.
- Menu ship (`CursorShip`): two-layer engine exhaust (orange glow + hot core, stretches with thrust, flickers); `WingTrail` TrailRenderers on the two yellow wing stripes emit fading streaks only above 3.5 u/s.
- Flashcard (`VocabularyPreview`): console card in the centre (front: word + hint; back: image, small word and meaning), face tag, counter in the card, known/unknown buttons flanking the card, controls row under it, progress dots (known green, weak amber, current white). Marking stamps "ĐÃ THUỘC"/"CHƯA THUỘC", flashes the card edge, plays a sound and moves to the next card after 0.6 s. Flip, move, known and unknown sounds from Kenney Interface Sounds. Current language pill reads as switched on. Dev flag `-g004Flip` captures the back face.
- Tests: new PlayMode `EnterLocksFocusedPlanetThenOpensFlashcards`. EditMode 161/161, PlayMode 83/83. Build `Builds/G009_R7c_Win64`.
- Drafts removed per owner rule: builds G009_R5a, R5, R6, R6dev, R7 and scratch captures. G009_R7b could not be removed because it is open (file in use).

## R7b owner fixes (2026-11-29)

2026-11-29, uncommitted on top of R7: owner said the pill hover brackets and the Back button looked wrong.
- `ButtonFx`: hover/focus now draws a rounded outline (`pill_stroke`) that settles around the pill and a one-time light sheen (`UI/sheen.png`, clipped by `SheenClip`); `Pulse()` repeats the sheen. Back button on every screen is now the same glass pill (`BackButton` helper).
- Library: the target console is always visible; with nothing selected it shows "Chưa khóa mục tiêu" and short how-to notes, actions and planet hidden (`drawerActions`, `drawerPlanet`). Rescan shows a spinner and shimmer inside the button for at least 0.9 s and ignores repeat clicks while scanning. The chart console uses its own tabbed frame (`UI/hud_tab_fill`/`hud_tab_stroke`) and a ruler strip, so it no longer copies the right console.
- Verification: EditMode 161/161, PlayMode 82/82; build `Builds/G009_R7b_Win64`. Hover sheen and sound not seen live.

## R7 Library console pass (2026-11-29)

2026-11-29, `feature/unity-g008-baseline` / `1917e60` + uncommitted: **R7 Library redesign as a ship control console, verified by Claude with in-game self-captures.**
- Library: chamfered HUD consoles (generated sprites `UI/hud_fill`, `hud_stroke`, `hud_corners`, `hud_grid`, `hud_tick_ring`, `ring_solid`, `route_dot`, `white`), scrollable star chart with soft-edge mask and a thin scrollbar. Chart rule: newest pack at the top, zig-zag route with dotted links, planet size grows with word count, sector tags `SEC-NN`.
- `Scripts/Library/PlanetNode.cs`: planets spin under a fixed shade; hover/focus speeds the spin, grows the planet, brightens halo and tick ring, closes lock-on brackets, plays `Audio/SFX/ui_tick.ogg` (Kenney Interface Sounds, CC0). The selected pack keeps the brackets and keyboard focus. About one pack in three gets a still ring (`Planets/ring_back`/`ring_front`). `Scripts/UI/Spinner.cs` spins the detail planet.
- Planets: Kenney planets 02/06/08/09 cropped plus 18 `Planets/gen_planet_NN.png` composed from Kenney Planets parts (CC0); 28 planet types in total.
- Main menu: `ButtonFx` adds the same lock-on brackets and hover tick to every pill button.
- Verification: EditMode 161/161, PlayMode 82/82 (one rerun: `RapidCorrectAnswersSpeakOnlyTheNewestWord` failed once on timing, passed on rerun). Build `Builds/G009_R7_Win64` 0 warnings/errors. Motion, sound and scrolling with many packs not seen live.
- Next: owner checks G009_R7; then the same art direction for flashcard, Meteor Defense, Results and the AI job screen. Nothing committed or pushed.

## R6 main menu art pass (2026-11-29)

2026-11-29, `feature/unity-g008-baseline` / `1917e60` + uncommitted: **R6 main menu art pass (owner feedback "UI tệ"), verified by Claude with in-game self-captures (`-g003Capture`).** Assets from the owner's ChatGPT deep-research report, all CC0/OFL, in `game/UXUI/` (Kenney Particle Pack, Interface Sounds, Sci-fi Sounds, Exo 2; Lucide download failed, not needed yet; gishadev pack not downloaded yet). Menu: Kenney planet00 (cropped to disc, circle mask) + procedural terminator shade, additive halo (`Assets/Materials/Glow_Additive.mat`, Legacy Particles/Additive), tilted anti-aliased orbit split front/back with the moon passing behind, rim glint, Exo 2 SemiBold title (static instance made with fontTools), pill buttons. Background (all scenes): navy-to-teal gradient per the reference image, additive halos on ~30% of near stars, Kenney star_07 sparkles that twinkle, a pool of 3 shooting stars every 1.8-4.5 s. `CursorShip` (menus only, not MeteorDefense/Sandbox): red Kenney ship follows and turns toward the pointer with lag, click fires a red laser that sparks at the pointer; cursor is a Kenney crosshair (`GameCursor`). EditMode 161/161, PlayMode 82/82, build `Builds/G009_R6_Win64` 0 warnings/errors. R6 second menu pass (owner feedback): subtitle removed; logo is spaced "W O R D" over a large "ORBIT" (Exo 2, white-to-cyan vertex gradient, TMP underlay glow `Assets/Materials/Title_Glow.mat`, breathing) with a thin arc and a comet circling it (`TitleMotion`); pill buttons get `ButtonFx` (hover 1.04, press 0.97, soft `pill_glow` behind, primary glow breathes); planet centred in the right half (anchor 0.75), orbit tilted -24 deg with the moon on the same tilted ellipse; three slow concentric rings behind the planet (Kenney light_03, magic_02, circle_03, alternating directions); cursor is a drawn cyan reticle that turns red while the left button is held (`GameCursor`). EditMode 161/161, PlayMode 82/82, `Builds/G009_R6_Win64` rebuilt. Next: owner checks the menu; then Library star map, flashcard, Meteor Defense with the same art. Not committed.

## R5 verified checkpoint (2026-11-29)

2026-11-29, `feature/unity-g008-baseline` / `1917e60` + uncommitted: **R4, R5-UX1, R5-UX2 VERIFIED by Claude (headless).** EditMode 161/161, PlayMode 81/81, Python 243/243. Builds `Builds/G009_R4_Win64` (owner fixes 1-9 + furigana display), `G009_R5a_Win64` (redesign part 1), `G009_R5_Win64` (current: star map, results, typing feedback, presets), all 0 warnings/errors. Claude fixes on top of Codex: deck weights only explicit "Chưa thuộc" (D-070 updated), Library keeps import enabled while Docker Desktop is idle (D-069 regression from R3), constellation line sprite, test timing/selectors. Docker image rebuilt with owner OK (`fugashi==1.5.2` because 1.4.0 has no cp314 wheel, `unidic-lite==1.0.8`); in-container check: 虹→にじ, 雨が降る→あめがふる, 食べる→たべる, ねこ→None, but 日本語→にっぽんご (unidic-lite picks ニッポン; known limitation, no override yet). Not committed. Next: owner UI check of R5; R4 stays the demo fallback.

## R5-UX2 handoff (2026-11-29)

- Source edits: `G003Builder`, Library/Setup/Meteor controllers and MeteorView; focused `MasteryThemeTests`, `LibraryFlowTests`, `MeteorDefenseFlowTests`, `G008FlowTests`, `GameConfigFlowTests`. Part 1 working-tree code reused. No protected path edits.
- Verification: targeted `git diff --check` only. Unity compilation, builder scene regeneration, EditMode/PlayMode, and visual inspection not run in this sandbox. Existing scene assets are stale relative to builder edits. No Docker, commit, push.
- Next: Claude regenerates scenes in licensed Unity, runs EditMode/PlayMode, fixes compile/test/layout issues, checks keyboard/focus/F2/F12 flows. Mark DONE after acceptance.

## R5-UX1 handoff (2026-11-29)

- Source edits: `G003Builder` theme/menu planet/F12 panels/flashcard controls; `UiTheme`, `DevOverlay`, `PlanetMotion`; mastery JSON store and deck weighting; menu resume and Library summary. Tests: `MasteryThemeTests`, `LibraryFlowTests`, `SceneSmokeTests`. D-070 is PROPOSED.
- Verification: `git diff --check` only; Unity editor unavailable due to license, so no compile, EditMode, PlayMode, builder run or visual inspection. Existing generated scenes are stale. No Docker, commit, push or protected-data edits.
- Next: licensed Unity rebuild scenes, run EditMode/PlayMode, resolve failures, inspect navigation/F12/flip/reduced motion and finish technical-label cleanup before marking DONE.

## R4-UX handoff (2026-11-29)

- Scope: Unity `Assets/Editor/G003Builder.cs`, controllers for MainMenu, Library, Preview, PipelineJob, ImportExcel, MeteorDefense, galaxy background and StarField, plus focused EditMode/PlayMode tests. `Assets/Scripts/Content/` belongs to the parallel worker and was not edited here.
- Verification: `git diff --check` clean. Requested Scenes/EditMode/PlayMode headless steps each exited 198 before compilation because the Unity Editor license is unavailable. No pass counts, scene regeneration, or visual inspection. No Docker, build, commit, or push.
- Next: activate Unity Editor license; rerun Scenes, EditMode, PlayMode with Editor closed; address compiler or test failures, then inspect the generated screens and reduced-motion behavior.

## R4-FURI handoff (2026-11-29)

- Scope: `collect data script/japanese_reading.py`, `test_japanese_reading.py`, `content_pack_builder.py`, `requirements-pipeline.txt`, `Dockerfile`, `docs/contracts/content_pack_v1.md`, Unity `Assets/Scripts/Content/{ContentPackModel,ContentPackReader,LearningSession}.cs`, `Assets/Tests/EditMode/ContentPackTests.cs`.
- Verification: requested offline Python suite 243/243 OK; `git diff --check` clean. Unity tests/compilation not run by this worker, as instructed. No Docker, network model download, commit, or push. New readings need fugashi/unidic-lite in the Docker image; missing libraries warn and omit the extension.
- Next: parallel Unity worker runs EditMode suite and reports C# result. Existing unrelated workspace changes remain untouched.

Updated 2026-11-27 (Asia/Saigon) by Claude Code, `main`/`57b6ccb`. Nothing committed or pushed. Pre-existing unrelated tracked edits and untracked files remain. The previous handoff (G-006) is in [history](history/2026-11-27_before_G007_HANDOFF.md). No active write claim.

## G009-R3-RAM: Docker on demand (2026-11-29)

- Measured cold start: NVMe reads Qwen 3 s, SigLIP 13 s; the slowness was host RAM pressure (VM held 6.8 GB as cache; re-read Qwen 117 s). No warm-up was built (D-069).
- Codex built the Unity part from the spec; review fixed two issues: `KnownRunning` is now also set when Docker was already running, and the quit-time stop is synchronous (`docker ps -q` then a detached `docker desktop stop`), because async continuations do not run after quit.
- Verification: scenes rebuilt; EditMode 149/149, PlayMode 73/73; build G009_R3_Win64 OK; Python 239/239; one real 20-word job through compose with RAM sampling (`E:` test folder outside the repo, numbers in STATE).
- Not verified: the in-game auto start/stop and the new button by hand (owner test).

## VC-002 local commit and G009_R2 build (2026-11-28)

- Commits on `feature/unity-g008-baseline` (not pushed): `e9b718c` pipeline (speed, auto-ready, partial pack, image-pipeline-v3.2, freeze manifest), `74aed30` Unity G-009 (scenes ImportExcel/PipelineJob/PackReview, `Scripts/Pipeline/`, tests), then docs (agent docs, CLAUDE.md, G-009 plan, D-068).
- Verification run before the build: Python 239/239; Unity headless EditMode 147/147, PlayMode 71/71; build `Builds/G009_R2_Win64/WordOrbit.exe` succeeded with 0 warnings and 0 errors (178 MB). G009_R1_Win64 untouched.
- Not committed on purpose: README.md, comand.txt, `data/vocabulary/unified_dataset_v1.json`, `docs/contracts/integration_notes.md`, `schedule/`, the two NotoSansJP SDF atlases (runtime churn), `.claude/`, the Kaggle notebook, `game/UXUI/`, the background `.jfif`, `reports/EXCEL_*` and `A004R_OWNER_FOLLOWUP_100/review_gallery.html`.
- Next: owner tests Import Excel → Học ngay in G009_R2_Win64; push only on the owner's go.

## G-009 image-quality v3.2: printed-word penalty (2026-11-28)

- **Finding:** "a picture full of text" does not catch the bias. The useful signal is relative: SigLIP matches `the word "{word}" written in big letters` about as well as, or better than, the selection prompt when an image is mostly the printed word (borrow #5 2.42 vs 2.25, throw #7 -5.69 vs -8.83). A flat text penalty (any weight) did not help on the labelled pools.
- **Change (uncommitted):** `visual_query_policy.py` TEXT_PROMPT / TEXT_MARGIN 1.0 / TEXT_WEIGHT 1.0, POLICY_VERSION `image-pipeline-v3.2`; `image_pipeline_v2.score_item` adds the text prompt as the last matrix row, stores `text_logit`, and subtracts `TEXT_WEIGHT * max(0, text - selection + TEXT_MARGIN)`. New test for the penalty; fakes updated. Python 239/239, kaggle_batch 19/19, freeze manifest updated, image rebuilt.
- **Measurement:** `realtest/ab/ab_embed2.py` + `logits_text.json` (v2 test pools, held-out pools, v3.1 pools). Margin 1 / weight 1 leaves all 70 labelled words unchanged and fixes `throw` on v3.1 (52/20/2/4). Margin 2+ or weight 2+ lost good images (compass, receipt, iron, wash) or rejected them.
- **Limit:** borrow, fragile, quiet, laugh and negotiate have no clearly better candidate; fixing them needs better search queries or more candidates.

## G-009 image-quality v3.1: Qwen query fixes (2026-11-28)

- **Code (uncommitted):** `visual_query_policy.py` POLICY_VERSION `image-pipeline-v3.1`; TYPED_PROMPT: weather counts as CONCRETE, TYPE follows the Meaning (verb meaning → ACTION), object nouns stay CONCRETE, STATE = a person/animal/thing showing the quality (hands only for hand qualities), example `quiet` replaced by `sleepy`, `fast` dropped from the `run` example, rule against borrowing example words. `excel_multimedia_runner.classify_import_word`: any word Qwen cannot classify searches word + meaning (or + "photo"), tag `WORD_PHOTO_FALLBACK` / `MULTIWORD_PHOTO_FALLBACK`, repeated words removed. Freeze manifest hashes and prompt hash updated. Python 238/238, kaggle_batch 19/19.
- **Offline Qwen check (78 words):** failures 3 → 0, finger/hand queries 16 → 3, no `quiet`/`fast` leaks; a first draft turned anchor and whistle into ICON, fixed by the object-noun rule (24-word recheck).
- **Live run** (`realtest/out_v3c/`): 74 ready, 4 without image (busy, forgive, sticky LOW_CONFIDENCE; although CURATE), audio 78/78. Labels (`realtest/ab/v3c_chosen_labels.json`): good 51, ok 21, bad 2 (empty, ancient), none 4. Better than v3 on 14 words (mirror, thunder, dive, throw, tall, laundry, iron, tidy, thirsty, cozy, curious, brave, match, knit), worse on 10, mostly SigLIP picking images with the word printed on them (borrow, quiet, laugh, fragile, negotiate).
- **Timing:** Learn Now 184/271/275/410 s, totals 242/455/650/671 s. Image HTTP cumulative 868 s vs 338 s in v3 for the same workbook; Qwen unchanged. Network-bound, not a code regression.
- **Dashboard:** artifact version 4: v3.1 and v2 toggles; v3 numbers stay in the comparison table (its media removed for the 512-file limit).
- **Next options:** penalise printed-word images more (noise prompt with the word as text), query rules for `empty`/`ancient`/`busy`, CURATE policy.

## G-009 image-quality Phase 2–3: image-pipeline-v3 live re-run (2026-11-28)

- **Code (uncommitted):** `visual_query_policy.py` (POLICY_VERSION `image-pipeline-v3`, noise prompts, `MIN_SELECTION_SCORE = -5.0`, `selection_prompt`, `search_query`, hints, example-copy rejection), `image_scorer.py` (`score_matrix`), `image_pipeline_v2.py` (V12 scoring in `score_item`), `excel_multimedia_runner.py` (`import_hint` passes only `target_sense`; multiword fallback on any QueryGenerationError). Freeze manifest updated. Offline suite 237/237.
- **Why meaning-only hints:** offline on 78 words, adding Japanese/Vietnamese translations doubled Qwen failures (3 → 6) and pushed queries to generic "finger/hand" icons (14 → 23); the meaning alone fixed rent, seal, violin and spring and broke nothing.
- **Live run** (4 workbooks, 78 words incl. 18 held-out, rebuilt image, isolated folder `realtest/out_v3b/`): 69 ready, 9 failed (5 LOW_CONFIDENCE: mirror, throw, tidy, cozy, sticky; 3 QUERY_FAILED: dive, match, knit; 1 CURATE: although). Audio 78/78 EN and JA. All packs valid; job exit 1 only from QUERY_FAILED items.
- **Quality** (agent labels of the chosen image, `realtest/ab/v3b_chosen_labels.json`): good 46, ok 20, bad 3 (thunder, tall, iron), no image 9. v2 on 74 labelled words: 36/24/14/0. Four of the five rejections had no usable candidate; `throw` lost passable icons at −5.14.
- **Timing:** Learn Now 194/263/272/249 s, totals 244/374/378/371 s, slower than v2 (164/207/213 s Learn Now). Mostly network during this run (image HTTP cumulative 478 s vs 179 s, TTS ~6×, DDG 3×, no SSL errors); Qwen inference 219 s vs 169 s (longer prompt, retries). Not a clean speed comparison.
- **Dashboard:** artifact republished (version 2) with a v2/v3 toggle, a quality comparison table and per-card agent labels; v2 data kept.
- **Next:** owner review of the v3 dashboard; options: single-word Qwen fallback, query rules for abstract adjectives, `quiet` leak fix, threshold retune with more labels, CURATE policy.

## G-009 image-quality A/B, Phase 1 (2026-11-28)

- **Scope:** offline and read-only (D-067). Production SigLIP2 hybrid logits for the stored candidates against 14 prompt variants; replay matches the pipeline scores (max diff 1e-5). No pipeline code changed. Scripts, labels and logits live in the isolated test folder (`realtest/ab/`).
- **Labels:** one agent labeller, from contact sheets. g = right meaning and low noise; o = right meaning but noisy (text, collage, watermark, diagram, clutter); b = wrong meaning. Test set: 57 words / 373 candidates. Held-out set: 17 words / 111 candidates from the perf-15 and smoke runs, not used to choose variants.
- **Root causes:** SigLIP scores the Qwen query, not the word, and generic suffixes ("container", "tool", "drink", "package") move the pick. `target_sense` reaches neither Qwen nor SigLIP. There is no minimum score. 13 of 74 words have no good candidate at all (thunder, mirror, tall, iron, match, compass, sticky, curious, brave, ancient, opportunity, receipt, ladder): their query or search is wrong, so scoring cannot fix them.
- **Results** (top-1 good/ok/bad over 74 words): V0 current query 36/24/14. V1 word only 45/20/9. V2 "a photo of {word}" (+sense) 46/17/11. **V12 = V2 − 0.5·max(noise prompts) 49/14/11** (test 37/11/9, held-out 12/3/2), consistent on both sets. V9 (route split with noise 1.0) reached 37 good on the test set but only 9/14 on held-out, so it overfit and was dropped. With V12 a top-1 threshold of −5.0 removes 4 bad and 1 ok with no good lost (closest good at −4.0; margin is thin). Projected V12 + threshold: 49 good, 13 ok, 7 bad, 5 without an image.
- **Next (Phase 2, needs the owner's go):** V12 scoring plus threshold; `target_sense` into the Qwen prompt and the DDG query; cleaner concrete queries (no category suffix); fallback for multiword `QUERY_FAILED`. Then a live re-run of the 3 workbooks and the held-out words, judged with the same labels plus a review of new candidates.

## G-009 real-world test handoff (2026-11-28)

- **Inputs:** `test_01_basic.xlsx` (15), `test_02_daily_life.xlsx` (20), `test_03_mixed.xlsx` (25): concrete, place, person, nature and abstract nouns, verbs, adjectives, a function word, and polysemous words with `target_sense`. All valid with 0 diagnostics; no overlap with `data/vocabulary`, the approved registry or earlier runs. Kept outside the repository with the runs (media licence unclear; not for Git).
- **Runs** (sequential, `docker compose --profile gpu run pipeline-gpu`, rebuilt image, Docker volume cache, read-only timing wrapper only). Host totals 209.8 / 266.7 / 296.6 s (in process 199.9 / 262.9 / 291.4 s; container start and stop 10 / 4 / 5 s). First item 150 / 193 / 198 s; 5 items 164 / 203 / 213 s; 10 items 182 / 221 / 231 s; Learn Now 164 / 207 / 213 s; final pack 207 / 263 / 292 s. Average 14.0 / 13.3 / 11.9 s per word.
- **Wall-clock vs cumulative:** Qwen inference 112 / 169 / 170 s (serial, dominant); downloads 39 / 99 / 54 s wall vs 101 / 179 / 145 s cumulative across 4 workers; SigLIP rank 49 / 55 / 75 s; SigLIP load 4–5 s; Qwen load 13–17 s; TTS 16 / 18 / 25 s wall vs 31 / 34 / 48 s cumulative, all overlapped with Qwen.
- **Resources:** peak container RAM 5.03 / 3.20 / 4.33 GiB; nvidia-smi peak 3485 / 3771 / 3485 MiB; torch max allocated 3.87 GB.
- **Results:** 57/60 images, EN 60/60, JA 60/60 audio; 57 ready, 3 failed; every pack valid; partial pack built in all three runs. test_02 exits 1 (`image:QUERY_FAILED`) after writing all packs, which is existing behaviour. Pipeline semantic warnings are the 9 items with `target_sense`. Dashboard totals were cross-checked against each `execution_report.json`, Content Pack and validation report, and media SHA-256 against the pack assets and the published copies.
- **Dashboard:** a private claude.ai artifact (owner only) with a results view, not a review workflow: no approve or reject controls and no promotion. The workbooks are embedded for download through the artifact `downloads` capability, because the artifact host does not serve `.xlsx`.

## G-009-PERF handoff (2026-11-28)

- **State:** uncommitted on `feature/unity-g008-baseline` / `6ea68f9`. Decisions D-062–D-066. Perf harness and isolated runs live in an isolated folder outside the repository (`perf/`, `out/`, `input/`).
- **3-word runs** (`g009_e2e_novel.xlsx`; in-process seconds): baseline B1–B3 134–144 (bind-mount cache); PERF-OPT-1 O1/O2 103/112; Docker volume V1/V2 64.3/64.9; fetch overlap + background TTS V3/V4 59.4/57.1; gated TTS V5/V6 84.8 (outlier)/53.7; interleaved G1/G2 gated 53.9/53.0 vs U1/U2 ungated 52.7/53.2, so the gate was reverted (D-066).
- **15-word run** (`g009_perf15.xlsx`: 6 nouns, 5 verbs, 4 adjectives, all new): rebuilt image with no code mount, 188.1 s in process (191.9 s with container start). Matched baseline, same image and volume with the `6ea68f9` source mounted: 374.1 s (380.2 s). Milestones (host clock): first item 136.4 s, 5 items plus partial pack 151.0 s, 10 items 168.5 s, 15 items 182.3 s, final ready pack 188.9 s. Baseline item 1/5/10/14 at 145/211/297/360 s, with no partial pack. Stage totals new vs baseline: Qwen infer 110.6/109.7, Qwen load 14.8/13.0, SigLIP score 43.3/158.4, downloads (HTTP, concurrent) 76.5/52.1, TTS 34.5/17.6 (background). Peak container RAM 3.52/3.95 GiB; nvidia-smi peak 3485 MiB; torch max allocated 3.87 GB (Qwen).
- **Quality:** both runs ended with 14 items `needs_review` and `knit` failed with `QUERY_FAILED` (frozen Qwen policy rejected the query twice). The 15-word queries were identical in both runs. EN/JA audio 30/30 valid. The ready pack has 14 ready and 1 failed and is valid; the partial pack has 5 ready and is valid. The same image URL was selected for 9/14 words; differences come from DDG returning different candidate lists between runs (identical lists gave identical picks). `docker_pipeline` exits 1 when any stage fails (existing behaviour), after writing all packs. Weak queries to review: `sticky` (finger touching lips), `whistle` (whistle sound), `borrow` (borrowing money), `ladder` (ladder building).
- **Image:** `docker compose build pipeline` reused the cache (only the COPY layers rebuilt). Source hashes in the image equal the working tree and `freeze_manifest.json`; `promote_reviewed_pack.py --auto` is present. The old image was replaced without a tag; roll back by rebuilding from `6ea68f9`. Compose smoke run (`pipeline-gpu`, no mounts beyond compose): exit 0, 61 s, `content_pack_ready`.
- **Learn Now checks:** the partial pack is built once with `build_pack` (assets copied, content_pack.json written, copy re-validated with SHA-256, directory removed on failure), and `live_status.json` (atomic `os.replace`) points to it only afterwards. On resume the pointer requires re-validation (new fix). Unity accepts only `content_pack_partial/content_pack.json` inside the run directory, not a reparse point; the Library hides partial and superseded packs; asset names are content hashes and the partial pack is never rewritten, so open sessions keep valid files.
- **Tests:** Python 228/228 (new: prefetched equals inline, fetch starts before Qwen closes and SigLIP loads after, background fetch failure marks only its item); kaggle_batch 19/19. Unity source unchanged this round.

## PERF-OPT-1 handoff (2026-11-28)

- DONE in working tree on `feature/unity-g008-baseline` / `6ea68f9`; three owner-approved speed changes and three mocked tests. Changed runtime: `image_scorer.py`, `image_pipeline_v2.py`, `excel_multimedia_runner.py`; tests and frozen hash fixture updated. Offline `collect data script` suite 222/222 passed. Existing unrelated edits preserved. No Docker, model, network, commit or push. Next: owner diff review; real GPU and provider timing unmeasured.

## Update G-009 real Docker verification (2026-11-28)

- **Status:** G-009-R1 real Docker verification done by agent; owner UI/media verification pending. Nothing committed or pushed. Build `game/New Unity Project/Builds/G009_R1_Win64/WordOrbit.exe`: 0 warnings, 0 errors; `G009_Win64` kept.
- **Image/environment:** `docker compose build pipeline` took 4 s: 5 cached layers, only two COPY layers rebuilt, no downloads. Image 9.89 GB (pip layer 6.0 GB: CUDA 3.2 GB, torch 1.2 GB); includes `promote_reviewed_pack.py` and all entry points (`--help` passed). Host i5-10300H 4C/8T, 15.8 GB RAM; Docker VM 8 CPUs/7.7 GB; GTX 1650 4 GB usable in container (torch 2.14 cu130, CUDA available). Free disk: system volume 30 GB, project volume 24 GB, third volume 194 GB. Empty `docker-model-cache/` filled on the first new-image job: SigLIP2 so400m 393 s, Qwen3-1.7B 330 s; 8.1 GB total, reused later.
- **Isolation:** second G009_R1 instance used `-g009JobsRoot`/`-g009OutputRoot` in an isolated folder outside the repository. Owner's G009_Win64 session, job store and `docker-output/` stayed untouched (four runs from 2026-11-25); unrelated containers untouched.
- **Run 1:** `tests/fixtures/b001/excel_valid.xlsx` (apple/cat/rain): valid, 0 diagnostics, Docker validation about 1 s. Unity started `wordorbit-g009-3ba49f839a98` on `pipeline-gpu` and found the run. Three APPROVED_REUSE images, 3 generated EN clips, 3 reused JA clips; no Qwen/DDG/SigLIP work; about 6 s. Reopened Unity reconnected, marked success and removed the container. Pack: 0 ready / 3 needs_review / 0 failed.
- **Run 2:** isolated 3-word workbook from the fixture (lighthouse/灯台, kettle/やかん, violin/バイオリン), absent from registry. Qwen classified and wrote PHOTO queries x3; DDG + SigLIP selected 3 `AUTO_SELECTED_NEEDS_REVIEW` images; 3 EN and 3 JA clips generated. Valid pack: 9 assets, 0 SHA-256 mismatches, 3 needs_review, 1 semantic warning, 10.3 MB run folder.
- **Lifecycle:** closing Unity left run 2's container running; reopening reconnected to the same job/container. A second import attempt created no job/container. Two-step cancel stopped and removed the container, preserving output with 2/3 images. Resume used the same container name and `--resume run-…`, retained both images, completed the third (attempts=2), then succeeded.
- **Unity review:** test Library found `pack-96415fce` v7 and `pack-08f1a9a5` v7, both 0 ready; PackReview loaded 3 images and 6 EN/JA clips. Save & Promote with all items pending ran make-form and `--review` in the real container: `content_pack_reviewed` 0 ready / 3 needs_review. No approval fabricated. Meteor Defense requires 10 eligible items (`MinEligibleItems`); these 3-word packs are not playable even after approval. v47 remains playable.
- **Promotion mechanics:** isolated copy of v46 with the owner's G-004-R1 form produced 15 ready, IDs/statuses/media hashes identical to v47. One rejected and one pending produced 13 ready / 1 failed / 1 needs_review. Approval lacking four passes, tampered media hash, tampered manifest and existing output all failed (exit 1); existing output unchanged. Original v46/v47 untouched.
- **Fixes/tests:** `PipelineServices.OutputRoot` had been ignored for OUTPUT_DIR; `ComposeUsesOverriddenOutputRootForAllCalls` covers it. G-008 `RapidKillsKeepOnePendingWordInTheSelectedLanguage` was timing-flaky under load: D-048 allows a stale word to be played or dropped; test now accepts either via read-only `SpeechReplaced`/`SpeechDropped`. G008FlowTests 7/7 on three runs. EditMode 145/145; PlayMode 69/69. Earlier Python 219/219 and 19/19 unchanged.
- **Next:** owner UI/media check. D-021 freezes `image_pipeline_v2`; candidate changes need owner approval: skip Qwen/SigLIP reload on resume after classification; parallel DDG search/download per item. Models already stay loaded across items within a job.

| Run 2 stage (log timestamps) | Approximate time |
|---|---:|
| Container start to import | 10 s |
| Qwen load | 23 s |
| Qwen classification + queries, 3 items | 30 s |
| SigLIP load + first search/download/score | 53 s |
| Each next item | 18–23 s |
| EN + JA TTS, 3 items | 3 s |
| Pack + gallery | 2 s |

About 200 s for 3 new words without cancel; resume reloaded Qwen (23 s) and SigLIP, about 1 min fixed overhead per job.

## Update G-009 implemented (2026-11-28)

- **Architecture:** Unity calls existing Docker Compose CLI via `System.Diagnostics.Process` (`SystemProcessRunner`, async stdout/stderr, timeout kills process, Windows argument quoting `QuoteWindowsArg`, no shell string). No server, no database, no new package. Compose, Dockerfile and Python unchanged.
- **Job lifecycle:** starting -> running -> succeeded | failed (log tail kept) | cancelled (stop + rm, output kept) | interrupted (container gone, no execution_report). Failed/cancelled/interrupted can resume with existing `--resume`. Closing Unity does not stop detached container; reopening reconnects through `job.json`. Run folders are never deleted.
- **Review flow:** only `needs_review` items with technical pass in packs under `docker-output`. Per item four dimensions (nghĩa, ảnh phù hợp, chất lượng ảnh, phát âm) pending/pass/fail, decision approved (only when all four pass) / rejected / pending, note. Unity fills form made by `promote_reviewed_pack.py` and never edits IDs or hashes; promotion stays in that tool; new folder created, never overwritten; Library rescans and selects new pack. Only ready items are playable.
- **Files:** `game/New Unity Project/Assets/Scripts/Pipeline/`: `ProcessRunner.cs` (`IProcessRunner`, `SystemProcessRunner`), `DockerBridge.cs` (`CheckEnvironment`, `Validate`, `StartJob`, `Inspect`, `Logs`, `Stop`, `Remove`, `MakeForm`, `Promote`; guards: container `^wordorbit-g009-[0-9a-f]{12}$`, run dir `run-<uuid>`, safe folder names, `.xlsx` only), `JsonText.cs` (writer for StrictJson tree), `ImportJob.cs`, `JobStore.cs` (`persistentDataPath/Jobs`, atomic save, corrupt files skipped, one active job), `JobMonitor.cs` (`Refresh`, `DetectRun` by `normalized_payload_sha256`, `Cancel`, `Resume` with `--resume`), `RunProgress.cs` (stage and real counts from run manifests, no percentages), `ReviewForm.cs`, `PipelineServices.cs` (injection points for tests), `WindowsFileDialog.cs` (`comdlg32 GetOpenFileNameW`), `ImportExcelController.cs` (S03), `PipelineJobController.cs` (S04), `PackReviewController.cs`. Scenes: `ImportExcel`, `PipelineJob`, `PackReview` generated by `Assets/Editor/G003Builder.cs`. Library: Import Excel button enabled only when `compose.yaml`, Docker and image `multimedia-project-1:local` present, otherwise disabled with reason; active-job button; "Duyệt & promote" for docker-output packs with needs_review items; log line `G009_ENV ok=… reason=…`.
- **Tests:** EditMode 138/138 (123 existing + 15 G-009 in `G009PipelineTests.cs`, `G009JobTests.cs`). PlayMode 68/68 (62 existing + 6 G-009 in `G009FlowTests.cs`; review test timing defect fixed: wait one frame after scene load). Python `collect data script` 219/219, `kaggle_batch` 19/19. All Docker/process calls mocked with fake runner. Review PlayMode test uses temporary copy of private v46/v47 packs, ignored when absent.
- **Build:** `game/New Unity Project/Builds/G009_Win64/WordOrbit.exe`, 0 warnings, 0 errors; `G008_Win64` and earlier kept. Build smoke: MainMenu, VocabularyLibrary, ImportExcel, PipelineJob, PackReview, GameSetup, MeteorDefense each loaded and ran (`G003_PERF` line) with 0 exceptions; with Docker Desktop stopped Library logged `G009_ENV ok=False reason=Docker Desktop chưa chạy.`. Scene rebuild regenerated existing scenes and two NotoSansJP SDF atlases.
- **Limitations:** no real Docker run yet (Docker Desktop was stopped; image may predate `promote_reviewed_pack.py` requiring `docker compose build pipeline`); progress is stage + counts, no percentage; one active job at a time; Windows only file dialog; review UI layout not owner-checked.
- **Next:** owner manual UI check; owner-authorized small real Docker run. G-010 not started. Nothing committed or pushed.
- **Proposed real Docker run (needs owner authorization; live inference, network media and a first model download):** 1) start Docker Desktop; 2) `docker compose build pipeline` so the image contains `promote_reviewed_pack.py`; 3) `docker-model-cache/` is empty, so the first run downloads Qwen3-1.7B and SigLIP2 (several GB); 4) in `Builds/G009_Win64/WordOrbit.exe`: Library → Import Excel → choose `tests/fixtures/b001/excel_valid.xlsx` (smallest valid workbook) → check preview → Xử lý bằng Docker; 5) on S04 confirm the stages, then close and reopen the game once to check reconnect; 6) after success: Duyệt & promote → review every item honestly → Lưu & tạo pack đã duyệt → the new `content_pack_reviewed` appears in Library → play EN and JA. Expected evidence: `docker-output/run-<UUID>/` with `execution_report.json`, a review form and `content_pack_reviewed/promotion_report.json`. Earlier runs and v46/v47 are not touched.

## Update G-009 paused (2026-11-28)

Plan approved. G-009.0 precheck findings: Docker Desktop was not running (`docker info` failed), so the image could not be checked. The image copies `collect data script/` at build time, so an image built before `promote_reviewed_pack.py` existed lacks it; promotion needs `docker compose build pipeline` first. Runner stage artifacts in `run-<UUID>/`: `import_manifest.json`, `processing_manifest.json`, `image_selection_manifest.json`, `audio_manifest.json`, `quality_report.json`, `content_pack*/`, `execution_report.json`, `final_review_gallery.html`. Library already has a disabled `ImportExcel` button (`G003Builder.BuildLibrary`). Review is planned as its own PackReview scene reusing `PackMediaLoader`, because the Preview right panel has no room. `StrictJson` only parses, so a small writer is needed for the form. **Paused by the owner before any G-009 code** (owner is setting up multi-agent tooling). No G-009 code, tests or builds. Next: resume with G-009.1 when the owner says so.

## Update G-009 preparation (2026-11-28)

Plan only: [G-009 plan](../game/G009_IMPLEMENTATION_PLAN_v0.1.md). Read-only inputs: the GDD/user-flow/UX S03–S04 rows, `docker_pipeline.py`, `excel_multimedia_runner.py`, `excel_vocabulary_importer.py`, `promote_reviewed_pack.py`, `compose.yaml` and `VocabularyLibraryController.SearchRoots`. The owner chose D-055/D-056/D-057. The Kaggle notebook check and the VC-001 follow-ups are in D-058. Next: plan approval, then G-009.0. No code, tests, builds or Docker runs were done.

## Update VC-001 push (2026-11-28)

**VC-001 PUSHED (2026-11-28):** `origin/feature/unity-g008-baseline` = local HEAD `8cefee7` (verified with `git ls-remote`), plus this docs-sync commit. Not merged into `main` (still `57b6ccb`); no force-push, no history rewrite. Commits: `2429b13` ignore/attributes, `c4aa296` Unity project (303), `58e7bc8` tests (41), `0c12d8b` docs, `738c402` promotion tool, `8cefee7` background move + mockup. `origin` is the **public** repository `knight3007/MULTIMEDIA---PROJECT-1`. Not committed: the downloaded background `.jfif` (licence unknown), the Kaggle notebook, `.claude/`, `reports/**`, `game/UXUI/`, `unified_dataset_v1.json`, README, comand.txt, `schedule/`, `docs/contracts/integration_notes.md`. Pre-push audit of `origin/main..HEAD` (390 files): no credentials or tokens, no Content Pack media, reports, `game/UXUI/`, builds, Library or player history; largest blob 6.9 MB (`NotoSans-Regular SDF.asset`), no LFS (0 LFS files); 346 Unity files tracked, every Assets file has a `.meta`, 8 scenes, Packages and ProjectSettings present; `git fsck` clean. `C:/Users/dotha/...` paths appear in docs, but the same username was already public in 4 files on `origin/main`. Only `test_promote_reviewed_pack.py` was run (10/10 OK); Unity suites were not rerun (unchanged).

## Update VC-001 version-control checkpoint (2026-11-27)

**Committed locally after owner approval, not pushed.** Branch `feature/unity-g008-baseline`: `2429b13` (ignore/attributes), `c4aa296` (project, 303 files), `58e7bc8` (tests, 41 files), then the docs commit. Staged by explicit paths only; the Unity project has no untracked files left. Optional commits 5–6 and excluded files remain in the working tree.
- **Report:** [version-control audit](VERSION_CONTROL_AUDIT_G008.md).
- **Added:** `game/New Unity Project/.gitattributes` (LF for Unity YAML, `unityyamlmerge`, SDF atlases `-diff`, fonts/png/ogg `binary`; verified with `git check-attr`). `Tools/headless.ps1` reads `UNITY_EDITOR_EXE` first.
- **Findings:**
  - 346 candidate files, 0 missing or orphan `.meta`.
  - Registry-only packages.
  - Unity Services off. No secrets.
  - Licenses: CC0 and OFL included.
  - The v47/v46 Content Packs stay outside Git. PlayMode tests skip without them.
- **Open:**
  - The owner approves the commit plan.
  - The owner reviews the modified `data/vocabulary/unified_dataset_v1.json` and the Kaggle notebook before any broad commit.
  - The owner keeps a private archive of the v46/v47 packs.

## Update G-008 finalization (same day)

**Status:** IMPLEMENTED, OWNER_VERIFICATION_REQUIRED. Build `Builds/G008_Win64/WordOrbit.exe` (0 warnings, 0 errors); EditMode 123/123, PlayMode 62/62 (headless, `Tools/headless.ps1`).

**Checked against plan and spec:**
- Waves 3 × 10: gate, 3 s pause, ×1.1 fall speed, ×0.95 spawn interval, long-word allowance first.
- Score `round(100 × mult × (1 + min(0.1 × combo, 0.5)))`, once per destroyed meteor. Combo is reset by a wrong Enter or a breach.
- Results separate word accuracy, typing accuracy and coverage.
- Review uses the VocabularyPreview filter with the same pack and language.
- History is local JSONL.

**Deviations from the spec:** all are owner-approved (D-052): one-slot speech instead of interrupt, typos ignored for combo, typo words included in review.

**Speech policy as implemented and observed:**
- The current word is never interrupted. While it plays, the newest request replaces any waiting one (counted as `speechReplaced`).
- When the current word ends, the waiting word plays if it was requested at most 1.5 s ago in scaled time; otherwise it is dropped (`speechDropped`). Pause does not age it. The final word may finish under Results.
- PlayMode: 3 kills in one frame give 1 playing, 1 replaced, then the newest plays.
- Dev runs at time scale ×5 show `speechDropped` 1–10, because 1.5 scaled seconds is only 0.3 s real at ×5. Normal play is ×1.

**Coverage:**
- Results, logs and history now record usable items, unique encountered, unique answered correctly, and review count.
- Coverage = encountered / usable. With 40 usable items and 30 spawns the maximum is 75% (EditMode test), and Results notes that the pack is larger than the session.

**Deferral:** PlayMode `DeferredSpawnsKeepEveryWordAndBalance` uses slow meteors with 5 lanes. It produced 15 genuine `Requeue`s and still showed all 15 words exactly twice, with no duplicate on screen.

**History isolation:**
- `LearningHistory.Target(override, devBot)`: dev-bot runs write nothing.
- The PlayMode `SetUpFixture` redirects history to a temp folder.
- After the R3/G008 bot runs, no history folder exists under the player's LocalLow path.

**Perf:** Comparable runs, `Logs/g008_perf/`. Workload A (no kills, Normal, seed 60, up to 3 meteors in every build), avg/p95 ms uncapped: 1920 R1 3.61/6.28, R2 2.89/4.26, G008 2.76/4.16; 1366 R1 1.95/2.50, R2 1.99/3.15, G008 2.55/4.74; 1280 R1 1.81/2.51, R2 1.98/3.00, G008 2.05/4.02. With vsync at 1920 all three run at about 7.0 ms (143 FPS). Workload B (bot answers every 2 s, 1 meteor on screen), repeated twice: R2 2.96–3.14, G008 3.01–3.10, equal (a first single G008 run of 3.92 was noise). Spikes over 33 ms (1–11 per 25 s, max 66 ms) come in clusters with no speech or answer event nearby, and also happen in R1 and R2 (max 42–78 ms), so they are not attributed to G-008. Limits: one run per cell, except repeated B (run-to-run noise about ±0.7 ms); R1 bot submits whole words (no per-character typing); R1 and R2 do not log spike counts; the windowed runs shared the desktop with other apps; Expert lane capacity was not part of the comparison.

**Breach feedback (owner request):** `MeteorDefenseController.DamageFeedback`: a red overlay (first canvas child, so it sits below the HUD, peak alpha 0.26 fading over 0.4 s) plus a 0.25 s camera shake (amplitude 0.12, decaying). Reduced motion: alpha 0.14, no shake. The camera is restored afterwards. Test `BreachFlashesRedAndShakesBrieflyThenRestores`.

**Git tracking:**
- Only `game/.gitkeep` is tracked. `game/New Unity Project/` (345 versionable files: Assets 311 including .meta, ProjectSettings 24, Packages 2, Tools 1, ContentPackFixtures 5, ASSET_SOURCES.md, .gitignore) and `game/UXUI/` (234 MB of owner source packs; root rules ignore its 1,104 PNG/OGG) are untracked.
- The project `.gitignore` already excludes Library/Temp/Logs/UserSettings/Builds/Screenshots/AgentScripts and IDE files. Settings: Force Text serialization and Visible Meta Files. git-lfs 3.7.1 is installed.
- **Proposal (owner decision, nothing staged):**
  1. Commit `game/New Unity Project/` as it would be staged now, with .meta files.
  2. Add `.gitattributes` with Git LFS for `*.ttf *.otf *.png *.ogg *.mp3` (about 11 MB of fonts) and `*.unity *.prefab *.asset merge=unityyamlmerge`.
  3. Keep `Builds/` out of git and archive the owner-review exes elsewhere.
  4. Keep `game/UXUI/` out of git (or track only its original ZIPs via LFS), since the used assets are copied into `Assets/` with `ASSET_SOURCES.md`.
  5. Commit in slices (docs/agent, Unity project, tests) on a feature branch.

**Owner verification open:** play G008_Win64, judging wave pacing, combo and score feel, speech and SFX by ear, native JA IME, Results/Review readability, and that the history file appears under `%USERPROFILE%/AppData/LocalLow/MultimediaProject1/Word Orbit G-003 Prototype/LearningHistory/`.

## Update G-007-R3 + G-008 implementation (same day)

**G-008 implemented after owner approval.**
- `GameConfig`: wave and score parameters, `PointsFor`, `FallSeconds(term, wave)`, `SpawnInterval`.
- `MeteorDefenseSession`: waves gate `CanSpawn`, adds combo, max combo, typos, hits, per-item `ItemRecord`, `ActiveSeconds`.
- Controller: wave banner and HUD, one-slot `SpeechSlot` with a per-session clip cache, new SFX, full results, the Review button, and `LearningHistory` JSONL.
- `VocabularyPreviewController.ReviewItemIds`, `SceneNav.SetBack`.
- New tests: `G008SessionTests`, `G008AudioHistoryTests`, `G008FlowTests`. The PlayMode `SetUpFixture` redirects history to a temp folder.

**G-007-R3.** The owner reported missing words.
- Reproduced on G007_R2 and fixed in `VocabularyDeck` (D-051, deck cycles).
- Runtime evidence:
  - R2: `Logs/g007_r3/r2/`, counts 0–3, and JA Easy missed `backpack`.
  - R3: `Logs/g007_r3/r3/`, 15/15 words ×2 in each of the 5 sessions.
  - No deferral happened at runtime. Deferral coverage is proven by the EditMode simulation.

**Build and housekeeping.**
- `Builds/G007_R3_Win64` contains R2 + deck fix + G-008 (owner choice; the Unity project is untracked, so it can't be split). R2 is kept.
- Dev-bot runs skip history. The 4 bot lines were deleted from `%USERPROFILE%/AppData/LocalLow/MultimediaProject1/Word Orbit G-003 Prototype/LearningHistory/`.

**Open:** G-008 perf matrix (plan §10), G-008 spec notes, owner playtest of R3.

## Update G-008 planning (same day)

Plan only, no code/scene/build change: [G-008 plan](../game/G008_IMPLEMENTATION_PLAN_v0.1.md). Findings: `MeteorDefenseSession` already guards score-once and aborted meteors but gives flat 100 points (no multiplier/combo/waves); `VocabularyDeck` already refills 10 distinct items per wave; `PlaySpeech` interrupts older speech and reloads the clip on every answer (candidate cause of 35–63 ms spikes, unverified); only `sfx_laser1`/`sfx_zap` are imported, Kenney Bonus also has `sfx_twoTone`, `sfx_shieldDown`, `sfx_lose`, no music. R1 vs R2 perf numbers are not comparable (maxMeteorViews 3 vs 1); plan §10 defines fixed workloads. Next: owner answers O1–O6 and authorizes G-008.

## Update G-007-R2 (same day)

Character-based combat (D-044): `TypingCombat` (pure logic, NFC units, high-water-mark hits, separators free, error only on new wrong input) wired in `MeteorDefenseController.Evaluate`; one `Resolve` path for auto-complete and Enter; IME gate via `Input.compositionString` + pending evaluation; ship aims (540°/s, ±75°); pooled beams cancelled if the target leaves; damage bar and shake in `MeteorView`. Dev bot types unit by unit (`-g007TypeGap`, `-g007TabDemo`). Owner report fixed: long Fill labels near the edge are clamped by `SpawnLayout.ClampX` (D-045); console mode line made one line with autosize. Editor was closed, so `game/New Unity Project/Tools/headless.ps1 -Step Scenes|EditMode|PlayMode|Build` ran on the real project: EditMode 101/101, PlayMode 55/55, build `Builds/G007_R2_Win64` 0/0. Perf uncapped (Expert Fill, rapid bot): 1920 3.41 ms avg / p95 5.89, 1366 2.00, 1280 1.78, ~120 MB (R1: 3.16–3.20 / 1.62 / 1.49). Videos skipped at owner request. Next: owner tests R2 and reports; G-008 not started.

## Update G-007-R1 (same day)

Owner decided image hints are not needed in gameplay (D-043, CONFIRMED). Removed `HintMode.TextAndImage` / `ImageOnly`, picture preloading and sprites from `MeteorDefenseController`/`MeteorView`, the image preview from `GameSetupController` and the builder, the image branches of `GameCompatibility`, and the `nearRow` parameter of `LaneChooser`. Tests replaced: image-hint PlayMode test → text-hint test (meaning always, first unit only in Nghĩa + chữ đầu, no Picture objects); compatibility test → missing image does not affect gameplay. Verified in the live Editor (no longer blocked): EditMode 87/87, PlayMode 46/46; build `Builds/G007_R1_Win64/WordOrbit.exe` 0 warnings / 0 errors; captures `Screenshots/g007_r1/` (setup EN/JA, Normal JA Fill, Expert EN No Hint, safe spawn 1280×720, Easy JA Fill victory 30/30 HP 5/5). The G-007 gallery is marked partly superseded. The "Environment note" below is resolved: scene rebuilds now end by opening a saved scene so no modal appears.

## Status

**G-007 IMPLEMENTED, OWNER_VERIFICATION_REQUIRED.** The owner authorised G-007 while working remotely; this is not acceptance of G-006, whose manual checks stay open. G-008 not started. No AI pipeline, Docker, Excel importer, contract, Content Pack, source asset or background change.

## Player flow

Main Menu → Vocabulary Library (pack + language) → **GameSetup** (new) → MeteorDefense. Back from GameSetup returns to the Library; Back after a finished game returns to GameSetup; Replay keeps the configuration (`GameConfig.Selected`, in memory only).

GameSetup shows the pack, language, usable-word count with exclusions and reasons, four option rows (Difficulty, Hint, Answer, Targeting), a one-line explanation per option, a live preview of a real question (image, clue, pattern, expected input) and Start. Start is disabled with a reason when the choice cannot produce at least 10 answerable questions, when no pack is selected, or for developer fixtures.

## What was built (all under `game/New Unity Project/Assets/`)

- `Scripts/Game/GameConfig.cs`: single configuration source. Enums `Difficulty`, `HintMode`, `AnswerMode`, `TargetingMode`; `WithDifficulty` applies the spec §5 table (D-038). Score multiplier stored for G-008, not applied.
- `Scripts/Game/BlankPuzzle.cs`: Fill-in-the-Blank per spec §3 (D-039).
- `Scripts/Game/GameCompatibility.cs`: configuration-specific eligibility on top of pack readiness (D-040).
- `Scripts/Game/TargetSelector.cs`: `Resolve(..., TargetingMode, typing)` and `TabAllowed` (D-041).
- `Scripts/Game/SpawnLayout.cs`: safe spawn below the HUD (D-042).
- `Scripts/Game/GameSetupController.cs` (new screen), `GameEntry.cs` (`SetupScene`, compatibility in the start gate, `GameLabels`).
- `Scripts/Game/MeteorView.cs`: optional picture (aspect kept, fixed height), clue with first-unit hint, puzzle display, `StackTop`.
- `Scripts/Game/MeteorDefenseController.cs`: uses `GameConfig.Selected`; preloads pictures before play for image modes (failed images exclude the item, logged `G007_MEDIA`); per-meteor puzzle seeded from session seed + spawn number; spawn below HUD with a 0.25 s fade-in; targeting modes; two-line header with the configuration; mode-specific help text; Image Only toasts never reveal the meaning; releases picture textures on exit.
- `Scripts/Game/LaneChooser.cs`: optional `nearRow` so tall image stacks keep labels apart.
- `Scripts/Library/VocabularyLibraryController.cs`: Play goes to GameSetup.
- `Scripts/Dev/MeteorDefenseDevBot.cs`: answers puzzles, presses Tab in Manual. `Scripts/Dev/DevCommandLine.cs`: perf log adds `maxMeteorViews`.
- `Editor/G003Builder.cs`: GameSetup scene, two-line MeteorDefense header, help label wired; `Editor/BatchBuild.cs`: headless `RebuildScenes` and `Windows` build entry points.
- Tests: `Tests/EditMode/G007LogicTests.cs` (presets, puzzles, compatibility, targeting, safe spawn); `Tests/PlayMode/GameConfigFlowTests.cs` (setup flow, fixture block, Fill mode + Tab stability, image association and aspect, Manual/Auto, Expert limits + safe spawn, rapid answers audio, full v47 matrix); `MeteorDefenseFlowTests` and `SceneSmokeTests` updated for the new step.

## Verification actually run

- EditMode **87/87**, PlayMode **46/46** (Unity 6000.6.10f1 batchmode on a temporary copy of the project, see below). PlayMode tests force a 16:9 camera aspect because headless runs default to 4:3.
- v47 matrix (both languages × 4 hints × 2 answer modes × 4 difficulties × 3 targeting): every configuration has 15/15 usable words; every usable word's puzzle is solvable. No shared images, no shared clues in v47.
- Build `game/New Unity Project/Builds/G007_Win64/WordOrbit.exe`: Windows x64 Development, 0 warnings, 0 errors. G006_Win64 and older builds kept.
- Standalone bot runs: Easy victory 30/30 correct, 1 deliberate wrong, HP 5/5, score 3000; Expert Game Over (2 missed, HP 0); four 28 s videos with 4–6 correct answers each and matching speech loads; Manual run with Tab acquisition.
- Performance, final build (GTX 1650, i5-10300H): see table in STATE/TASKS; Expert with images peaks at 3 meteors on screen.
- Evidence: `game/New Unity Project/Screenshots/g007/` (19 PNG, 4 MP4, `index.html` gallery). Logs and test XML in `game/New Unity Project/Logs/g007/`.
- Protected data unchanged: v47 `content_pack.json` a1b713c4, v46 b64819fd, background b33cc978, `game/UXUI/` last write 2026-11-26.

## Environment note (important for the next session)

The interactive Unity Editor (pid 10036) was left blocked on a modal "Scene(s) Have Been Modified" dialog after the first scene rebuild; the agent could not click it (computer-use was not approved) and closing the Editor was refused by the safety classifier. All later work ran headless on a temporary copy (`game/.batch_copy/`, deleted afterwards). The final generated scenes were copied back into `Assets/Scenes/`. **When the owner returns: choose "Don't Save" in that dialog** (saving would write the Editor's older in-memory scene over the new one); if in doubt, run `MP1.EditorTools.G003Builder.BuildAll()` again.

## Findings for G-008 / owner

- Expert's cap of 5 is rarely reached: label-overlap avoidance with tall image stacks keeps 2–3 meteors on screen at 16:9.
- Single frame spikes of 35–63 ms in stress runs (p95 stays ≤ 5.4 ms uncapped); likely clip or glyph loading. Not optimised.
- Image Only cannot judge whether an image fits an abstract word; v47 images all passed owner image_relevance review, so none were excluded. Owner content review decides.
- Newest pronunciation interrupts the older one (G-006 behaviour); rapid-answer test confirms the newest word is the one playing. Final audio queue policy is G-008.
- Videos have no audio (frame capture only).

## Open owner checks

Japanese IME in the build; pronunciation by ear; responsiveness and difficulty balance; visual approval of GameSetup and gameplay; outstanding G-003/G-004/G-006 manual checks; lecturer acceptance of a desktop submission.

## Next

Owner reviews the gallery and plays G007_Win64. G-008 (waves, combo/score multiplier, results/learning history, audio policy) starts only on owner instruction.
