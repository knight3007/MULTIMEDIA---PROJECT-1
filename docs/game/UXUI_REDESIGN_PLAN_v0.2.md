# Word Orbit UX/UI redesign plan v0.2 (PROPOSED, 2026-11-29)

Status: plan only, awaiting owner review. Nothing here is implemented. It follows the owner's G009_R3 test feedback.

## Problems seen in the R3 build

- Screens are built like developer tools. Players see item IDs, pack versions, `ready`/`needs_review` statuses, load times in ms, file paths and raw Docker JSON logs.
- There is no visible learning loop. Main Menu has two buttons that open the same screen. "Học" skipped the flashcard and went into the game. Back led to the job screen.
- Every screen shows many buttons with equal weight, so there is no clear next step.
- The galaxy theme is only a background. Nothing in the interface uses it: packs, progress and results are plain lists and text.
- Waiting for the AI (up to 4 minutes) shows raw text and no sense of progress.
- Japanese words show kanji with no reading.

## Principles

1. **One loop, one primary action per screen.** The loop is Library → Flashcard → Play → Results → Review weak words → Play again. Each screen has one bright primary button. Everything else is secondary or hidden.
2. **Players see learning words, not system words.** IDs, versions, statuses, paths, ms timings and logs move into a developer panel (F12, or a "Chi tiết kỹ thuật" disclosure). The player view uses "15 từ sẵn sàng" and "2 từ thiếu ảnh".
3. **The galaxy is the interface, not wallpaper.** The pattern is diegetic framing, as in Dead Space's in-world UI (Unity e-book). A pack is a planet, the Library is a star map, and progress is an orbit filling. Sci-fi styling must not hurt readability. The 80.lv space-economy case study found that plain sans-serif text and restraint work better than heavy sci-fi clichés.
4. **Immediate feedback on every keystroke.** From ZType:
   - typed characters light up on the targeted meteor;
   - the locked target is highlighted;
   - a wrong key briefly "jams" the laser (sound plus shake);
   - hits get screen-shake and particles;
   - difficulty clearly rises each wave.
5. **Celebrate at boundaries, never nag.** Small feedback goes on each correct word. A bigger moment comes at the end of a wave or session, plus a streak/progress counter. This follows Duolingo's correct-answer feedback, without loss-aversion pressure.
6. **Waiting should feel like progress.** The AI job is a "launch sequence":
   - a checklist of stages;
   - a single progress bar;
   - a time estimate;
   - "learn now" unlocked at 5 words.
7. **Accessibility basics.**
   - Body text ≥ 18 px at 1080p; contrast ≥ 4.5:1.
   - Full keyboard navigation with visible focus.
   - Back on every screen (D-031) and Esc = Back.
   - Reduced motion (F2) turns off shake, trails and parallax.

## Visual system (proposal)

- **Palette:**
  - deep space background `#0B1020` → `#101A33` gradient;
  - panels are glass `#0F1B2E` at 80% opacity with a 1 px cyan stroke;
  - primary/CTA `#59D8FF` (cyan);
  - success `#83E2B1`; warning `#F2D4A7`; error `#FF9B9B`;
  - Japanese accent `#F7A8C8` (sakura).
- **Type:**
  - Noto Sans (VI/EN) and Noto Sans JP (already in `game/UXUI/`);
  - display headings use Exo/Orbitron-style tracking only for titles, never for body text;
  - furigana at 45% of the word size, above the kanji.
- **Motion:**
  - 150–250 ms ease-out for UI;
  - spring for the score pop;
  - exits faster than entries;
  - a stagger of ≤ 40 ms per list item.
- **Icons:** Kenney packs in `game/UXUI/`. No emoji as icons.

## Screen-by-screen

| Screen | Now | Proposal |
|---|---|---|
| Main Menu | 4 stacked buttons, a dev note | Title "Word Orbit" over a slowly rotating planet. Primary "Bắt đầu học", secondary "Nhập từ Excel". A small "Cài đặt"/"Thoát" row. A "Tiếp tục: <pack>" card when a recent pack exists. |
| Library | Text list of pack IDs, counts, paths | Star map or grid of planet cards: name from the Excel file, word count, EN/JA badges, last-played date and best score. Selecting a card opens a detail drawer with "Học flashcard" (primary) and "Chơi ngay". A running import appears as a planet "being formed" with a progress ring. |
| Flashcard | Debug fields, prev/next, mode switch | Big card with flip (front: word + furigana + audio; back: image + meaning). Keys: Space flips, ←/→ move, Enter speaks. Progress dots, "Đã thuộc / Chưa thuộc" marking, and "Ôn xong, chơi game" as the primary button at the end. |
| Import Excel | File path + status text | Drop zone and file picker, a preview of the first 5 rows with validation errors next to each row, then "Bắt đầu tạo bộ từ". |
| AI job ("launch sequence") | Raw log | Stage checklist (Docker → Qwen → queries i/n → images → audio → pack), one progress bar, elapsed and estimated time, word cards appearing as each finishes, "Học ngay (5+)", and the log behind a toggle. |
| Game Setup | Many option toggles | Three difficulty presets as cards (Dễ/Vừa/Khó, each with a one-line description). An "Tuỳ chỉnh" disclosure holds hint, answer and targeting modes. |
| Meteor Defense HUD | Text-heavy HUD | Minimal top bar (score, combo, wave, lives as ship icons). Typed letters glow on the target. Jam feedback on error. Wave banner. Pause menu on Esc. |
| Results | Numbers + buttons | Animated summary: accuracy ring, words mastered, a list of missed words with images, then "Ôn từ sai" (primary), "Chơi lại" and "Về thư viện". |

## Phasing

- **Before the Thursday 3/12 report (only low-risk items, so the demo stays stable):** the R4 fixes already in progress, namely:
  - flashcard flow and Back to the Library;
  - Library names from the Excel file;
  - main menu merge;
  - job progress card plus log toggle;
  - furigana;
  - background effects.

  Optionally, hide developer fields (IDs, ms, paths) from player screens behind F12.
- **After restart (~11/12), proposed order:**
  1. visual tokens and a shared panel/button style;
  2. Flashcard flip card;
  3. Library planet cards;
  4. Results screen;
  5. HUD typing feedback;
  6. Game Setup presets;
  7. Import preview.

  Each step is one Unity scene change plus PlayMode tests.

## Owner answers (2026-11-29)

- Yes to all three: the Library becomes a star map, flashcards track "Đã thuộc / Chưa thuộc" and feed the game deck, and the main menu shows a 3D-looking planet.
- Start now. Do not wait for the restart on 11/12.
- Find better-looking figures (art assets) than the current Kenney set before starting.

## References

- ZType (PhobosLab) typing shooter: https://en.wikipedia.org/wiki/Z-Type, https://phoboslab.org/log/2015/07/what-makes-an-on-screen-keyboard-fun
- 2D space shooter feedback lessons: https://gamedeveloper.com/design/2d-space-shooter-design-lessons
- Unity, immersive UI and diegetic HUD: https://blog.unity.com/games/how-to-immerse-your-players-through-effective-ui-and-game-design
- 80.lv, space sim UI restraint: https://80.lv/articles/space-economy-simulation-ui-is-the-game/
- Duolingo feedback and streak analysis: https://uxplanet.org/ux-and-gamification-in-duolingo-40d55ee09359, https://blog.duolingo.com/how-duolingo-streak-builds-habit
