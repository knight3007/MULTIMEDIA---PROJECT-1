"""Compare frozen single-word and opt-in batched Qwen classification offline.

Per-word failures are recorded, not raised, so one rejected word does not hide the rest.
"""
import argparse
import json
import time
from pathlib import Path

import visual_query_policy as policy
from excel_multimedia_runner import classify_import_word
from query_generator import QwenQueryGenerator


def _typed(result):
    typed, fallback = result
    return {"route": typed.route, "query": typed.query, "fallback": fallback}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("words", nargs="*")
    parser.add_argument("--file", type=Path, help="UTF-8 file, one word per line")
    parser.add_argument("--batch-sizes", default="2,8", help="comma-separated batch sizes to compare")
    args = parser.parse_args(argv)
    words = args.words + ([line.strip() for line in args.file.read_text(encoding="utf-8").splitlines() if line.strip()] if args.file else [])
    if not words:
        parser.error("provide words or --file")
    sizes = [int(size) for size in args.batch_sizes.split(",")]
    generator = QwenQueryGenerator(batch_size=1)
    rows = {word: {"word": word} for word in words}
    try:
        generator._load()
        started_all = time.perf_counter()
        for word in words:
            started = time.perf_counter()
            try:
                rows[word]["single"] = _typed(classify_import_word(word, generator))
            except Exception as error:
                rows[word]["single"] = {"error": f"{type(error).__name__}: {error}"}
            rows[word]["single_seconds"] = round(time.perf_counter() - started, 2)
        single_total = time.perf_counter() - started_all
        totals = {}
        for size in sizes:
            generator.batch_size = size
            started_all = time.perf_counter()
            for start in range(0, len(words), size):
                chunk = words[start:start + size]
                try:
                    for word, typed in zip(chunk, policy.classify_words(chunk, generator)):
                        rows[word][f"batch{size}"] = {"route": typed.route, "query": typed.query}
                except Exception as error:
                    for word in chunk:  # classify_words is all-or-nothing per chunk
                        rows[word][f"batch{size}"] = {"error": f"{type(error).__name__}: {error}"[:160]}
            totals[f"batch{size}"] = round(time.perf_counter() - started_all, 2)
    finally:
        generator.close()
    for row in rows.values():
        for size in sizes:
            batch, single = row.get(f"batch{size}", {}), row["single"]
            row[f"same{size}"] = "error" not in batch and batch.get("route") == single.get("route") and batch.get("query") == single.get("query")
        print(json.dumps(row, ensure_ascii=False))
    print(json.dumps({"summary": True, "words": len(words), "single_total_seconds": round(single_total, 2), **totals,
                      **{f"same{size}": sum(row[f"same{size}"] for row in rows.values()) for size in sizes}}))


if __name__ == "__main__":
    main()
