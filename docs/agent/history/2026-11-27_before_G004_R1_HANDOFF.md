# Latest handoff — G-002.9 interactive UI mockup

Updated 2026-11-27 (Asia/Saigon) by Claude Code, `main`/`57b6ccb09d25945eb4301f41af2342eb37ea2bda`. Pre-existing unrelated tracked edits and untracked files remain. The previous handoff (gameplay mechanics spec, SKILL-ZIP-001) is in [history](history/2026-11-27_before_G002_9_HANDOFF.md). No active write claim, commit or push.

## G-004 checkpoint (2026-11-27): IMPLEMENTED, OWNER_VERIFICATION_REQUIRED

Owner approved the G-003-R1 visuals (480-star background, Back buttons) before G-004. That approval does not cover the open G-003 manual checks (Japanese IME in the build, audio by ear, real-keyboard laser visuals); they stay pending.

**G-004.1 contract recovery.** Supported: Content Pack contract v1 (`docs/contracts/content_pack_v1.md`) including the private dual-language extension. Manifest file: `content_pack.json` (pipeline) or `content_pack_*.json` (contract fixture), with `assets/` beside it. Runtime mapping: Pack(contract_version, pack_id, pack_version, import_id, test_only, items, extensions.language_modes) and Item(item_id, source_row, english, japanese, vietnamese, target_sense, status, review_status, quality + evidence, technical_integrity, distribution, image, audio, audio_english, audio_japanese, errors). Modes: `ENGLISH_TO_VIETNAMESE` = english + vietnamese + audio_english; `JAPANESE_TO_VIETNAMESE` = japanese + vietnamese + audio_japanese (legacy `audio` is its exact alias). All 21 discovered real manifests conform (no unknown fields, safe `assets/<sha256>.<ext>` paths, files present). **No real pack has a `ready` item**, so every real pack has 0 gameplay-eligible items. Only `tests/fixtures/b001/content_pack_states.json` (test_only, simulated approvals) has 1 ready item, which is JA-VI eligible and EN-VI ineligible (legacy pack, no `audio_english`). No contract incompatibility found.

**Implementation** (`game/New Unity Project/Assets/Scripts/`):
- `Content/StrictJson.cs`: small strict parser (duplicate keys, null vs missing, trailing data). JsonUtility cannot express the contract; no new dependency.
- `Content/ContentPackReader.cs`: states Valid / MissingManifest / Malformed / UnsupportedVersion / Invalid. Rejects unknown core fields, wrong types, bad UUIDv4 ids, duplicate item ids, empty pack, unsafe or mismatched asset references, `audio` not equal to `audio_japanese`, wrong `language_modes` mapping.
- `Content/PackEligibility.cs`: counts per stored status (pending, processing, needs_review, ready, failed) plus ready-but-unplayable, missing media files, EN-VI and JA-VI eligible. Eligible = status ready AND contract ready prerequisites re-checked (both assets, technical pass, 4 quality passes with hash-matching evidence, review approved with content_review evidence, no errors) AND image + that mode's audio verified by size, magic bytes and SHA-256. Never promotes or rewrites status; never substitutes EN/JA audio.
- `Content/MediaSafety.cs`: only `assets/<sha256>.png|jpg|mp3|wav` with matching MIME; rejects absolute, drive, UNC, file/http, `..`, backslash, query, percent-encoding; refuses reparse points (symlink/junction) on `assets/` and files.
- `Content/PackMediaLoader.cs`: on-demand image/audio load with re-verification; callers destroy replaced textures/clips. No preloading, no cache (not needed at measured sizes).
- `Content/PackDiscovery.cs`: discovery convention (new, D-032): scan roots for `content_pack*.json` (depth 6, skips assets/Library/Builds, never follows links) plus a typed path (folder with one manifest, or the manifest file). Roots: `%USERPROFILE%/AppData/LocalLow/MultimediaProject1/Word Orbit G-003 Prototype/ContentPacks`, `-contentPackRoot`, `game/New Unity Project/ContentPackFixtures/`, and, when run inside the repo, `reports/`, `docker-output/`, `tests/fixtures/b001/`.
- `Content/LearningSession.cs`: shared dataset for G-005/G-006 (selected pack report, mode, `EligibleItems` with item id, text, meaning, shared image, mode audio). Review previews live in `PreviewOnlyItems` and never enter `EligibleItems`.
- `Library/VocabularyLibraryController.cs` (scene VocabularyLibrary, Main Menu "Thư viện từ vựng" now enabled): background scan, list with real counts and state, selected marker, detail counts, mode buttons with eligible counts (disabled at 0), review-preview button, path field + Mở pack, Quét lại, Import Excel shown as planned/unavailable, Back to Main Menu.
- `Library/VocabularyPreviewController.cs` (scene VocabularyPreview, owner verification, not Flashcard): text, meaning, image, mode audio, prev/next (buttons and arrow keys), eligibility tag, mode switch, Back to Library.
- `Editor/G003Builder.cs` builds both new scenes; `ContentPackFixtures/` (outside Assets) holds owner-visible error packs: invalid_json, unsupported_v2, empty_items, missing_media (regenerate from the b001 fixture with the script described in its README).

