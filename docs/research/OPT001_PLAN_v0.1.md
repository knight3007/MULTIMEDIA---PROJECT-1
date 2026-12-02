# OPT-001 plan v0.1: faster, lighter Docker/model pipeline

Status: **PROPOSED**, 2026-12-01. Input: [OPT001_DEEP_RESEARCH_REPORT_2026-12-01.md](OPT001_DEEP_RESEARCH_REPORT_2026-12-01.md), which answers [DOCKER_MODEL_DEEP_RESEARCH_PROMPT_v0.1.md](DOCKER_MODEL_DEEP_RESEARCH_PROMPT_v0.1.md). Game milestone before this phase: tag `r004-s10`, build `G011_S10_Win64`.

## Baseline (measured by the project)

| Metric | Value | Source |
|---|---|---|
| 20-word job: "Học ngay" ready | 264 s | R-001 logs |
| 20-word job: whole job | 366 s | R-001 logs |
| Image quality, 78 labelled words (good/ok/bad/none) | 52 / 20 / 2 / 4 | D-068, v3.2 exact replay |
| Qwen3-1.7B load | 3 s cold, 117 s under host RAM pressure | R-002 logs |

## Gates for every change

- Quality on the 78-word set: good ≥ 52, bad ≤ 2, none ≤ 4. Compare per word, not only totals. Any new `bad` blocks the change.
- Qwen step: route and TYPE agree with the frozen v3.2 output on ≥ 76/78 words, there are 0 parse failures, and every query change is listed for review.
- Timing targets from the report: Học ngay ≤ 180 s and whole job ≤ 380 s on the 20-word workbook. Measure each target 3 times and report the median.
- CPU-only (`pipeline`) still completes the 5-word fixture.
- D-021 freeze: a change to the frozen image pipeline needs a decision entry, like D-065.
- Do not replace the AI models in production until the A/B passes and the owner confirms it.

## What the report claims and what the project accepts

| Report claim | Status |
|---|---|
| Qwen3-1.7B Q4_K_M GGUF is about 1.28 GB (F16 is 4.07 GB) | Unverified. Check the file size on download. |
| llama-cpp-python CUDA wheels exist only for Python 3.10–3.12 | Unverified. If it holds, the 3.14 image needs a source build or the `llama-server` binary. |
| Q4 Qwen plus the SigLIP vision tower at FP16 fit together in 4 GB | Estimate. Measure the peak VRAM with `nvidia-smi`. |
| A dtype change moves logits near −5.0, so the threshold needs recalibration | Accepted. A new threshold comes from the fixed candidate set only. |
| Time and effort figures in the ranked table | Estimates. They are not targets. |
| Licences (Qwen Apache-2.0, SigLIP2 Apache-2.0, llama.cpp MIT, Piper voices vary, MobileCLIP2 has a caveat) | Check each model card before any download is committed to the docs or the image. |

## Phases

The phases follow the report's ranking. Each phase finishes with a measured A/B and a decision entry.

### P0: instrumentation and fixed-candidate harness (no new model, offline)

1. Add per-stage timing to `excel_multimedia_runner.py`: model load, each Qwen word, search, download, SigLIP load, scoring, TTS, pack. Write it to `execution_report.json` as `timings`. No behaviour change.
2. Freeze the candidate pools of the v3.1/v3.2 run for the 78 words as a fixed-candidate set. Store only hashes and paths under `reports/`, not new media.
3. Turn the v3.2 exact-replay check into a reusable script: it scores a pool with a given scorer config and prints good/ok/bad/none per word against the labels. Reuse `image_scorer.py` (`score_matrix`) and the labels used for D-068.
4. Extend `qwen_batch_compare.py` with a `--backend` option (`transformers` or `gguf`) and output in a JSON schema. It compares route, TYPE and query per word with the frozen v3.2 output.
5. Tests: unit tests with mocked models for the timing fields, the replay scorer and the comparison report.

P0 needs no download and no inference beyond replaying stored logits. Gate: offline suites pass.

### P1: GGUF Qwen A/B (gated: download and live inference)

1. Download Qwen3-1.7B GGUF Q8_0, Q5_K_M and Q4_K_M from the official Qwen repository into a new cache folder. Do not touch `wo_hf`.
2. Run llama.cpp with a JSON grammar on the 78 words, first on the host. Docker comes only after a pass.
3. Measure parse failures, the route/TYPE agreement, query changes, load time, tokens per second and peak VRAM/RAM.
4. Pick the smallest quant that passes the Qwen gate. Then measure whether it fits on the GPU with the SigLIP vision tower.

### P2: first-batch flush (R-001)

Run Qwen on the first 6 words, run SigLIP on them, and publish the partial pack. Then finish the remaining words. If P1 keeps both models resident, no swap back is needed. Gate: Học ngay ≤ 180 s with unchanged quality.

### P3: cheaper SigLIP

Batch the candidates of several words, cache the text embeddings by prompt, and A/B the vision tower at FP16 on the fixed candidate set. Recalibrate −5.0 only from that set.

### P4: verified-asset cache

Key the cache by word, language, sense and pipeline version, and store provenance with each asset. Never reuse an asset with `needs_review` or an unclear licence.

### P5 to P7: later, with the owner's decision on each

- P5: teacher-to-student pack export/import, so weak machines play without generating.
- P6: a native Windows worker (llama.cpp binary, ONNX/OpenVINO ranker). Continue it only if Docker is too slow.
- P7: smaller models (Qwen3-0.6B, Qwen2.5-1.5B, SigLIP2-base, MobileCLIP2), offline TTS (Piper or Kokoro, after a JA listening test), an OCR filter for text-heavy picks, and licensed sources (Openverse, Wikimedia).

## Owner decisions needed

1. Start P0 now. It is offline and needs no download.
2. Authorise the P1 GGUF downloads (3 files, about 1.3–2 GB each, estimate) and the live 78-word inference.
3. Whether P5 (export/import packs) belongs in this project's scope.
