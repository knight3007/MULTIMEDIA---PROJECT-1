# OPT-001 plan v0.2: fast path, streaming, hardware tiers

Status: **PROPOSED**, 2026-12-01. This version supersedes [OPT001_PLAN_v0.1.md](OPT001_PLAN_v0.1.md).

Inputs:
- Round 1: [report](OPT001_DEEP_RESEARCH_REPORT_2026-12-01.md).
- Round 2: [prompt](DOCKER_MODEL_DEEP_RESEARCH_PROMPT_v0.2.md) and [report](OPT001_DEEP_RESEARCH_REPORT_R2_2026-12-01.md).

All timings in this plan are estimates from the reports until P0 measures them.

## Direction

Faster models alone will not reach the owner's goal. Round 2 estimates a floor of about 125–190 s for 20 fully new words with live search on the owner's laptop. Most of that time is search and download, which the project cannot control.

The plan has two paths:
- **Fast path.** It handles words the project already knows. It reuses verified assets and a sense-keyed query table, so these words need no LLM and no web search.
- **Slow path.** It handles new words with the current models. It runs as a per-word stream with no batch barriers.

If 60–80% of words take the fast path, the estimates for the owner's laptop are:
- "Học ngay" in about 32–45 s;
- 20 words in about 82–115 s;
- 100 words in about 290–355 s.

The fast path's share must be measured. It is not guaranteed.

The player side must not depend on AI. Weak machines import packs that a teacher has built.

## Accuracy rules (accuracy wins over speed)

| Change type | Gate |
|---|---|
| Scheduling, caching, reuse (no output change intended) | 78/78 words give the same final asset hash. |
| Output-changing (FP16, ONNX, thumbnails, batching that changes preprocessing, new query rules or models) | Replay on the frozen candidates. Top-1 agreement must reach ≥ 77/78 as a screen. Every changed pick is re-labelled. The final gate is good ≥ 52, bad ≤ 2, no new bad. |
| Query/route changes | All 78 entries are replayed. Each changed query or route is reviewed and searched on a frozen search fixture. |
| Training data | The 78-word set is never used for training. It is the untouched final test. |
| Weak tiers | They use the same quality bar. If a tier cannot meet it locally, it falls back to an imported pack or an explicit "missing". It never falls back to a weaker model. |

"Ready" means the image, the EN audio and the JA audio are all present and validated. A text-only preview may exist, but it never counts toward T5.

## Hardware tiers

| Tier | Machine | Local work | Target (estimate) |
|---|---|---|---|
| A | 16 GB RAM, GTX 1650 4 GB | everything | T5 ≤ 45 s and T20 ≤ 120 s warm, with fast-path coverage; T5 45–70 s and T20 125–190 s for all-new words |
| B | 16 GB RAM, iGPU or MX 2 GB | lookup, search, rank only if the backend passes the gate | T5 ≤ 90 s, T20 ≤ 300 s |
| C | 8 GB RAM, iGPU | generation only if a memory probe passes | T5 ≤ 180 s, else pack import |
| D | 2 cores, no virtualisation | import, validate, play | no generation |

A start-up probe reads RAM, VRAM, the GPU vendor, AVX2, free disk and whether Docker/WSL is available. It then runs a small smoke inference on each backend.

On a failed load or an out-of-memory error, the fallback order is:
1. Free the other model.
2. Use a smaller batch.
3. Run the same model on the CPU.
4. Import a pack, or mark the item as missing.

## Reference machine: the minimum that runs every feature (owner request, 2026-12-01)

Targets are set for the weakest machine that can still generate packs at full quality. Faster machines only finish sooner, and they use the same models and the same picks.

**Proposed minimum spec (estimate, to be confirmed in P0):**
- 4 cores with AVX2, about 2017 or newer (for example a Core i5-7xxx).
- 8 GB RAM.
- SSD with about 8 GB free.
- Windows 10/11 64-bit.
- Internet, for search and gTTS.
- **No GPU required.**
- Native Windows worker (P5), not Docker: Docker Desktop alone needs 8 GB system RAM and keeps a VM resident.

**Peak RAM budget on this machine (estimate):**

| Item | Estimate |
|---|---|
| Windows | 2.5–3 GB |
| Unity game | 0.5–1 GB |
| One model at a time: Qwen3-1.7B Q4_K_M | about 1.5 GB |
| One model at a time: SigLIP2-so400m vision tower fp32 | about 1.6 GB |
| One model at a time: SigLIP2 text tower | loaded briefly, then freed |
| **Peak** | **6–7 GB** |

Running Qwen at fp16 on CPU (about 3.5 GB) would not fit with headroom, so this tier depends on the P4 GGUF A/B passing.

**Per-word compute on CPU only (estimate; assumes about 8 candidates per word):**

| Step | Estimate |
|---|---|
| Qwen Q4, short JSON output | 4–8 s |
| SigLIP so400m at 384 px on CPU | 1–2 s per image, so 8–16 s per word |
| Search, download and gTTS | overlapped with the compute steps |

**Targets on the reference machine (estimate):**

| Workload | Estimated time |
|---|---|
| All-new words: "Học ngay" | about 100–150 s |
| All-new words: 20 words | about 5–7 min |
| 70% of words from the fast path: "Học ngay" | about 40–60 s |
| 70% of words from the fast path: 20 words | about 2–2.5 min |