**Verification actually run:** EditMode 47/47 (new: StrictJson, reader states and structure, 10 unsafe paths, MIME/hash, eligibility counts, missing/corrupt media, ready invariant, legacy JA-only, spaces + Unicode root, language-specific audio, magic bytes, junction rejection via `mklink /J`, discovery, session separation, real b001 fixture and real v46 pack read-only). PlayMode 18/18 (new: menu to library, real counts for v46, error states, JA preview image + audio + shared dataset + Back to Library, review preview marking and language switch; Back/overlap and scene smoke now include the new scenes). Console errors 0. Build `game/New Unity Project/Builds/G004_Win64/WordOrbit.exe` (177,501,366 bytes, 0 errors, 0 warnings); `Builds/G003_Win64` and `Builds/G003_R1_Win64` preserved.

**Standalone evidence** (`Screenshots/g004/`, logs `Logs/g004/`): mainmenu, library_v46, preview_EN_review_v46, preview_JA_eligible_b001 at 1920x1080, 1366x768 and 1280x720; library_select_b001, library_v301, preview_JA_review_v46, library_{invalid_json, unsupported_v2, empty_items, missing_media} at 1920x1080. Measured in the build: scan + parse + evaluate of 21 manifests 563-868 ms (16 runs, avg 646 ms, background thread); per pack 0.4-65 ms; image load 683x1024 JPEG 7.7-9.8 ms; audio load + play EN 22.5-23.6 ms, JA 23.2-30 ms (isPlaying=True).

**Open:** owner checks of the library and previews; D-032 (discovery roots and the review-only preview of non-ready items) needs confirmation; no real pack has reviewed `ready` items, so gameplay features will have no real vocabulary until a pack is reviewed and promoted through the pipeline (outside Unity). Next recommended task: owner review of G-004, then G-005 (Flashcard) on `LearningSession`. Do not start G-005 without instruction. No commit/push.

## G-003-R1 checkpoint (2026-11-27): DONE, OWNER_VISUAL_REVIEW_REQUIRED

The owner launched and tested the G-003 build and asked for (1) a visible Back button on screens and (2) larger background objects with many more stars. Both are now persistent UX requirements (D-031). No other G-003 acceptance item is claimed as owner-verified (Japanese IME, audio listening and laser visuals remain unconfirmed).

