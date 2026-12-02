# Deep Research prompt: faster, lighter AI pipeline for Word Orbit (paste into ChatGPT Deep Research)

Prepared 2026-12-01 from the project docs (`docs/DOCKER_PIPELINE.md`, `docs/EXCEL_FULL_PIPELINE.md`, `docs/agent/DECISIONS.md` D-021, D-062 to D-069, `docs/agent/TASKS.md` R-001 to R-003). The game milestone before this phase is kept as git tag `r004-s10`.

---

You are a senior ML-systems engineer who specialises in running small models on consumer hardware. Do deep research on the web and answer in **Vietnamese**. Keep model names, library names, flags, version numbers and URLs in their original form. Cite a source for every number you quote, and mark any figure you estimate yourself as an estimate.

## The product

- "Word Orbit" is a desktop vocabulary game (English/Japanese → Vietnamese) built in Unity 6 for Windows. It is a university project, and the repository is public.
- A teacher imports an Excel word list. A local AI pipeline in Docker then makes a "Content Pack":
  - one image per word;
  - English and Japanese audio;
  - validation reports.
- The game reads the pack. Players can start studying ("Học ngay") as soon as 5 words are ready, while the job keeps running.
- Everything runs on the player's own PC. There are no paid APIs and no cloud GPU at run time.

## Current pipeline (per word)

1. **Query generation:** `Qwen/Qwen3-1.7B` (transformers 5.17, torch 2.14, fp16, `device_map="auto"`) reads the word and its meaning. It returns a word type (CONCRETE / ACTION / STATE / ABSTRACT…), a route and an image-search query. The prompt rules and route rules are tuned and validated on 78 labelled words.
2. **Image search:** DuckDuckGo images through `ddgs` 9.16, falling back to Bing. 4 parallel candidate downloads. Search and download for word N run on a background thread while Qwen classifies word N+1.
3. **Image scoring:** `google/siglip2-so400m-patch16-384` ranks the candidates against text prompts.
   - The vision tower runs on CUDA and the text tower on the CPU, in fp32.
   - A printed-word penalty prompt reduces images that just show the word as text.
   - Threshold −5.0.
4. **Audio:** gTTS for EN and JA (network). Runs on a 2-thread background pool.
5. **Pack:** build, hash, validate and auto-promote. The first 5 ready words give a partial pack, which grows by 2 words at a time.

**Model order constraint:** only one model sits on the GPU at a time. SigLIP loads only after Qwen has finished every word and been freed.

## Hardware and runtime (the target machine is the owner's laptop)

- GPU: NVIDIA GeForce GTX 1650 with **4 GB** VRAM (Turing, no bf16 and no FP8; driver 617).
- CPU: Intel Core i5-10300H (4 cores / 8 threads).
- RAM: 15.8 GB. NVMe SSD.
- Windows 10 Home with Docker Desktop on WSL2.
  - The VM is capped at 6656 MB (`.wslconfig`) with `autoMemoryReclaim=dropCache`.
  - Docker starts on demand (about 7 s) and stops after 5 idle minutes.
- Image: `python:3.14-slim-bookworm` plus pip wheels.
  - Two compose services: `pipeline` (CPU) and `pipeline-gpu` (CUDA when available).
  - Models live in a named Docker volume (`wo_hf`), which loads about 3× faster than a Windows bind mount.

## Measured facts (from the project logs)

- **20-word job:** "Học ngay" ready at **264 s**, whole job **366 s**. Học ngay waits for Qwen to finish every word.
- **Qwen alone does not fit in 4 GB VRAM.** Part of it spills to the CPU, so there is no room for SigLIP at the same time.
  - RAM use: Qwen about 3.8 GB, SigLIP about 4.3 GB.
  - Largest measured job peak: 5.0 GB inside the VM. The host once fell to 0.1 GB free.
- **Loads:**
  - Cold, from NVMe: Qwen 3 s, SigLIP 13 s.
  - Under host RAM pressure (VM page cache holding about 6.8 GB): re-reading Qwen took **117 s**.
  - The owner's first UI import loaded Qwen in 60 s.
  - Each run reads about 5 GB from the VM disk. The CPU stays under about 3 of 8 cores.
- **Things already tried:**
  - Batching several words per Qwen call: rejected earlier, needs an A/B on the 78 labelled words.
  - Delaying TTS until Qwen is loaded: no gain, reverted.
  - SigLIP text tower on CPU: same top-1 on 6/6 words, logit difference ≤ 0.02.