On the reference machine, SigLIP on the CPU is the bottleneck. The fast path (P2) and the shared SigLIP feed (P3) matter most here.

**How P0 measures this without buying hardware:** on the owner's laptop, force CPU only, 4 threads and a RAM limit. Run the 20-word timing workbook in that mode, in addition to the normal GPU mode.

Tiers B and C from the earlier table become "at or above the reference machine". Machines below it import packs (tier D).

## Phases (ordered by gain per hour and by accuracy risk; the lowest risk comes first)

### P0: measure (offline instrumentation, no download)

1. Add monotonic spans per word and stage to `excel_multimedia_runner.py`. Each stage records `queue_enter`, `queue_leave`, `start` and `end`, plus:
   - bytes downloaded and the candidate count;
   - Qwen prompt and output tokens;
   - the GPU batch size;
   - the cache-hit kind.

   Write the spans to `execution_report.json` (`timings`) and as a Chrome trace JSON. There is no behaviour change.
2. Freeze the 78-word fixture. Store references to the raw candidates, the queries, the picks, the SigLIP logits with penalties, and the audio. Use hashes and paths only, and keep it under `reports/`.
3. Make the v3.2 exact-replay check a reusable script. It prints good/ok/bad/none per word and the top-1 agreement.
4. Define the 20-word timing workbook modes:
   - frozen candidates plus frozen audio;
   - rank only;
   - live search plus cached audio;
   - fully live.

   Run each mode cold and warm, and report P50/P90.
5. Add unit tests with mocked models.

Gate: the offline suites pass. A live 20-word profiling run is a separate gated step: it is live inference and needs the owner's OK.

### P1: streaming per-word DAG (no output change)

Replace the batch barriers with bounded queues: resolve → route/query → search → download → prefilter → rank (micro-batch) → audio → atomic validate/append. This extends R-001 and the R10 partial-pack growth.

Gate: 78/78 identical asset hashes on the frozen fixture, and a faster T5/T20 in the timing workbook.

### P2: verified-asset cache and sense-keyed query table (near-exact)

1. The key is `lang`, `lemma`, normalised Vietnamese meaning, `pos`, `schema_version` and the ranker version. A bare word string is never enough, because "match" has several senses.
2. Order of lookups:
   1. verified asset (exact);
   2. stored query, which still goes through search and rank;
   3. the model.
3. Log `exact_asset_hit`, `sense_query_hit` and `index_candidate_hit` separately.
4. Seed it from the project's existing verified runs (v47, the 78 labelled words). Only assets with a clear licence and provenance are used, never `needs_review`.

Gate: cache hits are exact. New query-table rows pass the query gate.

### P3: SigLIP feed (same model)

1. Cache the text embeddings per query, using the same preprocessing.
2. Micro-batch the candidates across words.
3. A/B the vision tower at FP16 separately from those two changes. It changes outputs, so it needs the output-changing gate and a −5.0 recalibration on the frozen candidates.

### P4: Qwen fallback slimming

1. Shorten the output to a JSON object of an enum route and a short query, with a grammar.
2. Use a small context.
3. A/B GGUF Q4_K_M through llama.cpp, pinned to a commit hash.

Gate: the query/route gate. **Gated:** the model download and the live 78-word run need the owner's authorisation.

### P5: native Windows worker and tier profiles

Build a llama.cpp binary plus an ONNX Runtime/OpenVINO ranker with the start-up probe. Docker stays for development and reproducibility. This needs a decision, because it changes the D-062/D-064 runtime.

### P6: teacher pack export/import

A machine that can generate builds the pack once. Weaker machines import, validate and play it. This is required for tier D and is the main path for tier C.

### Later, each needs the owner's decision

- Lookup or rules before Qwen (WordNet for EN, JMdict for JA). Check the licences first: WordNet notice; JMdict acknowledgment and update duty; Open Multilingual WordNet per-component licences.
- A shipped image index of metadata only (asset id, source, licence, creator, perceptual hash, score). Pixels are bundled only after a licence audit.
- SigLIP2-base-224 or a smaller LLM, only after the gate passes.
- TTS:
  1. Cache gTTS clips by language, surface, reading and voice.
  2. Benchmark MeloTTS EN/JA, with a native-speaker check of the JA reading and pitch accent.
  3. Avoid Style-Bert-VITS2, because it is AGPL-3.0.
- AI-generated images: opt-in and always labelled as generated. They never fill a missing image and never sit on the critical path.

## Unverified claims to check before relying on them

- ddgs 9.16.1, onnxruntime 1.32.0, OpenVINO 2026.4.1, PyInstaller 6.22.3: check the versions.
- GGUF sizes: Qwen3-1.7B Q4_K_M 1.28 GB, Qwen3-0.6B Q4_K_M 484 MB. SigLIP2 checkpoint sizes: so400m 4.54 GB, base 1.5 GB.
- MeloTTS "real-time on CPU". SD-Turbo licence terms.
- Every per-stage time split. The report itself says it cannot confirm the cause of the 117 s load.

## Owner decisions needed

1. Approve P0 (offline, no download).
2. After P0: one live, instrumented 20-word profiling run (gated).
3. Whether the target is "≤ 120 s with cache coverage" or "≤ 120 s for all-new words". The report does not promise the second.
4. Whether P5 (native worker) and P6 (teacher packs) are in scope for this project.
