# Meteor Defense gameplay plan v0.1 (PROPOSED)

Status: 2026-11-30. The owner answered Q1–Q5 and asked to start now (D-074–D-077). S1–S6 are implemented (D-074–D-082); boss art changed to enemy ships (D-083); boss jamming shots added (D-084); jam polish, targetable shots, fragment jam and a tense final wave (D-085); Eclipse choice cards in slow motion and visible power-ups (D-086). It comes from the owner's deep-research report on typing and vocabulary defense games, checked against the current code. Planned for the restart after the presentation (about 2026-12-11). It is not part of the end-to-end system due 2026-12-01.

## 1. What the game does today (from the code)

The report asks nine questions. The current code answers them:

| Report question | Current answer | Source |
|---|---|---|
| What does the player type? | The source word (EN, or JA through the IME, exact script, no Romaji). The clue is the Vietnamese meaning, or the other language with the Expert cross clue (D-073). | `AnswerChecker`, `GameConfig.ClueFor` |
| One stage or several per meteor? | One stage. Every correct character fires a laser and deals one damage, and the last character destroys the meteor (D-044). Fill mode types only the hidden units. | `TypingCombat` |
| Player HP or base HP? | Base HP: Easy 5, Normal 4, Hard 3, Expert 2. One HP per breach. | `GameConfig.WithDifficulty` |
| Persistent mastery data? | Partly. `MasteryStore` keeps only the "Chưa thuộc" mark. `LearningHistory` keeps one JSONL line per session with per-item counts. There is no lastSeen field or mastery score. | `MasteryStore`, `LearningHistory` |
| Run length? | 3 waves × 10 spawns = 30 meteors, with a 3 s pause between waves. Estimated 3–4 min, not measured. | `SessionSpawns`, `WaveCount` |
| Movement or aim? | The ship is fixed. Targeting is Auto + Tab, Auto or Manual (Tab). | `TargetSelector` |
| Japanese script? | The word as stored in the pack (kanji or kana) plus a furigana reading. Exact match. | `AnswerChecker` |
| Does a correct answer fire the laser? | Yes, one laser per correct unit. | `TypingCombat` |
| Score and combo? | Yes. 100 points × difficulty × (1 + 0.1 per combo step, max +0.5). A miss or a wrong Enter resets combo to 0. | `MeteorDefenseSession` |

The word scheduler `VocabularyDeck` deals full shuffled cycles. Every word appears equally often (D-051). A word is never on two meteors at once.

Consequences for the plan:
- The run is about a third of the report's 10–12 min. Extending it is an owner decision (Q1).
- Typing Japanese through the IME is slower than typing English. Time windows for JA need their own scale, or JA will feel much harder.
- Mastery buckets (new, review, weak) can be derived from `LearningHistory` and `MasteryStore` without new storage. This is enough to start.

## 2. What to take from the report, and what not

Take:
- Event lifecycle `CanStart → Telegraph → Active → Resolve → Cooldown`. Weighted random with eligibility, anti-repeat and a pity rule. One seeded `System.Random` per run.
- Recovery and learning events (Quiet Orbit, Memory Echo) before negative events.
- A softer combo: a miss drops one tier instead of resetting to 0.
- Power-ups that help the player without answering for them.
- Bosses that need several correct recalls, not bosses with large HP.
- Readability rules: never blur, scramble, rotate, hide or shake the word label.

Do not take, at least for now:
- A 1-of-3 build choice every 2 waves and roguelite depth. The run is too short.
- Signal Jam, Jammer Drone, Gravity Anomaly, Asteroid Belt, Nebula Weaver, endless mode, Boss Rush, daily seed.
- Any event that adds visual load while the player types (the report rates these low too).
- Word families and semantic clusters. Packs have no such data, and Excel packs only have EN/JA/VI. Splitter fragments therefore take other words from the deck instead of related words.

## 3. Proposed slices (each slice is playable and tested on its own)

Order matters: S1 is the base for everything else.

