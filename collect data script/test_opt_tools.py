import json
import tempfile
import unittest
from pathlib import Path

import excel_multimedia_runner as runner
import image_pipeline_v2
import opt_profile
import opt_replay
import visual_query_policy as policy


def logits(sel, noise=-12.0, text=-20.0):
    return {"selection": sel, "noise": [noise] * len(policy.SELECTION_NOISE_PROMPTS), "text": text}


class ReplayTests(unittest.TestCase):
    def setUp(self):
        self.dir = Path(self.enterContext(tempfile.TemporaryDirectory()))
        paths = []
        for rank in (1, 2, 3):
            path = self.dir / f"{rank:02d}.img"
            path.write_bytes(bytes([rank]) * 10)
            paths.append(path)
        cand = lambda rank, label, sel: {"candidate_id": f"w-{rank:02d}", "retrieval_rank": rank, "status": "DOWNLOADED",
                                         "rejection": None, "raw_path": str(paths[rank - 1]),
                                         "raw_sha256": opt_replay.file_sha256(paths[rank - 1]),
                                         "label": label, "logits": logits(sel)}
        self.fixture = {"words": [
            {"split": "test", "english": "cat", "item_id": "w", "target_sense": None,
             "candidates": [cand(1, "b", -4.0), cand(2, "g", 2.0),
                            {"candidate_id": "w-03", "retrieval_rank": 3, "status": "DOWNLOAD_FAILED", "rejection": None}]},
            {"split": "test", "english": "dim", "item_id": "x", "target_sense": None,
             "candidates": [cand(3, "o", -12.0)]}]}

    def test_stored_replay_uses_production_scoring_and_threshold(self):
        out = opt_replay.check(self.fixture, "stored")
        self.assertEqual(out["counts"], {"g": 1, "o": 0, "b": 0, "none": 1})
        self.assertEqual([r["pick"] for r in out["results"]], ["w-02", None], "-12.0 + 6.0 from the noise term stays under -5.0")

    def test_rescore_compares_logits_and_changed_picks(self):
        class Shifted:
            def score_matrix(self, texts, paths):
                rows = opt_replay.ReplayScorer(stored).score_matrix(texts, paths)
                rows[0] = [v + (7.0 if str(p).endswith("01.img") else 0.0) for v, p in zip(rows[0], paths)]
                return rows
        stored = {c["raw_path"]: c["logits"] for w in self.fixture["words"] for c in w["candidates"] if c.get("logits")}
        baseline = opt_replay.check(self.fixture, "stored")
        out = opt_replay.check(self.fixture, "rescore", Shifted())
        self.assertAlmostEqual(out["max_logit_diff_vs_stored"], 7.0)
        self.assertEqual(opt_replay.compare(out, baseline)["changed_picks"], ["cat (test)"])

    def test_changed_file_blocks_replay(self):
        Path(self.fixture["words"][0]["candidates"][0]["raw_path"]).write_bytes(b"edited")
        with self.assertRaises(ValueError):
            opt_replay.check(self.fixture, "stored")


class ProfileTests(unittest.TestCase):
    def test_wrappers_time_calls_keep_results_and_restore(self):
        ticks = iter(range(100))
        recorder = opt_profile.Recorder(clock=lambda: float(next(ticks)))
        original = runner.classify_import_word
        installed = opt_profile.instrument(recorder)
        try:
            self.assertIsNot(runner.classify_import_word, original)
            self.assertEqual(image_pipeline_v2.score_item({"status": "SEARCH_FAILED"}), {"status": "SEARCH_FAILED"})
            runner.classify_import_word.__wrapped__  # functools.wraps keeps the original reachable
        finally:
            opt_profile.restore(installed)
        self.assertIs(runner.classify_import_word, original)
        self.assertEqual([s["stage"] for s in recorder.spans], ["score_item"])
        summary = recorder.summary()
        self.assertEqual(summary["stages"]["score_item"]["count"], 1)
        self.assertIsNone(summary["learn_now_seconds"])
        with tempfile.TemporaryDirectory() as folder:
            opt_profile.write(recorder, Path(folder))
            self.assertEqual(len(json.loads((Path(folder) / "profile_trace.json").read_text(encoding="utf-8"))["traceEvents"]), 1)


class Ddg1Tests(unittest.TestCase):
    def test_takes_first_usable_rank_and_restores_production(self):
        import image_scorer
        import opt_ddg1
        fetched = {"_fetched": True, "english": "cat", "candidates": [
            {"candidate_id": "c-01", "retrieval_rank": 1, "status": "DOWNLOAD_FAILED", "rejection": None, "score": None},
            {"candidate_id": "c-03", "retrieval_rank": 3, "status": "DOWNLOADED", "rejection": None, "score": None},
            {"candidate_id": "c-02", "retrieval_rank": 2, "status": "DOWNLOADED", "rejection": "near-uniform", "score": None}]}
        result = opt_ddg1.ddg_rank1(fetched)
        self.assertEqual((result["status"], result["proposed_candidate_id"], result["selection_mode"]),
                         ("PROPOSED", "c-03", "ddg_rank1_experiment"))
        self.assertEqual(opt_ddg1.ddg_rank1({"_fetched": True, "english": "x", "candidates": []})["status"], "NO_SUITABLE_IMAGE")
        originals = (image_pipeline_v2.score_item, image_scorer.SiglipImageScorer, image_pipeline_v2.SEARCH_SETTINGS["page_size"])
        saved = opt_ddg1.install()
        self.assertEqual(image_pipeline_v2.SEARCH_SETTINGS["page_size"], opt_ddg1.DDG1_PAGE_SIZE)
        opt_ddg1.uninstall(saved)
        self.assertEqual((image_pipeline_v2.score_item, image_scorer.SiglipImageScorer,
                          image_pipeline_v2.SEARCH_SETTINGS["page_size"]), originals)


if __name__ == "__main__":
    unittest.main()
