"""OPT-001 P0: frozen-candidate replay, the accuracy gate for speed changes.

`freeze` stores the labelled candidate pools (paths, hashes, stored SigLIP logits, agent labels) as one fixture.
`check` re-runs the production scoring and proposal code (`image_pipeline_v2.score_item`) on that fixture and
prints good/ok/bad/none, so a speed change can prove it picks the same images as before:

  --mode stored   replays the stored logits through the current score/threshold code (no model, seconds)
  --mode rescore  scores the same files again with SigLIP (offline model cache, no network)
  --baseline F    compares picks (and logits for rescore) with an earlier `check` output

Nothing here searches, downloads or writes outside --out. Labels are agent labels (one rater, 2026-11-28).
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import sys
from collections import Counter, defaultdict
from pathlib import Path

import image_pipeline_v2 as pipeline
import visual_query_policy as policy

CONTAINER_ROOT = "/app/reports/EXCEL_FULL_PIPELINE_FINAL"
DEFAULT_RUN_DIRS = tuple(p for p in os.environ.get("OPT_REPLAY_RUN_DIRS", "").split(os.pathsep) if p)  # local run folders stay out of the repo
LABELS = ("g", "o", "b", "none")


def file_sha256(path: Path) -> str:
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def local_path(stored: str, run_dir: Path) -> Path:
    """Map a container path (/app/reports/.../run-X/...) to the copy beside the run folder."""
    return Path(stored.replace(CONTAINER_ROOT, str(run_dir.parent))) if stored.startswith(CONTAINER_ROOT) else Path(stored)


def find_run(name: str, run_dirs) -> Path:
    for base in run_dirs:
        if (Path(base) / name).is_dir():
            return Path(base) / name
    raise FileNotFoundError(f"run folder not found: {name}")


def freeze(rows: list[dict], run_dirs) -> dict:
    """rows: one per labelled candidate {split, word, run, rank, label, sel, n[5], t_word}."""
    pools = defaultdict(dict)
    for r in rows:
        pools[(r["split"], r["word"], r["run"])][r["rank"]] = r
    words = []
    for (split, word, run), by_rank in sorted(pools.items()):
        run_dir = find_run(run, run_dirs)
        record = next(s for s in json.loads((run_dir / "image_selection_manifest.json").read_text(encoding="utf-8"))
                      if s["english"] == word)
        # The workbook sense is only in the processing manifest; the selection prompt depends on it.
        sense = next(i.get("target_sense") for i in json.loads((run_dir / "processing_manifest.json").read_text(
            encoding="utf-8"))["items"] if i["item_id"] == record["item_id"])
        candidates = []
        for c in record["candidates"]:
            entry = {key: c.get(key) for key in ("candidate_id", "retrieval_rank", "status", "rejection")}
            labelled = by_rank.get(c["retrieval_rank"])
            if c.get("raw_path") and c["status"] == "DOWNLOADED":
                path = local_path(c["raw_path"], run_dir)
                entry.update(raw_path=str(path), raw_sha256=c.get("raw_sha256"))
            if labelled:
                entry.update(label=labelled["label"], logits={"selection": labelled["sel"], "noise": labelled["n"],
                                                             "text": labelled["t_word"]})
            candidates.append(entry)
        scored = [c for c in candidates if c["status"] == "DOWNLOADED" and not c["rejection"]]
        if any("logits" not in c for c in scored):
            continue  # a pool missing a label or logit for a scored image cannot be replayed exactly
        words.append({"split": split, "english": word, "run": run, "item_id": record["item_id"],
                      "target_sense": sense, "candidates": candidates})
    return {"fixture_version": 1, "policy_version_at_freeze": policy.POLICY_VERSION,
            "noise_prompts": len(policy.SELECTION_NOISE_PROMPTS), "words": words}


class ReplayScorer:
    """Returns the stored logits in the row order score_item asks for: selection, noise prompts, text."""

    def __init__(self, by_path: dict[str, dict]):
        self.by_path = by_path

    def score_matrix(self, texts, image_paths):
        cells = [self.by_path[str(p)] for p in image_paths]
        noise = len(texts) - 2
        if any(len(c["noise"]) != noise for c in cells):
            raise ValueError("stored logits do not match the current number of noise prompts")
        return [[c["selection"] for c in cells], *([c["noise"][i] for c in cells] for i in range(noise)),
                [c["text"] for c in cells]]


class RecordingScorer:
    """Wraps a real scorer and keeps every logit it returns, for the logit comparison."""

    def __init__(self, scorer):
        self.scorer, self.logits = scorer, {}

    def score_matrix(self, texts, image_paths):
        matrix = self.scorer.score_matrix(texts, image_paths)
        for j, path in enumerate(image_paths):
            self.logits[str(path)] = {"selection": matrix[0][j], "noise": [row[j] for row in matrix[1:-1]],
                                      "text": matrix[-1][j]}
        return matrix


def replay_word(word: dict, scorer) -> dict:
    fetched = {"_fetched": True, "item_id": word["item_id"], "english": word["english"],
               "target_sense": word.get("target_sense"),
               "candidates": [{k: v for k, v in c.items() if k in ("candidate_id", "retrieval_rank", "status",
                                                                   "rejection", "raw_path")} for c in word["candidates"]]}
    result = pipeline.score_item(fetched, scorer)
    pick = result.get("proposed_candidate_id")
    chosen = next((c for c in word["candidates"] if c["candidate_id"] == pick), None)
    return {"english": word["english"], "split": word["split"], "status": result["status"], "pick": pick,
            "label": chosen.get("label", "-") if chosen else "none",
            "score": next((c["score"] for c in result["candidates"] if c["candidate_id"] == pick), None)}


def check(fixture: dict, mode: str, scorer=None, verify_hashes: bool = True) -> dict:
    problems = []
    if verify_hashes:
        for word in fixture["words"]:
            for c in word["candidates"]:
                if c.get("raw_path"):
                    path = Path(c["raw_path"])
                    if not path.exists() or file_sha256(path) != c["raw_sha256"]:
                        problems.append(f"{word['english']} rank {c['retrieval_rank']}: file missing or changed")
    if problems:
        raise ValueError("fixture files changed; replay would not be exact: " + "; ".join(problems[:5]))
    stored = {c["raw_path"]: c["logits"] for w in fixture["words"] for c in w["candidates"] if c.get("logits")}
    if mode == "stored":
        scorer = ReplayScorer(stored)
    recorder = RecordingScorer(scorer)
    words = [replay_word(word, recorder) for word in fixture["words"]]
    counts = Counter(w["label"] for w in words)
    out = {"mode": mode, "policy_version": policy.POLICY_VERSION, "words": len(words),
           "counts": {k: counts.get(k, 0) for k in LABELS}, "results": words}
    if mode == "rescore":
        out["max_logit_diff_vs_stored"] = max_logit_diff(stored, recorder.logits)
        out["logits"] = recorder.logits
    return out


def max_logit_diff(a: dict, b: dict) -> float | None:
    shared = set(a) & set(b)
    if not shared:
        return None
    return max(abs(x - y) for p in shared for x, y in zip([a[p]["selection"], *a[p]["noise"], a[p]["text"]],
                                                          [b[p]["selection"], *b[p]["noise"], b[p]["text"]]))


def compare(current: dict, baseline: dict) -> dict:
    before = {(r["split"], r["english"]): r["pick"] for r in baseline["results"]}
    changed = [f"{e} ({s})" for s, e, p in ((r["split"], r["english"], r["pick"]) for r in current["results"])
               if before.get((s, e)) != p]
    diff = {"same_picks": len(current["results"]) - len(changed), "changed_picks": changed}
    if current.get("logits") and baseline.get("logits"):
        diff["max_logit_diff_vs_baseline"] = max_logit_diff(baseline["logits"], current["logits"])
    return diff


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    sub = parser.add_subparsers(dest="command", required=True)
    f = sub.add_parser("freeze")
    f.add_argument("rows", type=Path, help="JSON with 'rows' (for example reports/OPT001_VI_CROSSCHECK/vi_logits.json)")
    f.add_argument("--run-dir", action="append", help="folder holding run-<UUID> folders (repeatable)")
    f.add_argument("--out", type=Path, required=True)
    c = sub.add_parser("check")
    c.add_argument("fixture", type=Path)
    c.add_argument("--mode", choices=("stored", "rescore"), default="stored")
    c.add_argument("--baseline", type=Path)
    c.add_argument("--out", type=Path)
    args = parser.parse_args(argv)
    if args.command == "freeze":
        rows = json.loads(args.rows.read_text(encoding="utf-8"))["rows"]
        fixture = freeze(rows, args.run_dir or DEFAULT_RUN_DIRS)
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(json.dumps(fixture, ensure_ascii=False, indent=1), encoding="utf-8")
        print(f"froze {len(fixture['words'])} words -> {args.out}")
        return 0
    fixture = json.loads(args.fixture.read_text(encoding="utf-8"))
    scorer = None
    if args.mode == "rescore":
        os.environ.setdefault("HF_HUB_OFFLINE", "1")
        from image_scorer import SiglipImageScorer
        scorer = SiglipImageScorer()
    result = check(fixture, args.mode, scorer)
    if args.baseline:
        result["vs_baseline"] = compare(result, json.loads(args.baseline.read_text(encoding="utf-8")))
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(json.dumps(result, ensure_ascii=False, indent=1), encoding="utf-8")
    summary = {k: v for k, v in result.items() if k not in ("results", "logits")}
    print(json.dumps(summary, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    sys.exit(main())