Changes (project `game/New Unity Project/`):
- `Assets/Scripts/UI/SceneNav.cs`: `backScene` field (default MainMenu) and public `GoBack()`; Esc calls the same method and is still ignored during an IME composition.
- `Assets/Editor/G003Builder.cs`: `BackButton()` adds "←  Quay lại" (Kenney buttonBlue, Noto Sans JP Medium, 220x56 at top-left 28,-16, persistent onClick to `SceneNav.GoBack`) to TypographyInput, GameplaySandbox and MediaProbe; Typography panels moved down 26 px and sandbox HP group moved right so nothing overlaps. MainMenu is the root and has no Back. No Settings screen exists yet. No arrow icon exists in `game/UXUI/`, so the arrow is the Noto glyph.
- `Assets/Scripts/Core/StarLayer.cs` (new) and `Assets/Scripts/Background/GalaxyBackground.cs`: Inspector-editable per-layer ranges. Before: 160 stars, every band size 0.025-0.075, opacity 0.25-0.7, fall 0.04-0.28, twinkle 0.6-2, sparkles 0.16-0.22. After: 480 stars; Far 50% size 0.036-0.052, opacity 0.22-0.40, fall 0.03-0.07, twinkle 0.4-1.1, depth 0.15-0.35; Mid 32% size 0.065-0.105, opacity 0.38-0.66, fall 0.09-0.16, twinkle 0.7-1.6, depth 0.45-0.70; Near 18% size 0.12-0.19, opacity 0.58-0.92, fall 0.18-0.32, twinkle 1.0-2.4, depth 0.80-1.00; sparkles 0.24-0.32, never in the far band. Same rendering approach (one SpriteRenderer per star, no per-frame allocation). Dev switch `-g003Stars N` for perf comparison.
- `Assets/Scripts/Dev/DevCommandLine.cs`: `-g003NoVsync` for uncapped perf; obsolete `FindObjectsSortMode` removed (build warnings 2 to 0).
- Tests: EditMode 12/12 (new StarLayer tests); PlayMode 11/11 (new: Back button present, wired, non-overlapping and returns to MainMenu on 3 screens; background >= 320 stars with far > mid > near counts). Console errors 0.

Build: `game/New Unity Project/Builds/G003_R1_Win64/WordOrbit.exe` (177,331,996 bytes, 0 errors, 0 warnings). The previous `Builds/G003_Win64/` is untouched for comparison. The R1 executable launched for every capture and perf run below.

Evidence (all from standalone builds at 1920x1080 windowed unless noted):
- Before/after: `Screenshots/r1/before_{MainMenu,GameplaySandbox}_1920x1080.png` (old build) vs `Screenshots/r1/after_*_1920x1080.png` (R1); reduced motion `after_MainMenu_reducedMotion_1920x1080.png`; regression `Screenshots/r1/regression_{TypographyInput,GameplaySandbox,MediaProbe,MainMenu}_{1920x1080,1366x768,1280x720}.png`.
- Vsync on (144 Hz cap): before MainMenu 6.94 ms, Sandbox(3) 6.95 ms; after MainMenu 6.94 ms, Sandbox(3) 6.94 ms.
- Uncapped (`-g003NoVsync`, R1 build): MainMenu 160 stars 3.05 ms vs 480 stars 3.19 ms; Sandbox(3) 160 stars 3.07 ms vs 480 stars 3.26 ms; Sandbox(40) 480 stars 3.52 ms (284 FPS). The old build has no uncapped switch, so the 160-star figure uses the R1 build with `-g003Stars 160`.
- Media self-test (R1): image 683x1024 loaded, EN 1.10 s and JA 1.34 s isPlaying=True, missing file handled, outside-pack path rejected. Logs in `Logs/g003r1/`.

Pending: owner visual review of the new background density and Back button; manual checks carried over from G-003 (Japanese IME, audio by ear, real-keyboard laser visuals). Do not start G-004. No commit/push.

## G-003 checkpoint (2026-11-27): IMPLEMENTED, OWNER_VERIFICATION_REQUIRED

Owner authorized G-003 on 2026-11-27. Unity project reused in place at `game/New Unity Project/` (existing empty project; `game/unity/` not created; nothing overwritten). Unity 6000.6.10f1, Editor `<Unity 6000.6.10f1 install>/Editor/Unity.exe`, Built-in Render Pipeline, Gamma, Mono, legacy Input Manager (Editor warns it is marked for deprecation; Input System migration is a later decision). Packages added: `com.unity.ugui` 2.6.0 (uGUI + TextMeshPro), `com.unity.test-framework` 1.8.0, plus `com.unity.pipeline` 1.0.1 from UNITY-SETUP-001. Hardware seen by Unity: i5-10300H, 16 GB, GTX 1650 (D3D12).

