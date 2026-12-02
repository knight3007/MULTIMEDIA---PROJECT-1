"""OPT-001 P0: time a real Excel import without changing the pipeline code.

Wraps the runner's stage functions from outside (same calls, same arguments, same results) and records
monotonic spans per word and stage. Writes <run>/profile_timings.json (spans plus a per-stage summary,
including "learn_now_seconds": when the first early pack was built) and <run>/profile_trace.json
(open in chrome://tracing or https://ui.perfetto.dev).

Usage (a real run is live inference and network work, so it needs the owner's OK):
  python "collect data script/opt_profile.py" words.xlsx [--resume RUN_DIR]   (same arguments as docker_pipeline.py)
  docker compose --profile gpu run --rm --entrypoint python pipeline-gpu -u "collect data script/opt_profile.py" /input/words.xlsx
"""
from __future__ import annotations

import functools
import json
import statistics
import sys
import threading
import time
from pathlib import Path

import excel_multimedia_runner as runner
import image_pipeline_v2
import imagecollector
import query_generator
import image_scorer


class Recorder:
    def __init__(self, clock=time.perf_counter):
        self.clock, self.t0, self.spans, self.lock = clock, clock(), [], threading.Lock()

    def wrap(self, owner, name: str, stage: str, label=None):
        original = getattr(owner, name)

        @functools.wraps(original)
        def timed(*args, **kwargs):
            start = self.clock()
            try:
                return original(*args, **kwargs)
            finally:
                end = self.clock()
                with self.lock:
                    self.spans.append({"stage": stage, "word": label(*args, **kwargs) if label else None,
                                       "start": round(start - self.t0, 4), "end": round(end - self.t0, 4),
                                       "thread": threading.current_thread().name})
        setattr(owner, name, timed)
        return original

    def summary(self) -> dict:
        stages = {}
        for span in self.spans:
            stages.setdefault(span["stage"], []).append(span["end"] - span["start"])
        out = {stage: {"count": len(v), "total_s": round(sum(v), 2), "p50_s": round(statistics.median(v), 3),
                       "p90_s": round(sorted(v)[max(0, int(len(v) * 0.9 + 0.5) - 1)], 3), "max_s": round(max(v), 3)}
               for stage, v in sorted(stages.items())}
        packs = sorted(s["end"] for s in self.spans if s["stage"] == "pack_promote")
        return {"wall_s": round(max((s["end"] for s in self.spans), default=0.0), 2),
                "learn_now_seconds": packs[0] if packs else None, "stages": out}

    def trace(self) -> dict:
        threads = {name: i for i, name in enumerate(sorted({s["thread"] for s in self.spans}))}
        return {"traceEvents": [{"name": s["stage"] + (f" {s['word']}" if s["word"] else ""), "ph": "X", "pid": 1,
                                 "tid": threads[s["thread"]], "ts": s["start"] * 1e6,
                                 "dur": (s["end"] - s["start"]) * 1e6} for s in self.spans]}


def word_arg(*args, **_):
    return args[0] if args and isinstance(args[0], str) else None


def item_arg(*args, **_):
    return args[0].get("english") if args and isinstance(args[0], dict) else None


def instrument(recorder: Recorder) -> list:
    """Install the wrappers; returns (owner, name, original) so tests can restore them."""
    targets = [
        (query_generator.QwenQueryGenerator, "__init__", "qwen_load", None),
        (query_generator.QwenQueryGenerator, "close", "qwen_close", None),
        (runner, "classify_import_word", "qwen_query", word_arg),
        (runner, "DICTIONARY_LOOKUP", "dictionary_lookup", word_arg),
        (imagecollector, "search_images", "search", word_arg),
        (imagecollector, "download_candidate_image", "download", None),
        (image_pipeline_v2, "fetch_item", "fetch_item", item_arg),
        (image_scorer.SiglipImageScorer, "__init__", "siglip_load", None),
        (image_scorer.SiglipImageScorer, "score_matrix", "siglip_score", None),
        (image_pipeline_v2, "score_item", "score_item", item_arg),
        (runner, "make_audio", "audio", lambda *a, **_: f"{a[0]}:{a[1]}" if len(a) > 1 else None),
        (runner, "auto_promote", "pack_promote", lambda *a, **_: Path(a[1]).name if len(a) > 1 else None),
    ]
    return [(owner, name, recorder.wrap(owner, name, stage, label)) for owner, name, stage, label in targets]


def restore(installed: list) -> None:
    for owner, name, original in reversed(installed):
        setattr(owner, name, original)


def write(recorder: Recorder, run_dir: Path) -> Path:
    path = Path(run_dir) / "profile_timings.json"
    path.write_text(json.dumps({"summary": recorder.summary(), "spans": recorder.spans}, ensure_ascii=False, indent=1),
                    encoding="utf-8")
    (Path(run_dir) / "profile_trace.json").write_text(json.dumps(recorder.trace()), encoding="utf-8")
    return path


def main(argv=None) -> int:
    """Same arguments as docker_pipeline.py, which it runs unchanged (the entry the game's job screen uses)."""
    import docker_pipeline
    recorder = Recorder()
    installed = instrument(recorder)
    installed.append((docker_pipeline, "build", recorder.wrap(docker_pipeline, "build", "review_gallery")))
    seen = {}
    original_execute = docker_pipeline.execute

    def execute(*args, **kwargs):
        seen["run_dir"] = result = original_execute(*args, **kwargs)
        return result
    docker_pipeline.execute = execute
    started = time.time()
    try:
        return docker_pipeline.main(argv)
    finally:
        docker_pipeline.execute = original_execute
        restore(installed)
        # A failed job returns no run folder; keep its timings in the newest run folder created by this job.
        fresh = [p for p in runner.OUTPUT_ROOT.glob("run-*") if p.stat().st_mtime >= started - 1]
        run_dir = (seen.get("run_dir") or (Path(argv[argv.index("--resume") + 1]) if argv and "--resume" in argv else None)
                   or max(fresh, key=lambda p: p.stat().st_ctime, default=None))
        if run_dir:
            print(f"[PROFILE] {write(recorder, run_dir)}", flush=True)
            print(f"[PROFILE] {json.dumps(recorder.summary(), ensure_ascii=False)}", flush=True)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