### S1. Run director and learning scheduler (base)

- `RunDirector`: owns the seed, wave index, intensity budget and the event queue. Pure C# class with no Unity dependency, so EditMode tests can cover it (like `MeteorDefenseSession`).
- Mastery buckets from existing data: new = never in `LearningHistory`; weak = marked "Chưa thuộc" or `Weak` in the last 2 sessions; review = the rest.
- `VocabularyDeck`: keep equal coverage (D-051) as the default. Add a re-queue: a missed word comes back after at least 4 other spawns or 30 s, not immediately. This is Memory Echo at its simplest.
- Combo: a miss drops one tier instead of resetting. Tiers 5/10/20 correct = ×1.1/×1.25/×1.5. This changes D-047, so it needs a new decision.
- Tests: the same seed gives the same event order; a missed word comes back no earlier than the minimum spacing; the coverage test still passes when there are no misses.

### S2. Three meteor types

- Drifter: the current meteor.
- Shielded: needs two words. The shield carries a short word from the pack (4 units or fewer), the core carries the main word. Typing the shield word removes the shield, then the core shows its clue. A breach counts as one HP, not two.
- Splitter: when destroyed, it splits into 2 small fragments carrying 2 other words. The fragments fall slower. Their words come from the review bucket, never the new bucket.
- Dependencies: `TypingCombat` handles one answer per object; Shielded needs a two-step version. `VocabularyDeck` must give out a word without a meteor of its own (fragments, shield).
- Tests: a Shielded meteor needs both words; a fragment never carries a word that is already on screen; the HP rules are unchanged.

### S3. Six events

| Event | Type | Simple rule |
|---|---|---|
| Quiet Orbit | recovery | 10–15 s, only 2 easy review words, combo does not decay. Inserted by the director after a hard phase or when accuracy falls below 80% |
| Memory Echo | learning | When 2 or more words were missed: 3 of them come back with a light cue (first letter, or the reading for JA) |
| Meteor Shower | negative | 2 s warning, then 12 s of many small meteors with at most 3 word targets at a time |
| Rescue Beacon | positive | A pod crosses the screen. Finish 2 words before it leaves to get +1 HP (not above the start value) or a power-up |
| Supply Cache | positive | After a hard event: 1 recall gives 1 random power-up (no 1-of-3 screen in v1) |
| Eclipse | choice | A banner offers Safe Orbit (review words, ×1 score) or Dark Side (weak words, ×1.5). Times out to Safe after 5 s. The game is paused while the banner is open, so typing time is not lost |

Director rules: at most 2 negative events in a row; no high-pressure event for 12 s after accuracy drops below 70%; Meteor Shower never during a boss; a 1-wave cooldown per event.

### S4. Five power-ups

- Shield Cell: blocks 1 breach (at most 2 charges).
- Time Bubble: enemies 35% slower for 6 s, through a per-meteor speed multiplier, not `Time.timeScale`.
- Recall Beacon: the next 2 weak words show the first letter or the reading. These answers are logged as "assisted" and score 75%.
- Combo Guard: the next miss does not drop the combo tier.
- Chain Spark: for 6 s a correct word also breaks the shield of the nearest Shielded meteor. Only after S2.

No power-up answers for the player or skips a word.

### S5. One mini-boss and one boss

- Comet Warden (mini-boss, end of wave 2): crosses the screen 3 times with 1 word per pass. A missed pass makes the next pass 10% slower, not faster.
- Lexicon Leviathan (final boss, after the last wave, 60–90 s): 3 armour nodes, each with a review word, then the core opens and asks a 3-word chain, then 2 support meteors with a slower attack rate. A wrong answer closes the core for 2 s instead of resetting the boss. New words are never used in the boss.
- Scaling comes from the response window and the number of cycles, not HP. The JA window is wider than the EN window.

### S6. Adaptive pressure, telemetry and accessibility

