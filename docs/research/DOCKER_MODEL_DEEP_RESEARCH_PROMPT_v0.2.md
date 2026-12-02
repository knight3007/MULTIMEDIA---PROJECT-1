# Deep Research prompt v0.2: cut the Word Orbit pipeline to minutes, not 6–7 minutes (paste into ChatGPT Deep Research)

Prepared 2026-12-01. This prompt follows round 1 ([v0.1 prompt](DOCKER_MODEL_DEEP_RESEARCH_PROMPT_v0.1.md), [round-1 report](OPT001_DEEP_RESEARCH_REPORT_2026-12-01.md), [project plan](OPT001_PLAN_v0.1.md)). Paste everything below the line.

---

You are a senior ML-systems engineer who designs low-latency pipelines for small models on consumer hardware. Do deep research on the web and answer in **Vietnamese**. Keep model names, library names, flags, version numbers and URLs in their original form. Cite a source for every number, and label your own figures as estimates.

## Context

"Word Orbit" is a Unity 6 desktop vocabulary game (English/Japanese → Vietnamese), a public university project. A teacher imports an Excel word list. A local Docker pipeline then makes a Content Pack: one image per word, EN and JA audio, and validation reports. Players can start ("Học ngay") once 5 words are ready.

Per word, the pipeline does this:
1. `Qwen/Qwen3-1.7B` writes a word type, a route and an English image-search query from the word plus its Vietnamese meaning.
2. DuckDuckGo/Bing image search runs through `ddgs`, with 4 parallel downloads.
3. `google/siglip2-so400m-patch16-384` ranks the candidates. The vision tower runs on CUDA and the text tower on the CPU, in fp32. A printed-word penalty is applied and the threshold is −5.0.
4. gTTS makes the EN and JA audio.
5. The pack is built, hashed, validated and auto-promoted.

Hardware: GTX 1650 4 GB, i5-10300H (4 cores / 8 threads), 15.8 GB RAM, Windows 10, Docker Desktop on WSL2 with the VM capped at 6656 MB.

Measured: on a 20-word job, "Học ngay" is ready at **264 s** and the whole job takes **366 s**. Model loads take 3–117 s, depending on host RAM pressure. Quality on 78 labelled words (good/ok/bad/none) is **52/20/2/4**.

## What round 1 already proposed (do not repeat it, build on it)

- Qwen3-1.7B as GGUF Q4_K_M through llama.cpp with a JSON grammar, kept on the GPU with the SigLIP vision tower at FP16.
- A first-batch flush: Qwen does 6 words, then SigLIP, then the rest.
- Batched SigLIP scoring, cached text embeddings and a verified-asset cache.
- A teacher-to-student pack export.
- WSL2 memory tuning.

The project's own estimate for all of this together is about 90–140 s to "Học ngay" and about **240–300 s for 20 words**. The owner finds 4–6 minutes too slow.

## The new goal

Find designs that reach the following on the same hardware:
- **"Học ngay" in ≤ 45 s.**
- **The whole 20-word job in ≤ 120 s, or ideally ≤ 60 s.**
- A **100-word job in ≤ 6 min.**

If a target is impossible, show the floor with a time budget per stage.

## Weaker machines are the main concern

The owner's laptop is probably near the top of what players have. The design must scale down, not only get faster on this laptop. Plan for these tiers:

| Tier | Example machine | Target |
|---|---|---|
| A (owner) | 16 GB RAM, GTX 1650 4 GB, 4c/8t | the goal above |
| B | 16 GB RAM, Intel/AMD iGPU or MX-class 2 GB GPU, 4c/8t | "Học ngay" ≤ 90 s, 20 words ≤ 5 min |
| C | 8 GB RAM, iGPU only, 4 cores, HDD or slow SSD | "Học ngay" ≤ 3 min, or import a pre-built pack instantly |
| D | 4–8 GB RAM, 2 cores, no virtualisation (so no Docker Desktop) | play-only: import packs, no local generation |

For each tier, answer these:
- Which stages can run locally, and on what backend? Cover CUDA, Vulkan, OpenVINO on Intel iGPU, DirectML/ONNX Runtime on any GPU, and plain CPU with AVX2.
- How long does each stage take there? Mark estimates.
- Does Docker Desktop still make sense? Docker needs WSL2, virtualisation and 8 GB RAM. If not, what native Windows runtime would replace it, such as a single llama.cpp binary, an ONNX Runtime worker or a PyInstaller bundle, and how big is the install?
- How should the game probe the hardware at start (RAM, VRAM, GPU vendor, AVX2, free disk, Docker available) and pick a profile automatically? Also, how should it fall back safely when a model fails to load or runs out of memory?
- Which ideas from the research questions below help the weak tiers most? Pre-built query tables, shipped licensed image indexes, a teacher building packs once for a whole class, and lazy audio may matter more there than faster models.
- What download and disk size per tier is acceptable? Keep the base game small and make AI components an optional download.

## Priority: much faster, with accuracy intact

The owner wants a large time cut and **no accuracy loss**. When speed and accuracy conflict, accuracy wins.
- Every tier must meet the same quality bar. A weak machine must never get worse images or queries to save time. If a tier cannot reach the bar locally, it uses pre-built or teacher-made packs, or it leaves the item as an explicit "missing", never a lower-quality pick.
- Report the accuracy evidence for every speed idea:
  - how it was measured;
  - on what kind of task;
  - the expected change in the image picks (top-1 agreement with the current ranker) and in the query/route agreement with the current Qwen output;
  - JA audio correctness, including readings and pitch.