Implemented (all provisional; Option A visuals not approved):
- G-003.2 structure: Assets/Art, Audio, Fonts, Materials, Prefabs, Scenes, Scripts, Tests, Editor; project `.gitignore`; TMP Essential Resources imported.
- G-003.3 assets: 21 files from `game/UXUI/`; mapping and licenses (Kenney CC0, Noto OFL) in `game/New Unity Project/ASSET_SOURCES.md`.
- G-003.4 `Scripts/Background/GalaxyBackground.cs`: procedural navy/teal gradient, 160 stars in 3 depth bands, constant fall and wrap, spring/damping pointer parallax, twinkle, about 2% Kenney star1 sparkles, Pulse() hook. Reduced motion (F2 or `-reducedMotion`) freezes motion. `blue.png` not used.
- G-003.5 `TypographyInput` scene: 3 font configs (Noto Sans JP Regular, Medium, Noto Sans + JP fallback), all EN/VI/JA samples, a long string, an intentional missing glyph (emoji renders as a box with a TMP warning; U+20BB7 is present in the font), live atlas info; input probe separating committed text from `Input.compositionString` and logging Tab/Enter/Esc/Backspace/Space handling (`ImeGate`).
- G-003.6 `MainMenu` scene: Play, Flashcard, Library and Settings disabled and labelled "chưa có"; Exit works; 3 technical-test entries; visible keyboard focus; 1920x1080 reference CanvasScaler.
- G-003.7 `GameplaySandbox` scene (PROTOTYPE ONLY): ship and flame, rotating meteors with upright clue/answer labels (Layout A), reticle, Tab target cycling, per-meteor drafts, Enter exact-match check, laser sprite, particle burst, score popup, SFX, shield flash on breach (no HP loss), HUD, FPS readout; F1 EN/JA, F3/F4 add/remove 5 meteors.
- G-003.8 `MediaProbe` scene: reads Content Pack v46 (`needs_review`, `test_only`) from disk; no copy, no status change; missing-file and outside-pack cases handled.
- Builder `Assets/Editor/G003Builder.cs` regenerates imports, fonts, materials and all 4 scenes (it overwrites scenes). Dev switches in `Scripts/Dev/DevCommandLine.cs` are for verification only.

Verification actually run:
- Compile OK (`unity command script recompile_status`). Console errors 0; warnings only for the Input Manager deprecation and the intentional missing glyph.
- EditMode 10/10 passed; PlayMode 7/7 passed (scenes load with background, fonts and sprites; unavailable menu entries disabled; labels upright while sprites rotate; a correct answer resolves the target and scores).
- Windows x64 Development build succeeded: `Builds/G003_Win64/WordOrbit.exe`, 177,315,744 bytes, 0 errors, 2 warnings (obsolete `FindObjectsSortMode` in `DevCommandLine`). Ignored by git.
- Real standalone captures via `-g003Capture`: `game/New Unity Project/Screenshots/build/{MainMenu,TypographyInput,GameplaySandbox,MediaProbe}_{1920x1080,1366x768,1280x720}.png` and `MediaProbe_after_selftest.png`. Layout readable at all three sizes.
- Standalone media self-test (`-g003MediaSelfTest`, log `Logs/g003/media_selftest.log`): image 683x1024 loaded; EN mp3 1.10 s and JA mp3 1.34 s loaded with isPlaying=True and advancing samples; missing file handled; outside-pack path rejected. Not checked by ear.
- Performance, standalone 1920x1080 windowed, vsync on (display-capped at about 144 Hz): MainMenu avg 6.94 ms; Sandbox with 3 meteors 7.01 ms (max 20.9 ms); 20 meteors 7.00 ms (max 27.7 ms); 40 meteors 7.08 ms (max 27.8 ms). Reserved memory 285-543 MB. Headroom above vsync not measured.
- `game/UXUI/` fingerprint and background SHA-256 unchanged.