- Every 30 s: accuracy above 92% and median response time below 1.2 s (EN) gives +5% spawn pressure, capped at ×1.25. Accuracy below 80% or 3 misses in 20 s gives −10% speed and a higher chance of a recovery event. These thresholds are guesses to be tested.
- Adaptive pressure works inside the chosen difficulty and never moves the player to another preset.
- Add to `LearningHistory`: median and P90 response time, miss reason (breach, wrong Enter), assisted answers, events seen, power-ups used. Item IDs and counts only, as now (D-050).
- Accessibility: Reduced Motion exists already. Add a flash intensity setting and a "slow vocabulary" toggle (all fall times ×1.3) to the Settings screen.

## 4. Proposed run after S1–S5 (to be tested)

Assumes the run grows to about 6–7 min (Q1):

| Time | Content |
|---|---|
| 0:00–1:00 | Wave 1: Drifters only, mostly review words |
| 1:00–1:15 | Quiet Orbit |
| 1:15–2:15 | Wave 2: first Shielded meteor, Rescue Beacon |
| 2:15–2:45 | Comet Warden |
| 2:45–3:00 | Supply Cache |
| 3:00–4:00 | Wave 3: Splitters, Meteor Shower |
| 4:00–4:20 | Memory Echo |
| 4:20–5:20 | Wave 4: Eclipse choice, mixed types |
| 5:20–5:35 | Quiet Orbit |
| 5:35–6:50 | Lexicon Leviathan |

Word mix: about 50% review, 30% weak, 20% new. A new word never appears first in a boss or during Meteor Shower. For a brand-new pack where every word is new, the director treats the first cycle as review.

## 5. Code changes per slice (estimate)

| Slice | New | Changed | Tests | Size |
|---|---|---|---|---|
| S1 | `RunDirector.cs`, `MasteryBuckets.cs` | `VocabularyDeck`, `MeteorDefenseSession` (combo), `GameConfig` | EditMode: seed, spacing, combo tier, coverage | M |
| S2 | `ShieldedMeteor` state in `MeteorView` | `TypingCombat` (two-step), `MeteorDefenseController` (spawn fragments), `G003Builder` (art) | EditMode + PlayMode bot | M |
| S3 | `EventDirector.cs`, 6 small event classes | controller (banner, telegraph), builder (Eclipse banner) | EditMode: rules, exclusivity, pity | L |
| S4 | `PowerUps.cs` | session (shield charge), controller (speed multiplier), HUD | EditMode | M |
| S5 | `BossController.cs` (phase state machine) | director, builder (boss art), results (boss row) | EditMode phases + PlayMode bot | L |
| S6 | — | director, `LearningHistory`, `SettingsView` | EditMode | S |

Art: boss and pod sprites, made the same way as the cel-shaded meteors (`Tools/gen_meteors.py`). No new sources needed.

## 6. Owner decisions before work starts

- **Q1 Run length:** keep about 3–4 min, or extend to about 6–7 min (report: 10–12 min)? Proposal: 6–7 min for Normal and Hard; Easy stays short.
- **Q2 Scope before the report date:** nothing before 2026-12-03 (proposal), or only S1 (soft combo and re-queue of missed words)?
- **Q3 Combo:** accept "a miss drops one tier" in place of the reset to 0 (amends D-047)?
- **Q4 Adaptive pressure:** allowed at all difficulties, or only Normal and Hard (Expert stays fixed for score comparison)?
- **Q5 Bot captures:** the PlayMode bot loses at Hard and above. Is a "bot invincible" dev flag for captures acceptable?

## 7. Risks

- Each slice adds cognitive load. After S3, check that accuracy has not dropped with a short owner playtest before S5.
- With small packs (5–15 words) the review/weak/new mix and the re-queue fight equal coverage. Below 10 words, keep plain cycles.
- With the IME, a Japanese composition can still be open when an event banner appears. Every banner must respect `ImeGate` and pause the timers.
- Learning effect: in-run score is not learning gain. A real check needs immediate and delayed recall tests. This is outside the project scope unless the lecturer asks for it.