- Prefer ideas that are exact or near-exact: caching, reuse, scheduling, batching, pre-filters with a measured false-reject rate. Rank them above ideas that change model outputs.
- For any idea that changes outputs, say how many of the 78 labelled words would need re-checking and what agreement level is safe. For example, ≥ 98% top-1 agreement with the current ranker, and every changed pick re-labelled.

## Hard constraints (same as round 1)

- Image quality on the 78-word label set must not drop: good ≥ 52, bad ≤ 2, and no new bad word.
- There are no paid APIs and no cloud inference at run time. One-off downloads at install time are fine, as are pre-built data shipped with the game, as long as their licences allow redistribution in a public repo. Name each licence.
- It must work on the tiers listed above. No GPU still works, just slower or play-only.
- Japanese stays supported.
- Validation stays.
- Missing media must stay explicit. Never invent an image or audio and present it as a found one.

## Research questions (rank answers by seconds saved per hour of work)

1. **Stage budget and critical path.**
   - From similar pipelines, estimate how 366 s probably splits: model load, Qwen generation (tokens per word), search latency, download, SigLIP, TTS.
   - Give a profiling recipe (py-spy, torch profiler, `nvidia-smi dmon`, per-stage timers) that would prove the split in one run.
2. **Remove or shrink the LLM step.**
   - Can most words skip Qwen? Options:
     - a rule or dictionary lookup (WordNet, Wiktionary/JMdict, Open Multilingual WordNet) for the word type and a query template;
     - an embedding classifier (a small sentence-embedding model plus logistic regression) trained on our labels;
     - a fine-tuned tiny model (Qwen3-0.6B, SmolLM2-135M/360M) with LoRA.
   - What accuracy should we expect on a narrow task like this, and how many labelled words would training need?
   - Can the LLM output be cut to a few tokens (enum route plus short query), with prompt/KV-cache reuse across words and speculative decoding?
3. **Pre-computed knowledge shipped with the game.**
   - Could we ship a pre-built query table for the top 5k–10k EN words and common JA words, so run time only handles the rare words?
   - Could we ship a licensed image index, with candidate images per word pre-scored offline? Look at Wikimedia Commons, Openverse and Open Images (CC BY), and check which data are redistributable.
   - How big would it be, and what licence and attribution would it need?
4. **Search and download latency.**
   - What is the real latency of DDG/Bing image search per query, and the rate limit?
   - Would many queries in parallel be safe, with HTTP/2, connection reuse, thumbnails instead of full images, early stop after k good candidates, and smaller candidate counts? Look for ways to search for the next words while the current word is still being scored.
5. **Ranking cost.**
   - How fast is SigLIP2-so400m at 384 vs 224 vs SigLIP2-base on a GTX 1650 in FP16, in images per second?
   - Can the ranking run on thumbnails? Can one batched pass cover all candidates of all words?
   - Look at ONNX Runtime CUDA and TensorRT on Turing.
   - Could a cheap pre-filter (an aspect, size and duplicate hash, or an OCR text-area check) reject most candidates before SigLIP?
6. **Whole-pipeline streaming.**
   - Design a per-word streaming DAG: LLM → search → download → rank → audio → pack-append, with bounded queues, so word 1 is ready in seconds rather than after a batch.
   - Show a timeline (Gantt-style text) for 20 words on this hardware with your best design, and give the estimated time to the 5th ready word and to the 20th.
7. **Audio.**
   - What is gTTS latency per clip, and is parallel gTTS safe?
   - Are there offline EN/JA TTS models (Piper, Kokoro-82M, MeloTTS, Style-BERT-VITS2) that run faster than real time on 4 CPU cores, and what is their JA quality?
   - Could audio be generated lazily on first play instead of in the job?
8. **Lazy or progressive packs.**
   - What does the literature or industry practice say about making the game playable with text first, then images and audio streaming in?
   - What is the learning-quality trade-off (dual coding, multimedia learning)? Cite research.
9. **AI-generated images.**
   - Treat this only as an option that the owner would have to approve. Results must be labelled as generated, never presented as found.
   - Is SD-Turbo, SDXL-Turbo, SDXS or a 1-step LCM model at 512 px feasible on 4 GB? Give the seconds per image, licences and quality risks for vocabulary teaching. Note the licence limits of each model.

## Output format

1. A one-paragraph summary: the lowest realistic time to "Học ngay" and for 20 and 100 words, and the design that gets there.
1b. A tier matrix (A–D) with these columns: what runs locally | backend | estimated time to "Học ngay" and for 20 words | install size | RAM peak | fallback.
2. A table with these columns: idea | seconds saved (20 words) | effect on "Học ngay" | does it change outputs? (no / near-exact / yes) | accuracy evidence | tiers it helps | effort (hours) | licence | sources. Rank it by seconds saved per hour of work.
3. A stage-by-stage time budget for the best design, with estimates marked.
4. For the top 3 ideas: concrete steps, library versions, flags, and a minimal Python sketch.
5. An offline experiment plan: what to measure on the 78-word label set and a 20-word timing workbook, with pass/fail thresholds.
6. Risks and unknowns, keeping what the sources prove separate from what you estimate.

Do not suggest cloud GPUs, paid APIs, or dropping Japanese.