Pending owner/manual checks (acceptance not claimed): Japanese IME composition and confirmation in the build (steps shown in TypographyInput); real-keyboard typing, Tab, Enter and the laser/particle visuals in the standalone build (code paths covered by PlayMode tests, not watched); listening to pronunciation audio and SFX; owner review of provisional visuals. Lecturer acceptance of a desktop submission remains open.

Next: owner runs the checks above. Do not start G-004 without instruction. No commit/push.

## UNITY-SETUP-001 checkpoint (2026-11-27)

Owner-requested tooling setup is done: Unity CLI 1.1.0 (winget), official Claude plugin `unity@unity-agent-plugin`, `com.unity.pipeline` 1.0.1 in `game/New Unity Project/Packages/manifest.json`. The Editor (6000.6.10f1, pid 7520) is open and connected on port 7800. Owner note: the G-002.9 HTML mockup is preview only, and the Unity build should be more professional. No gameplay or G-003 work started.

## Status and scope

**G-002.9 OWNER_REVIEW_REQUIRED; G-002 overall OWNER_REVIEW_REQUIRED; G-003 not started.** Codex built the prototype on 2026-11-26 but did not sync context. On 2026-11-27 the owner asked to continue and finish it. Changed only `game/prototypes/g0029_ui_mockup/` (`app.js`, `styles.css`, `index.html`, `README.md`, `screenshots/`), these context files, and a local `.claude/launch.json` for the preview server. Fixes: primary-button label placement on the Kenney header asset, review toolbar moved outside the 16:9 frame, SVG twin of the recommended crosshair placed behind meteors, Full Word label showing per-meteor draft or first-character hint, Text + Image thumbnails, laser aimed at selected meteor, input focus preserved across re-render, Tab skips resolved meteors, footer/help overlap, `word-break: keep-all` for JA samples, `answer=` URL parameter and toolbar Answer Mode select.

Follow-up the same day (owner request "use the UX/UI skills"): ui-ux-pro-max guideline searches and emil-design-eng review applied: 220ms screen-change transition (fade only under reduced motion), `scale(.97)` press feedback, 150ms color transitions, toast `@starting-style` entry, red label border on wrong Enter, raised minimum font sizes. `impeccable` was not run (its launcher downloads a binary; needs owner approval). 13 screenshots re-captured.

Impeccable pass (owner approved launcher download): critique scored 24/40 with 1 P0, 2 P1, 2 P2 (report in `.impeccable/critique/`). Owner chose learning-experience first, top 3, single-surface Kenney button. Fixed: flashcard recall (front hides meaning, Space/←/→), JS-driven one-way meteor descent with amber near-line state and impact (HP −1, red edge flash, named toast, combo reset), `buttonBlue.png` primary via border-image with equal heights, wrong-answer toast naming the meteor plus "Sai ·" text cue, placeholder contrast. Detector rerun on S01/S07/S10 leaves only genre styling flags (radial-halo, dark-glow, cyan bar) and nested-cards. Not done: P2 Play-now path and single simulation badge. Impeccable design hook not installed.

## Verification and limitations

- Browser pane at 1366×768: S01, S06, S07 (EN/JA, layout A/B, Full Word/Fill), S09, S10 inspected. Typing, per-meteor drafts, Tab, Enter correct-answer laser/burst/score popup and toast exercised. No broken images, no horizontal scroll, Noto JP 400/500 loaded.
- Headless Edge 1920×1080 captured all 13 screenshots, reviewed as a contact sheet. `node --check app.js` passed. Protected background SHA-256 `B33CC978…298DF4` unchanged; `game/UXUI/` untouched.
- Not verified: audio by ear, a dedicated 1280×720 visual pass, real Windows IME composition, Unity TextMeshPro. Browser rendering is not Unity evidence. Results-screen shield icon renders faintly (cosmetic, left as is).

## Next action

Owner chose label **Layout A** (D-029, 2026-11-27). Remaining owner decisions: primary-button style (Kenney header asset vs alternative), reticle style, and whether G-002 visual Option A is approved. Do not start Unity/G-003, change contracts or commit without a new instruction.