- **Quality on 78 labelled words** (image good / ok / bad / none): **52 / 20 / 2 / 4**. Known weak spots:
  - Text-heavy picks: borrow, fragile, quiet, laugh.
  - Wrong picks: empty, ancient.
  - Qwen query failures on some single words: dive, match, knit.

## Hard constraints

- Do not lower image quality on the 78-word label set. Any change must be measurable against it: good ≥ 52, bad ≤ 2.
- No paid APIs and no cloud inference at run time. Model downloads at install time are fine. Prefer licences that allow redistribution in a public academic repo, and name each licence.
- Must run on 4 GB VRAM / 16 GB RAM Windows laptops through Docker Desktop. A CPU-only fallback must still work, even if it is slower.
- Keep validation and quality checks. Do not fabricate missing images or audio.
- Japanese must keep working (Qwen reads JA meanings; audio is JA).

## What to research (answer each, ranked by expected gain per hour of work)

1. **Fit both models, or make swaps cheap.**
   - Quantisation options for Qwen3-1.7B on a Turing 4 GB GPU, with their real quality impact on short structured classification and query writing:
     - bitsandbytes 4-bit / 8-bit;
     - GPTQ, AWQ;
     - GGUF via llama.cpp / llama-cpp-python with CUDA;
     - ONNX Runtime GenAI, CTranslate2, ExLlamaV2.
   - Will a quantised Qwen fit fully in VRAM next to SigLIP2-so400m?
   - What are SigLIP2's VRAM needs in fp16? Turing fp16 is supported, but check for any numerical issues.
2. **A smaller or better model for the Qwen step.** Compare:
   - Qwen3-0.6B, Qwen2.5-1.5B-Instruct, Gemma 3 1B / 270M, Phi-4-mini, SmolLM3, Llama 3.2 1B;
   - or a fine-tuned or distilled tiny model, since the task is narrow: classify the word type and write a short English image query from a word plus its Vietnamese meaning, EN or JA source.
   - Could constrained decoding / JSON grammar (outlines, xgrammar, llama.cpp grammars) remove the parse failures?
3. **A cheaper image ranker with the same picks.** Compare:
   - SigLIP2 base / so400m at lower resolution (224);
   - MobileCLIP / MobileCLIP2, OpenCLIP small models, EVA-CLIP;
   - ONNX / TensorRT export of SigLIP2;
   - caching text embeddings;
   - batching all candidates of many words in one forward pass.
4. **The serving pattern:**
   - A persistent model-server container (for example llama.cpp server or vLLM-lite on Windows/WSL2) against load-per-job.
   - The first-batch-flush plan, in which Qwen does 6 words, then a swap to SigLIP so Học ngay arrives early, then a swap back.
   - Pipelining Qwen and SigLIP on CPU and GPU at the same time.
   - Which gives the earliest "5 ready words" on this hardware? Estimate the time to 5 ready words and the total for 20 words.
5. **Docker Desktop / WSL2 tuning for model-heavy jobs on 16 GB Windows laptops:**
   - `.wslconfig` memory, swap and `autoMemoryReclaim` modes;
   - sparse VHD; page-cache behaviour;
   - GPU passthrough limits (`--gpus`);
   - image size reduction (CUDA wheels, slim layers, multi-stage builds);
   - cold-start time;
   - safetensors with mmap, and `low_cpu_mem_usage`.
   - Explain why a re-read under memory pressure can take 117 s, and how to avoid it.
6. **Search and audio:**
   - Is DDG/Bing scraping stable enough? Name free, licence-friendly alternatives (Openverse, Wikimedia Commons API, Pixabay/Unsplash free tiers) and their rate limits and licences.
   - Name an offline TTS that could replace gTTS for EN and JA and runs on CPU in real time, for example Piper, Kokoro or Coqui XTTS, with JA voice quality and licences.
7. **Fixing text-heavy picks:**
   - Query rules or negative prompts;
   - an OCR filter (PaddleOCR / RapidOCR / EasyOCR cost on CPU);
   - more candidates.

## Output format

1. A one-paragraph summary of the best path.
2. A ranked table: option | expected time to 5 ready words | expected total for 20 words | VRAM | RAM | quality risk | effort (hours) | licence | sources.
3. For the top 3 options: concrete steps, library versions, flags, and a minimal code sketch in Python with transformers or llama-cpp-python.
4. An experiment plan that the project can run offline: what to measure on the 78-word label set and the 20-word timing workbook, and the pass/fail thresholds.
5. Risks and unknowns, separating what the sources prove from what you estimate.

Do not suggest cloud GPUs, paid APIs, or dropping Japanese support.
