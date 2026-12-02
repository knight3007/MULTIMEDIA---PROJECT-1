"""Image pipeline runner (see docs/IMAGE_PIPELINE_V2.md for its earlier policy).

Per item: approved-image reuse -> Qwen word type + query -> route
(PHOTO/ICON/SCENE search, CONNECTOR -> NEEDS_CURATION) -> download + normalize (FIX-001)
-> technical rejection -> SigLIP rank -> confidence-gated proposal, always `needs_review`.

Writes only under the given output directory. It never edits data/, the registry or the dataset.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import sys
from concurrent.futures import ThreadPoolExecutor, wait
from datetime import datetime, timezone
from pathlib import Path

import visual_query_policy as policy
from collector_common import PROJECT_ROOT, CollectionError

# v3.3: queries are English, so pin the market; "wt-wt" let the engine localise by IP (Vietnamese map pages for "desert").
SEARCH_SETTINGS = {"page_size": 7, "timeout": 20, "retries": 2, "retry_delay": 2.0, "region": "us-en"}
# Measured on four live 20-word runs: 90% of images arrive in under 2.2 s; the slow ones stall a first attempt
# until the old 20 s timeout and then load fast on retry. A 6 s attempt retries them sooner and keeps the image.
DOWNLOAD_SETTINGS = {"timeout": 6, "retries": 2, "retry_delay": 1.0}
DOWNLOAD_WORKERS = 4
# One word's downloads stop waiting after this; unfinished candidates are skipped, so one slow host (126 s seen)
# cannot hold up the queue. Scoring runs on what arrived, with the same threshold.
DOWNLOAD_DEADLINE_SECONDS = 15.0
APPROVED_REGISTRY = PROJECT_ROOT / "data" / "vocabulary" / "approved_images_v1.json"


def sha256(path: Path) -> str:
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def load_approved(path: Path = APPROVED_REGISTRY) -> dict:
    if not path.exists():
        return {}
    data = json.loads(path.read_text(encoding="utf-8"))
    return {entry["lookup_key"]: entry for entry in data["entries"]}


def reuse_approved(item: dict, approved: dict, root: Path = PROJECT_ROOT) -> dict | None:
    entry = approved.get(policy.lookup_key(item["english"], item["japanese"], item["vietnamese"]))
    if not entry:
        return None
    if sha256(root / entry["image_path"]) != entry["image_sha256"]:
        raise CollectionError(f"approved image hash mismatch for {item['english']!r}")
    return {"status": "APPROVED_REUSE", "image_path": entry["image_path"], "image_sha256": entry["image_sha256"],
            "source_vocab_id": entry["vocab_id"], "usage_restriction": entry["usage_restriction"],
            "rights": entry["rights"], "review_status": "owner_approved_quality"}


def process_item(item: dict, out_dir: Path, *, typed: policy.TypedQuery | None = None, generator=None,
                 scorer=None, approved: dict | None = None, search=None, download=None, normalize=None,
                 prefetched: dict | None = None) -> dict:
    """Process one {item_id, english, japanese, vietnamese}. Dependencies are injectable for tests.

    `prefetched` is a fetch_item result for the same item and typed query, so search and downloads can
    run while Qwen classifies later words; scoring and proposal stay identical.
    """
    reused = reuse_approved(item, approved or {})
    if reused:
        return {"item_id": item["item_id"], "english": item["english"], "policy_version": policy.POLICY_VERSION,
                "started_at": datetime.now(timezone.utc).isoformat(), **reused}
    if prefetched is None:
        if typed is None:
            typed = policy.classify_words([item["english"]], generator)[0]
        prefetched = fetch_item(item, out_dir, typed=typed, search=search, download=download, normalize=normalize)
    return retry_with_word(item, out_dir, score_item(prefetched, scorer), scorer,
                           search=search, download=download, normalize=normalize)


def retry_with_word(item: dict, out_dir: Path, result: dict, scorer, *, search=None, download=None, normalize=None) -> dict:
    """v3.3 second chance: when no candidate passes the threshold, search the bare word once.

    Covers Qwen queries that miss the word (wet -> "person shaking head in confusion icon"). The same scoring
    and threshold apply, so a weak retry still ends as NO_SUITABLE_IMAGE; the first attempt stays in the record.
    """
    if result.get("status") != "NO_SUITABLE_IMAGE" or scorer is None:
        return result
    try:
        word_query = policy.normalize_query(item["english"])
    except policy.QueryGenerationError:   # "thank you": the query contract bans "you", so there is no bare-word query
        return result
    if result.get("query") == word_query:
        return result
    typed = policy.TypedQuery(item["english"], "CONCRETE", "PHOTO", word_query)
    # Inside the item's own folder: the runner only accepts an image from image_candidates/<item_id>/.
    retried = score_item(fetch_item(item, Path(out_dir) / item["item_id"] / "retry", typed=typed, search=search,
                                    download=download, normalize=normalize), scorer)
    first = {key: result.get(key) for key in ("query", "word_type", "route", "status", "candidates")}
    return {**retried, "word_type": result.get("word_type"), "route": result.get("route"),
            "qwen_query": result.get("qwen_query"), "query_strategy": "retry_bare_word", "first_attempt": first}


def fetch_item(item: dict, out_dir: Path, *, typed: policy.TypedQuery, search=None, download=None, normalize=None) -> dict:
    """Search and download candidates for one classified item (network only, no model)."""
    import imagecollector as image
    search = search or image.search_images
    download = download or image.download_candidate_image
    normalize = normalize or image.normalize_image_to_jpeg
    result = {"item_id": item["item_id"], "english": item["english"], "target_sense": item.get("target_sense"),
              "policy_version": policy.POLICY_VERSION,
              "started_at": datetime.now(timezone.utc).isoformat()}
    result.update(word_type=typed.word_type, route=typed.route,
                  query=policy.search_query(typed, bool(item.get("target_sense"))), qwen_query=typed.query)
    if typed.route == "CURATE":
        return {**result, "status": "NEEDS_CURATION", "review_status": "needs_review", "candidates": []}
    try:
        batch = search(result["query"], page_size=SEARCH_SETTINGS["page_size"], timeout=SEARCH_SETTINGS["timeout"],
                       retries=SEARCH_SETTINGS["retries"], retry_delay=SEARCH_SETTINGS["retry_delay"],
                       region=SEARCH_SETTINGS["region"])
    except Exception as error:  # search failure is recorded, never turned into an image
        return {**result, "status": "SEARCH_FAILED", "error": f"{type(error).__name__}: {error}",
                "review_status": "needs_review", "candidates": []}
    folder = Path(out_dir) / item["item_id"]
    folder.mkdir(parents=True, exist_ok=True)
    def fetch_candidate(entry):
        rank, source = entry
        raw, jpeg = folder / f"{rank:02d}.img", folder / f"{rank:02d}.jpg"
        c = {"candidate_id": f"{item['item_id']}-{rank:02d}", "retrieval_rank": rank,
             "image_url": source.get("image_url"), "source_page_url": source.get("source_page_url"),
             "title": source.get("title"), "status": "DOWNLOAD_FAILED", "rejection": None, "score": None}
        try:
            download(source["image_url"], raw, **DOWNLOAD_SETTINGS)
            normalize(raw, jpeg)
            c.update(status="DOWNLOADED", raw_path=str(raw), raw_sha256=sha256(raw),
                     jpeg_path=str(jpeg), jpeg_sha256=sha256(jpeg), rejection=policy.technical_rejection(jpeg))
        except Exception as error:
            c["error"] = f"{type(error).__name__}: {error}"
            raw.unlink(missing_ok=True)
            jpeg.unlink(missing_ok=True)
        return c
    entries = list(enumerate(batch.candidates[:SEARCH_SETTINGS["page_size"]], 1))
    executor = ThreadPoolExecutor(max_workers=DOWNLOAD_WORKERS)
    futures = [executor.submit(fetch_candidate, entry) for entry in entries]
    finished, _ = wait(futures, timeout=DOWNLOAD_DEADLINE_SECONDS)
    executor.shutdown(wait=False, cancel_futures=True)   # a late download may still finish; it is never scored
    candidates = []
    for future, (rank, source) in zip(futures, entries):
        if future in finished:
            candidates.append(future.result())
        else:
            candidates.append({"candidate_id": f"{item['item_id']}-{rank:02d}", "retrieval_rank": rank,
                               "image_url": source.get("image_url"), "source_page_url": source.get("source_page_url"),
                               "title": source.get("title"), "status": "DOWNLOAD_FAILED", "rejection": None, "score": None,
                               "error": f"DownloadDeadline: not finished within {DOWNLOAD_DEADLINE_SECONDS:g} s"})
    return {**result, "_fetched": True, "candidates": candidates, "raw_result_count": batch.raw_count}


def score_item(fetched: dict, scorer=None) -> dict:
    """Score downloaded candidates once and build the proposal; terminal fetch results pass through."""
    if not fetched.get("_fetched"):
        return fetched
    result = {key: value for key, value in fetched.items() if key != "_fetched"}
    candidates = result["candidates"]
    usable = [c for c in candidates if c["status"] == "DOWNLOADED" and not c["rejection"]]
    if usable and scorer is not None:
        prompt = policy.selection_prompt(result["english"], result.get("target_sense"))
        result["selection_prompt"] = prompt
        text = policy.TEXT_PROMPT.format(word=result["english"])
        matrix = scorer.score_matrix([prompt, *policy.SELECTION_NOISE_PROMPTS, text],
                                     [Path(c["raw_path"]) for c in usable])
        for index, c in enumerate(usable):
            c["selection_logit"] = float(matrix[0][index])
            c["noise_logit"] = max(float(row[index]) for row in matrix[1:-1])
            c["text_logit"] = float(matrix[-1][index])
            text_penalty = policy.TEXT_WEIGHT * max(0.0, c["text_logit"] - c["selection_logit"] + policy.TEXT_MARGIN)
            c["score"] = c["selection_logit"] - policy.NOISE_WEIGHT * c["noise_logit"] - text_penalty
    proposal = policy.propose(candidates, min_score=policy.MIN_SELECTION_SCORE)
    return {**result, **proposal, "candidates": candidates, "finished_at": datetime.now(timezone.utc).isoformat()}


def run(items: list[dict], out_dir: Path) -> list[dict]:
    """Batch runner: Qwen classification first, then release Qwen before SigLIP (GPU memory)."""
    from query_generator import QwenQueryGenerator
    from image_scorer import SiglipImageScorer
    approved = load_approved()
    pending = [i for i in items if not reuse_approved(i, approved)]
    generator = QwenQueryGenerator(batch_size=2)
    try:
        typed = {t.word: t for t in policy.classify_words([i["english"] for i in pending], generator)} if pending else {}
    finally:
        generator.close()
    scorer = SiglipImageScorer() if any(t.route != "CURATE" for t in typed.values()) else None
    results = []
    for item in items:
        results.append(process_item(item, out_dir, typed=typed.get(item["english"]), scorer=scorer, approved=approved))
        (Path(out_dir) / "results.json").write_text(json.dumps(results, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return results


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("items_json", type=Path, help="JSON list of {item_id, english, japanese, vietnamese}")
    parser.add_argument("out_dir", type=Path)
    args = parser.parse_args(argv)
    items = json.loads(args.items_json.read_text(encoding="utf-8"))
    args.out_dir.mkdir(parents=True, exist_ok=True)
    os.environ.setdefault("HF_HUB_OFFLINE", "1")
    results = run(items, args.out_dir)
    for r in results:
        print(r["item_id"], r["english"], r["status"], r.get("route"), r.get("query"), r.get("proposed_candidate_id"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
