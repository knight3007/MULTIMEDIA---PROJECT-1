"""Offline tests for image pipeline v2 policy and runner (mocked Qwen, search, download, SigLIP)."""
import json
import shutil
import tempfile
import time
from threading import Event
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from PIL import Image

import image_pipeline_v2 as pipeline
import visual_query_policy as policy
from query_generator import QueryGenerationError

ROOT = Path(__file__).resolve().parents[1]


class FakeGenerator:
    batch_size = 2

    def __init__(self, answers):
        self.answers = answers  # word -> list of raw outputs (first, retry)
        self.calls = []

    def _load(self):
        pass

    def raw(self, _generator, words, correction):
        self.calls.append((tuple(words), correction is not None))
        return [(self.answers[w].pop(0), True) for w in words]


class PolicyTests(unittest.TestCase):
    def test_selection_prompt_and_confidence_gate(self):
        self.assertEqual(policy.selection_prompt("bank", " river edge "), "a photo of a bank, river edge")
        self.assertEqual(policy.selection_prompt("bank", " "), "a photo of a bank")
        candidates = [{"candidate_id": "low", "score": -6., "rejection": None},
                      {"candidate_id": "best", "score": -5.1, "rejection": None}]
        rejected = policy.propose(candidates, min_score=-5.)
        self.assertEqual((rejected["status"], rejected["reason"], rejected["proposed_candidate_id"],
                          rejected["alternatives"]), ("NO_SUITABLE_IMAGE", "LOW_CONFIDENCE", None, ["best", "low"]))
        self.assertEqual(policy.propose(candidates, min_score=-5.1)["proposed_candidate_id"], "best")

    def test_hints_survive_copied_example_retry(self):
        gen = FakeGenerator({"thunder": ["ABSTRACT | family on beach vacation illustration",
                                         "ABSTRACT | storm with lightning illustration"]})
        calls = []

        def raw(generator, words, correction, hints=None):
            calls.append((words, correction, hints))
            return gen.raw(generator, words, correction)

        result = policy.classify_words(["thunder"], gen, raw_fn=raw,
                                       hints=[{"meaning": "storm sound", "japanese": "雷", "vietnamese": "sấm"}])
        self.assertEqual(result[0].query, "storm with lightning illustration")
        self.assertEqual(calls[0][2], calls[1][2])
        self.assertIn("copies a prompt example", calls[1][1])

    def test_hint_lines_in_qwen_user_message(self):
        messages = []

        class Tokenizer:
            pad_token_id = 0
            eos_token_id = 1

            def apply_chat_template(self, rows, **kwargs):
                messages.append(rows[1]["content"])
                return "prompt"

            def __call__(self, texts, **kwargs):
                import torch
                return {"input_ids": torch.tensor([[1]])}

            def decode(self, tokens, **kwargs):
                return "CONCRETE | bank place"

        import torch
        gen = SimpleNamespace(tokenizer=Tokenizer(), _input_device=lambda: "cpu", torch=torch,
                              model=SimpleNamespace(generation_config=SimpleNamespace(eos_token_id=1),
                                                    generate=lambda **kwargs: torch.tensor([[1, 1]])))
        policy.generate_typed_raw(gen, ["bank"], "retry", hints=[{"meaning": "river edge", "japanese": "岸", "vietnamese": None}])
        self.assertEqual(messages, ["Input: bank\nMeaning: river edge\nJapanese: 岸\n\nretry"])

    def test_routes_and_query_styles(self):
        cases = {
            "CONCRETE | pear fruit": ("pear", "PHOTO", "pear fruit"),
            "ACTION | person cooking food": ("cook", "ICON", "person cooking food icon"),
            "STATE | tired person yawning icon": ("tired", "ICON", "tired person yawning icon"),
            "TIME | night sky moon icon": ("night", "SCENE", "night sky moon illustration"),
            "ABSTRACT | person bright idea illustration": ("idea", "SCENE", "person bright idea illustration"),
        }
        for raw, (word, route, query) in cases.items():
            with self.subTest(raw=raw):
                typed = policy.parse_typed_output(word, raw)
                self.assertEqual((typed.route, typed.query), (route, query))

    def test_connector_is_curated_without_query(self):
        typed = policy.parse_typed_output("although", "CONNECTOR | none")
        self.assertEqual((typed.route, typed.query), ("CURATE", None))

    def test_rejects_malformed_and_unknown_output(self):
        for raw in ("pear fruit", "FRUIT | pear", "CONCRETE | apple icon", "CONCRETE | red fruit", "A | b | c",
                    "ACTION | action"):
            with self.subTest(raw=raw), self.assertRaises(QueryGenerationError):
                policy.parse_typed_output("apple" if "CONCRETE" in raw else "buy", raw)

    def test_concrete_with_non_physical_class_is_rejected_for_retry(self):
        for raw in ("CONCRETE | swim action", "CONCRETE | project abstract", "CONCRETE | work activity",
                    "CONCRETE | business organization"):
            with self.subTest(raw=raw), self.assertRaisesRegex(QueryGenerationError, "not a physical noun"):
                policy.parse_typed_output(raw.split("|")[1].split()[0], raw)
        self.assertEqual(policy.parse_typed_output("mountain", "CONCRETE | mountain natural feature").route, "PHOTO")

    def test_digits_punctuation_and_meta_words_are_stripped(self):
        self.assertEqual(policy.parse_typed_output("always", "TIME | calendar with 12 o'clock marked").query,
                         "calendar with clock marked illustration")
        self.assertEqual(policy.parse_typed_output("database", "ABSTRACT | screen showing data organization").query,
                         "screen data organization illustration")

    def test_collision_prone_tokens_are_stripped(self):
        self.assertEqual(policy.parse_typed_output("buy", "ACTION | person buy action").query, "person buy icon")
        self.assertEqual(policy.parse_typed_output("write", "ACTION | person writing text letters").query,
                         "person writing icon")

    def test_classify_retries_once_then_fails(self):
        gen = FakeGenerator({"cook": ["cook", "ACTION | person cooking"], "bad": ["x", "y"]})
        self.assertEqual(policy.classify_words(["cook"], gen, raw_fn=gen.raw)[0].query, "person cooking icon")
        self.assertEqual(gen.calls[-1], (("cook",), True))
        with self.assertRaises(QueryGenerationError):
            policy.classify_words(["bad"], gen, raw_fn=gen.raw)

    def test_typed_prompt_examples_avoid_benchmark_words(self):
        benchmark = set((ROOT / "data/vocabulary/en.txt").read_text(encoding="utf-8").split())
        examples = {line.split(":", 1)[1].strip() for line in policy.TYPED_PROMPT.splitlines() if line.startswith("Input:")}
        self.assertEqual(examples & benchmark, set())

    def test_technical_rejection(self):
        tmp = Path(self.enterContext(tempfile.TemporaryDirectory()))
        black, tiny, good, checker = (tmp / f"{n}.jpg" for n in ("black", "tiny", "good", "checker"))
        Image.new("RGB", (300, 300), (0, 0, 0)).save(black)
        Image.new("RGB", (60, 300), (200, 30, 30)).save(tiny)
        img = Image.new("RGB", (300, 300), (255, 255, 255))
        img.paste((200, 30, 30), (80, 80, 220, 220))
        img.save(good)
        board = Image.new("RGB", (320, 320))
        for y in range(0, 320, 10):
            for x in range(0, 320, 10):
                board.paste((204, 204, 204) if (x // 10 + y // 10) % 2 else (255, 255, 255), (x, y, x + 10, y + 10))
        board.save(checker)
        self.assertIn("near-uniform", policy.technical_rejection(black))
        self.assertIn("too small", policy.technical_rejection(tiny))
        self.assertIn("checkerboard", policy.technical_rejection(checker))
        self.assertIsNone(policy.technical_rejection(good))

    def test_proposal_skips_rejected_and_reports_no_suitable(self):
        cands = [{"candidate_id": "a", "score": 9.0, "rejection": "near-uniform"},
                 {"candidate_id": "b", "score": 2.0, "rejection": None},
                 {"candidate_id": "c", "score": 5.0, "rejection": None}]
        proposal = policy.propose(cands)
        self.assertEqual((proposal["proposed_candidate_id"], proposal["alternatives"]), ("c", ["b"]))
        self.assertEqual(proposal["review_status"], "needs_review")
        self.assertEqual(policy.propose(cands[:1])["status"], "NO_SUITABLE_IMAGE")


class RunnerTests(unittest.TestCase):
    def test_photo_query_drops_trailing_place_class(self):
        self.assertEqual(policy.style_query("river", "PHOTO", "river place"), "river")
        self.assertEqual(policy.style_query("tent", "PHOTO", "tent place"), "tent")
        self.assertEqual(policy.style_query("place", "PHOTO", "place"), "place")
        self.assertEqual(policy.style_query("pear", "PHOTO", "pear fruit"), "pear fruit")

    def test_photo_search_query_and_qwen_provenance(self):
        typed = policy.TypedQuery("bucket", "CONCRETE", "PHOTO", "bucket container")
        self.assertEqual(policy.search_query(typed, False), "bucket")
        self.assertEqual(policy.search_query(typed, True), "bucket container")
        for sense, expected in ((None, "bucket"), ("water vessel", "bucket container")):
            queries = []
            item = {**self.item, "english": "bucket", "target_sense": sense}
            result = pipeline.fetch_item(item, self.tmp, typed=typed,
                                         search=lambda query, **kw: queries.append(query) or SimpleNamespace(candidates=[], raw_count=0))
            self.assertEqual((queries, result["query"], result["qwen_query"]),
                             ([expected], expected, "bucket container"))

    def test_text_penalty_demotes_candidate_that_reads_as_the_printed_word(self):
        fetched = {"_fetched": True, "english": "throw", "target_sense": None, "query": "throw",
                   "candidates": [{"candidate_id": "badge", "status": "DOWNLOADED", "rejection": None, "raw_path": "a", "score": None},
                                  {"candidate_id": "picture", "status": "DOWNLOADED", "rejection": None, "raw_path": "b", "score": None}]}
        # selection, five noise rows, then the printed-word row: the badge matches its printed word better than the picture.
        matrix = [[2., 1.], *[[0., 0.]] * 5, [2.5, -6.]]
        result = pipeline.score_item(fetched, SimpleNamespace(score_matrix=lambda texts, paths: matrix))
        self.assertEqual(result["proposed_candidate_id"], "picture")
        self.assertEqual([(c["text_logit"], c["score"]) for c in result["candidates"]], [(2.5, 0.5), (-6., 1.)])

    def test_v12_noise_adjustment_changes_choice_and_rejects_low_confidence(self):
        fetched = {"_fetched": True, "english": "bucket", "target_sense": "water vessel", "query": "bucket container",
                   "candidates": [{"candidate_id": "query-winner", "status": "DOWNLOADED", "rejection": None,
                                   "raw_path": "a", "score": None},
                                  {"candidate_id": "selection-winner", "status": "DOWNLOADED", "rejection": None,
                                   "raw_path": "b", "score": None}]}
        def matrix(texts, paths):
            self.assertEqual(texts[0], "a photo of a bucket, water vessel")
            self.assertEqual(len(texts), 7)
            self.assertEqual(texts[-1], 'the word "bucket" written in big letters')
            self.assertEqual(paths, [Path("a"), Path("b")])
            return [[10., 8.], [12., 0.], [0., 0.], [0., 0.], [0., 0.], [0., 0.], [0., 0.]]
        result = pipeline.score_item(fetched, SimpleNamespace(score_matrix=matrix))
        self.assertEqual(result["proposed_candidate_id"], "selection-winner")
        self.assertEqual([(c["selection_logit"], c["noise_logit"], c["score"]) for c in result["candidates"]],
                         [(10., 12., 4.), (8., 0., 8.)])
        low = pipeline.score_item({**fetched, "candidates": [{**fetched["candidates"][0], "score": None}]},
                                  SimpleNamespace(score_matrix=lambda texts, paths: [[-6.]] + [[0.]] * 6))
        self.assertEqual((low["status"], low["reason"], low["alternatives"]),
                         ("NO_SUITABLE_IMAGE", "LOW_CONFIDENCE", ["query-winner"]))

    def setUp(self):
        self.tmp = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.item = {"item_id": "item-1", "english": "cook", "japanese": "りょうりする", "vietnamese": "nấu ăn"}

    def fake_download(self, url, destination, **_):
        colour = {"u1": (0, 0, 0), "u2": (30, 120, 200), "u3": (200, 60, 20)}[url]
        img = Image.new("RGB", (240, 240), (255, 255, 255))
        if url != "u1":
            img.paste(colour, (40, 40, 200, 200))
        else:
            img = Image.new("RGB", (240, 240), colour)
        img.save(destination, format="PNG")

    def test_end_to_end_with_mocks(self):
        typed = policy.TypedQuery("cook", "ACTION", "ICON", "person cooking food icon")
        batch = SimpleNamespace(raw_count=3, candidates=[{"image_url": u, "source_page_url": "p", "title": u} for u in ("u1", "u2", "u3")])
        searched = []
        scorer = SimpleNamespace(score_matrix=lambda texts, paths: [[float(i) for i, _ in enumerate(paths)]] + [[0.] * len(paths) for _ in texts[1:]])
        import imagecollector
        result = pipeline.process_item(self.item, self.tmp, typed=typed, scorer=scorer, approved={},
                                       search=lambda q, **kw: searched.append((q, kw)) or batch,
                                       download=self.fake_download, normalize=imagecollector.normalize_image_to_jpeg)
        self.assertEqual(searched[0][0], "person cooking food icon")
        self.assertEqual(searched[0][1]["retries"], 2)
        self.assertEqual(result["status"], "PROPOSED")
        self.assertIn("near-uniform", result["candidates"][0]["rejection"])
        self.assertEqual(result["proposed_candidate_id"], "item-1-03")
        self.assertEqual(result["review_status"], "needs_review")
        self.assertEqual(searched[0][1]["region"], "us-en")
        self.assertEqual(len(searched), 1, "a found image needs no retry")

    def test_no_suitable_image_retries_the_bare_word_once(self):
        import imagecollector
        typed = policy.TypedQuery("cook", "STATE", "ICON", "person shaking head in confusion icon")
        batch = SimpleNamespace(raw_count=2, candidates=[{"image_url": u, "source_page_url": "p", "title": u} for u in ("u2", "u3")])
        searched = []
        deps = dict(search=lambda q, **kw: searched.append(q) or batch, download=self.fake_download,
                    normalize=imagecollector.normalize_image_to_jpeg)
        # first search: every candidate below the threshold; the bare-word retry passes
        scores = iter([[-9., -8.], [3., 1.]])
        scorer = SimpleNamespace(score_matrix=lambda texts, paths: [next(scores)] + [[0., 0.]] * (len(texts) - 1))
        result = pipeline.process_item(self.item, self.tmp, typed=typed, scorer=scorer, approved={}, **deps)
        self.assertEqual(searched, ["person shaking head in confusion icon", "cook"])
        self.assertEqual((result["status"], result["query"], result["query_strategy"]), ("PROPOSED", "cook", "retry_bare_word"))
        self.assertEqual((result["word_type"], result["route"], result["first_attempt"]["status"]), ("STATE", "ICON", "NO_SUITABLE_IMAGE"))
        # The runner rejects a proposal outside image_candidates/<item_id>/ (live run 2026-12-01 stopped on this).
        self.assertTrue(Path(result["candidates"][0]["jpeg_path"]).is_relative_to(self.tmp / "item-1" / "retry"))
        self.assertTrue((self.tmp / "item-1" / "01.jpg").exists(), "first-attempt files are kept")
        # a retry that also fails stays explicit, and a bare-word query is never retried
        searched.clear()
        scorer = SimpleNamespace(score_matrix=lambda texts, paths: [[-9., -8.]] + [[0., 0.]] * (len(texts) - 1))
        failed = pipeline.process_item(self.item, self.tmp, typed=typed, scorer=scorer, approved={}, **deps)
        self.assertEqual((failed["status"], len(searched)), ("NO_SUITABLE_IMAGE", 2))
        searched.clear()
        bare = policy.TypedQuery("cook", "CONCRETE", "PHOTO", "cook")
        pipeline.process_item(self.item, self.tmp, typed=bare, scorer=scorer, approved={}, **deps)
        self.assertEqual(searched, ["cook"])
        # a word the query contract rejects ("you" is banned) keeps the explicit result instead of raising (live A/B)
        searched.clear()
        phrase = {**self.item, "english": "thank you"}
        social = policy.TypedQuery("thank you", "SOCIAL", "ICON", "person giving thanks icon")
        kept = pipeline.process_item(phrase, self.tmp, typed=social, scorer=scorer, approved={}, **deps)
        self.assertEqual((kept["status"], searched), ("NO_SUITABLE_IMAGE", ["person giving thanks icon"]))

    def test_prefetched_result_scores_like_inline_fetch(self):
        typed = policy.TypedQuery("cook", "ACTION", "ICON", "person cooking food icon")
        batch = SimpleNamespace(raw_count=3, candidates=[{"image_url": u, "source_page_url": "p", "title": u} for u in ("u1", "u2", "u3")])
        scorer = SimpleNamespace(score_matrix=lambda texts, paths: [[float(i) for i, _ in enumerate(paths)]] + [[0.] * len(paths) for _ in texts[1:]])
        import imagecollector
        deps = dict(search=lambda q, **kw: batch, download=self.fake_download, normalize=imagecollector.normalize_image_to_jpeg)
        inline = pipeline.process_item(self.item, self.tmp, typed=typed, scorer=scorer, approved={}, **deps)
        fetched = pipeline.fetch_item(self.item, self.tmp, typed=typed, **deps)
        prefetched = pipeline.process_item(self.item, self.tmp, typed=typed, scorer=scorer, approved={}, prefetched=fetched)
        strip = lambda r: {k: v for k, v in r.items() if k not in {"started_at", "finished_at"}}
        self.assertEqual(strip(prefetched), strip(inline))
        self.assertNotIn("_fetched", prefetched)

    def test_connector_and_search_failure_never_produce_images(self):
        curated = pipeline.process_item(self.item, self.tmp, typed=policy.TypedQuery("cook", "CONNECTOR", "CURATE", None), approved={})
        self.assertEqual((curated["status"], curated["candidates"]), ("NEEDS_CURATION", []))

        def boom(*_, **__):
            raise RuntimeError("timeout")
        failed = pipeline.process_item(self.item, self.tmp, typed=policy.TypedQuery("cook", "ACTION", "ICON", "x icon"),
                                       approved={}, search=boom)
        self.assertEqual(failed["status"], "SEARCH_FAILED")

    def test_downloads_finish_out_of_order_but_candidates_keep_rank(self):
        third_done = Event()
        calls = []
        scored = []
        batch = SimpleNamespace(raw_count=3, candidates=[{"image_url": f"u{i}"} for i in range(1, 4)])

        def download(url, destination, **settings):
            calls.append((url, settings))
            if url == "u1":
                self.assertTrue(third_done.wait(2))
            if url == "u2":
                raise ValueError("bad download")
            destination.write_bytes(url.encode())
            if url == "u3":
                third_done.set()

        def normalize(raw, jpeg):
            jpeg.write_bytes(raw.read_bytes())

        def score_matrix(texts, paths):
            scored.extend(paths)
            return [[float(i) for i in range(len(paths))]] + [[0.] * len(paths) for _ in texts[1:]]

        with patch.object(policy, "technical_rejection", return_value=None):
            result = pipeline.process_item(self.item, self.tmp,
                typed=policy.TypedQuery("cook", "ACTION", "ICON", "icon"), approved={},
                search=lambda *args, **kwargs: batch, download=download, normalize=normalize,
                scorer=SimpleNamespace(score_matrix=score_matrix))
        candidates = result["candidates"]
        self.assertEqual([c["retrieval_rank"] for c in candidates], [1, 2, 3])
        self.assertEqual([c["status"] for c in candidates], ["DOWNLOADED", "DOWNLOAD_FAILED", "DOWNLOADED"])
        self.assertEqual(candidates[1]["error"], "ValueError: bad download")
        self.assertEqual(sorted(url for url, _ in calls), ["u1", "u2", "u3"])
        self.assertTrue(all(settings == pipeline.DOWNLOAD_SETTINGS for _, settings in calls))
        self.assertEqual([path.name for path in scored], ["01.img", "03.img"])

    def test_slow_download_is_skipped_after_the_word_deadline(self):
        batch = SimpleNamespace(raw_count=2, candidates=[{"image_url": "fast"}, {"image_url": "stuck"}])
        release, late_done = Event(), Event()

        def download(url, destination, **settings):
            if url == "stuck":
                release.wait(5)   # a host that never answers in time
                late_done.set()
                raise TimeoutError("late")
            destination.write_bytes(url.encode())

        def normalize(raw, jpeg):
            jpeg.write_bytes(raw.read_bytes())

        started = time.monotonic()
        with patch.object(pipeline, "DOWNLOAD_DEADLINE_SECONDS", 0.3), patch.object(policy, "technical_rejection", return_value=None):
            fetched = pipeline.fetch_item(self.item, self.tmp, typed=policy.TypedQuery("cook", "ACTION", "ICON", "icon"),
                                          search=lambda *args, **kwargs: batch, download=download, normalize=normalize)
        elapsed = time.monotonic() - started
        release.set()
        late_done.wait(5)   # let the late thread finish before tearDown removes the folder
        time.sleep(0.2)
        self.assertLess(elapsed, 2)
        self.assertEqual([c["status"] for c in fetched["candidates"]], ["DOWNLOADED", "DOWNLOAD_FAILED"])
        self.assertTrue(fetched["candidates"][1]["error"].startswith("DownloadDeadline"))
        self.assertEqual(fetched["candidates"][1]["candidate_id"], f"{self.item['item_id']}-02")

    def test_approved_registry_reuse_carries_restriction(self):
        registry = json.loads((ROOT / "data/vocabulary/approved_images_v1.json").read_text(encoding="utf-8"))
        approved = {e["lookup_key"]: e for e in registry["entries"]}
        self.assertEqual(len(approved), 100)
        because = next(e for e in registry["entries"] if e["english"] == "because")
        item = {"item_id": "x", "english": "Because ", "japanese": because["japanese"], "vietnamese": because["vietnamese"]}
        result = pipeline.process_item(item, self.tmp, approved=approved)
        self.assertEqual(result["status"], "APPROVED_REUSE")
        self.assertEqual(result["usage_restriction"], "INTERNAL_ONLY_TEMPORARY")
        other = dict(item, vietnamese="vì")
        with self.assertRaises(AttributeError):  # no match -> needs generator; proves no text-only reuse
            pipeline.process_item(other, self.tmp, approved=approved, generator=None)


class FreezeTests(unittest.TestCase):
    """D-021: pipeline v2 is frozen. Changing a frozen file needs a new owner decision and POLICY_VERSION."""
    MANIFEST = ROOT / "reports/image_pipeline_experiments/PIPELINE_V2_VALIDATION/freeze_manifest.json"
    RUNTIME = ["collect data script/visual_query_policy.py", "collect data script/image_pipeline_v2.py",
               "collect data script/imagecollector.py", "collect data script/image_scorer.py",
               "collect data script/query_generator.py", "data/vocabulary/approved_images_v1.json"]

    def test_frozen_files_match_freeze_manifest(self):
        import hashlib
        manifest = json.loads(self.MANIFEST.read_text(encoding="utf-8"))
        self.assertEqual(manifest["status"], "FROZEN")
        self.assertEqual(manifest["policy_version"], policy.POLICY_VERSION)
        self.assertEqual(hashlib.sha256(policy.TYPED_PROMPT.encode("utf-8")).hexdigest(), manifest["final_prompt_sha256"])
        for path in self.RUNTIME:
            with self.subTest(path=path):
                self.assertEqual(hashlib.sha256((ROOT / path).read_bytes()).hexdigest(), manifest["files"][path])


if __name__ == "__main__":
    unittest.main()
