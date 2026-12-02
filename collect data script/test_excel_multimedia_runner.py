import json
import copy
import hashlib
import tempfile
import unittest
import sys
from threading import Event
from pathlib import Path
from unittest.mock import patch
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parent))
import excel_multimedia_runner as runner
from content_pack_builder import validate_pack


class DualAudioTests(unittest.TestCase):
    def test_partial_pack_at_fifth_ready_item_and_resume(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            workbook = root / "words.xlsx"
            workbook.write_bytes(b"mock")
            rows = [{"item_id": f"item-{n}", "english": f"word{n}", "japanese": f"ja{n}",
                     "vietnamese": f"vi{n}"} for n in range(6)]
            items = [{**row, "status": "pending", "image": None, "target_sense": None,
                      "stages": {"query": {}, "image_ranking": {}, "image_review": {}}, "errors": []} for row in rows]
            runner.save_json(root / "import_manifest.json", {"rows": rows, "normalized_payload_sha256": "payload", "workbook_sha256": "workbook"})
            runner.save_json(root / "processing_manifest.json", {"items": items, "pack_version": 1})
            promotions, progress = [], []
            original_save = runner.save_json

            def save(path, data):
                if path.name == "live_status.json":
                    progress.append(copy.deepcopy(data))
                original_save(path, data)

            def process(new_rows, candidate_dir, images, approved, manifest_path, on_complete=None):
                for row in new_rows:
                    images[row["item_id"]] = {"item_id": row["item_id"], "status": "PROPOSED", "candidates": []}
                    on_complete(row)

            def build(pack, destination, *args):
                destination.mkdir()
                (destination / "content_pack.json").write_text(json.dumps(pack), encoding="utf-8")

            def promote(manifest, destination):
                pack = runner.load(manifest)
                promotions.append((destination.name, [item["item_id"] for item in pack["items"]], progress[-1]["done_items"]))
                destination.mkdir()
                (destination / "content_pack.json").write_text(json.dumps(pack), encoding="utf-8")
                runner.save_json(destination / "promotion_report.json", {"source_manifest_sha256": hashlib.sha256(manifest.read_bytes()).hexdigest()})

            def source(manifest, *args):
                return {"pack_version": manifest["pack_version"], "items": copy.deepcopy(manifest["items"])}

            def audio(item_id, locale, text, run_dir, cache, *, force):
                return {"item_id": item_id, "locale": locale, "text": text, "status": "GENERATED",
                        "path": f"audio/{item_id}-{locale}.mp3", "sha256": locale, "duration_seconds": 1}

            with patch.object(runner, "validate", return_value={"valid": True, "normalized_payload_sha256": "payload"}), \
                    patch.object(runner, "check_import"), patch.object(runner, "load_approved", return_value={}), \
                    patch.object(runner, "historical_no_suitable", return_value=set()), \
                    patch.object(runner, "japanese_cache", return_value={}), \
                    patch.object(runner, "process_new_images", side_effect=process), \
                    patch.object(runner, "selected_image_candidate", return_value={"jpeg_path": "mock.jpg", "jpeg_sha256": "image", "candidate_id": "candidate"}), \
                    patch.object(runner, "make_audio", side_effect=audio), \
                    patch.object(runner, "put_asset", side_effect=lambda path, root, kind, provider: {"path": str(path), "sha256": kind}), \
                    patch.object(runner, "auto_ready_item", side_effect=lambda item, root: item["status"] == "needs_review"), \
                    patch.object(runner, "source_pack", side_effect=source), \
                    patch.object(runner, "validate_pack", return_value={"valid": True, "errors": []}), \
                    patch.object(runner, "build_pack", side_effect=build), \
                    patch.object(runner, "auto_promote", side_effect=promote), \
                    patch.object(runner, "gallery"), \
                    patch.object(runner.subprocess, "run", return_value=SimpleNamespace(stdout="mock-head")), \
                    patch.object(runner, "save_json", side_effect=save):
                runner.execute(workbook, root)
                self.assertEqual(promotions[0], ("content_pack_partial", [f"item-{n}" for n in range(5)], 4))
                self.assertEqual(promotions[1][0], "content_pack_ready")
                self.assertTrue(all(p["partial_pack"] is None for p in progress if p["done_items"] < 5))
                self.assertEqual(runner.load(root / "live_status.json"), {"partial_pack": "content_pack_partial/content_pack.json",
                    "partial_ready": 6, "done_items": 6, "total_items": 6, "final_pack": "content_pack_ready/content_pack.json"})
                self.assertEqual([p["done_items"] for p in progress if p["done_items"]], [1, 2, 3, 4, 5, 6, 6])
                runner.execute(workbook, root)
                self.assertEqual(len(promotions), 2)
                small = root / "small"
                small.mkdir()
                small_workbook = small / "words.xlsx"
                small_workbook.write_bytes(b"mock")
                runner.save_json(small / "import_manifest.json", {"rows": rows[:4],
                    "normalized_payload_sha256": "payload", "workbook_sha256": "workbook"})
                runner.save_json(small / "processing_manifest.json", {"items": items[:4], "pack_version": 1})
                runner.execute(small_workbook, small)
                self.assertEqual([name for name, _, _ in promotions],
                                 ["content_pack_partial", "content_pack_ready", "content_pack_ready"])
                self.assertIsNone(runner.load(small / "live_status.json")["partial_pack"])

    def test_partial_pack_grows_while_job_runs(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            workbook = root / "words.xlsx"
            workbook.write_bytes(b"mock")
            rows = [{"item_id": f"item-{n}", "english": f"word{n}", "japanese": f"ja{n}",
                     "vietnamese": f"vi{n}"} for n in range(9)]
            items = [{**row, "status": "pending", "image": None, "target_sense": None,
                      "stages": {"query": {}, "image_ranking": {}, "image_review": {}}, "errors": []} for row in rows]
            runner.save_json(root / "import_manifest.json", {"rows": rows, "normalized_payload_sha256": "payload", "workbook_sha256": "workbook"})
            runner.save_json(root / "processing_manifest.json", {"items": items, "pack_version": 1})
            promotions, progress = [], []
            original_save = runner.save_json

            def save(path, data):
                if path.name == "live_status.json":
                    progress.append(copy.deepcopy(data))
                original_save(path, data)

            def process(new_rows, candidate_dir, images, approved, manifest_path, on_complete=None):
                for row in new_rows:
                    images[row["item_id"]] = {"item_id": row["item_id"], "status": "PROPOSED", "candidates": []}
                    on_complete(row)

            def build(pack, destination, *args):
                destination.mkdir()
                (destination / "content_pack.json").write_text(json.dumps(pack), encoding="utf-8")

            def promote(manifest, destination):
                pack = runner.load(manifest)
                promotions.append((destination.name, [item["item_id"] for item in pack["items"]], progress[-1]["done_items"]))
                destination.mkdir()
                (destination / "content_pack.json").write_text(json.dumps(pack), encoding="utf-8")
                runner.save_json(destination / "promotion_report.json", {"source_manifest_sha256": hashlib.sha256(manifest.read_bytes()).hexdigest()})

            def source(manifest, *args):
                return {"pack_version": manifest["pack_version"], "items": copy.deepcopy(manifest["items"])}

            def audio(item_id, locale, text, run_dir, cache, *, force):
                return {"item_id": item_id, "locale": locale, "text": text, "status": "GENERATED",
                        "path": f"audio/{item_id}-{locale}.mp3", "sha256": locale, "duration_seconds": 1}

            with patch.object(runner, "validate", return_value={"valid": True, "normalized_payload_sha256": "payload"}), \
                    patch.object(runner, "check_import"), patch.object(runner, "load_approved", return_value={}), \
                    patch.object(runner, "historical_no_suitable", return_value=set()), \
                    patch.object(runner, "japanese_cache", return_value={}), \
                    patch.object(runner, "process_new_images", side_effect=process), \
                    patch.object(runner, "selected_image_candidate", return_value={"jpeg_path": "mock.jpg", "jpeg_sha256": "image", "candidate_id": "candidate"}), \
                    patch.object(runner, "make_audio", side_effect=audio), \
                    patch.object(runner, "put_asset", side_effect=lambda path, root, kind, provider: {"path": str(path), "sha256": kind}), \
                    patch.object(runner, "auto_ready_item", side_effect=lambda item, root: item["status"] == "needs_review"), \
                    patch.object(runner, "source_pack", side_effect=source), \
                    patch.object(runner, "validate_pack", return_value={"valid": True, "errors": []}), \
                    patch.object(runner, "build_pack", side_effect=build), \
                    patch.object(runner, "auto_promote", side_effect=promote), \
                    patch.object(runner, "gallery"), \
                    patch.object(runner.subprocess, "run", return_value=SimpleNamespace(stdout="mock-head")), \
                    patch.object(runner, "save_json", side_effect=save):
                runner.execute(workbook, root)
                names = [name for name, _, _ in promotions]
                self.assertEqual(names, ["content_pack_partial", "content_pack_partial.next", "content_pack_ready"])
                self.assertEqual(len(promotions[1][1]), 7, "rebuilt after two more ready words, not for the last word")
                self.assertEqual(len(runner.load(root / "content_pack_partial" / "content_pack.json")["items"]), 7)
                self.assertFalse((root / "content_pack_partial.next").exists() or (root / "content_pack_partial.old").exists())

    def test_execute_audio_manifest_keeps_locale_order_with_failure(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            workbook = root / "words.xlsx"
            workbook.write_bytes(b"mock")
            imported = {"normalized_payload_sha256": "payload", "workbook_sha256": "workbook",
                        "rows": [{"item_id": "item-test", "english": "apple", "japanese": "ringo", "vietnamese": "apple"}]}
            item = {**imported["rows"][0], "status": "pending", "image": None, "target_sense": None,
                    "stages": {"query": {}, "image_ranking": {}}, "errors": []}
            runner.save_json(root / "import_manifest.json", imported)
            runner.save_json(root / "processing_manifest.json", {"items": [item], "pack_version": 1})
            runner.save_json(root / "image_selection_manifest.json",
                             [{"item_id": "item-test", "status": "NO_SUITABLE_IMAGE", "reason": "LOW_CONFIDENCE", "candidates": []}])
            ja_started = Event()
            saved = []
            original_save = runner.save_json

            def make_audio(item_id, locale, text, run_dir, cache, *, force):
                if locale == "ja":
                    ja_started.set()
                    raise ValueError("JA failed")
                self.assertTrue(ja_started.wait(2))
                return {"item_id": item_id, "locale": locale, "text": text, "status": "GENERATED",
                        "path": "audio/item-test-en.mp3", "sha256": "en-hash", "duration_seconds": 1}

            def save(path, data):
                if path.name == "audio_manifest.json":
                    saved.append(copy.deepcopy(data))
                original_save(path, data)

            def build(pack, destination, *args):
                destination.mkdir()
                (destination / "content_pack.json").write_text(json.dumps(pack), encoding="utf-8")

            with patch.object(runner, "validate", return_value={"valid": True, "normalized_payload_sha256": "payload"}), \
                    patch.object(runner, "check_import"), patch.object(runner, "load_approved", return_value={}), \
                    patch.object(runner, "historical_no_suitable", return_value=set()), \
                    patch.object(runner, "japanese_cache", return_value={}), \
                    patch.object(runner, "make_audio", side_effect=make_audio), \
                    patch.object(runner, "put_asset", return_value={"sha256": "en-hash"}), \
                    patch.object(runner, "source_pack", side_effect=lambda manifest, _: manifest), \
                    patch.object(runner, "validate_pack", return_value={"valid": True, "errors": []}), \
                    patch.object(runner, "build_pack", side_effect=build), \
                    patch.object(runner, "auto_promote", return_value={}), patch.object(runner, "gallery"), \
                    patch.object(runner.subprocess, "run", return_value=SimpleNamespace(stdout="mock-head")), \
                    patch.object(runner, "save_json", side_effect=save):
                runner.execute(workbook, root)
            audio = runner.load(root / "audio_manifest.json")["item-test"]
            self.assertEqual(list(audio), ["en", "ja"])
            self.assertEqual(audio["en"], {"item_id": "item-test", "locale": "en", "text": "apple",
                                           "status": "GENERATED", "path": "audio/item-test-en.mp3",
                                           "sha256": "en-hash", "duration_seconds": 1})
            self.assertEqual(audio["ja"], {"item_id": "item-test", "locale": "ja", "text": "ringo",
                                           "status": "FAILED", "reason": "JA failed"})
            self.assertEqual([list(snapshot["item-test"]) for snapshot in saved], [["en"], ["en", "ja"]])
            manifest = runner.load(root / "processing_manifest.json")["items"][0]
            self.assertEqual(manifest["stages"]["audio_generation"], {"english": audio["en"], "japanese": audio["ja"]})
            self.assertEqual(manifest["audio_english"], {"sha256": "en-hash"})
            self.assertNotIn("audio_japanese", manifest)
            self.assertEqual(manifest["status"], "failed")
            # D-092: the missing image is recorded, not an error; the missing Japanese audio fails the item.
            self.assertEqual(manifest["errors"][0]["code"], "MISSING_AUDIO")
            self.assertEqual(manifest["extensions"]["image_missing_v1"], {"reason": "NO_SUITABLE_IMAGE"})
            self.assertEqual(runner.load(root / "image_selection_manifest.json")[0]["reason"], "LOW_CONFIDENCE")

    def test_new_proposal_uses_only_scored_valid_candidate_in_its_item_folder(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            item_id = "item-test"
            candidate = root / "image_candidates" / item_id / "01.jpg"
            candidate.parent.mkdir(parents=True)
            candidate.write_bytes(b"jpeg candidate")
            record = {"status": "PROPOSED", "proposed_candidate_id": f"{item_id}-01",
                      "candidates": [{"candidate_id": f"{item_id}-01", "status": "DOWNLOADED",
                                      "jpeg_path": str(candidate), "jpeg_sha256": hashlib.sha256(candidate.read_bytes()).hexdigest(),
                                      "score": 4.5, "rejection": None}]}
            self.assertEqual(runner.selected_image_candidate(record, root, item_id)["jpeg_path"], str(candidate))
            record["candidates"][0]["rejection"] = "near-uniform image"
            self.assertIsNone(runner.selected_image_candidate(record, root, item_id))
            record["candidates"][0]["rejection"] = None
            record["candidates"][0]["jpeg_path"] = str(root / "outside.jpg")
            with self.assertRaises(ValueError):
                runner.selected_image_candidate(record, root, item_id)

    def test_multiword_photo_fallback_after_frozen_policy_rejects_phrase(self):
        from query_generator import QueryGenerationError
        with patch.object(runner.policy, "classify_words", side_effect=QueryGenerationError("unknown word type 'ALARM'")):
            typed, fallback = runner.classify_import_word("alarm clock", object())
        self.assertEqual((typed.route, typed.query, fallback),
                         ("PHOTO", "alarm clock photo", "MULTIWORD_PHOTO_FALLBACK"))

    def test_single_word_fallback_searches_word_and_meaning(self):
        from query_generator import QueryGenerationError
        with patch.object(runner.policy, "classify_words", side_effect=QueryGenerationError("bad type")):
            typed, fallback = runner.classify_import_word("match", object(), {"meaning": "a small stick for lighting a fire"})
            self.assertEqual((typed.route, typed.query, fallback),
                             ("PHOTO", "match a small stick for lighting fire", "WORD_PHOTO_FALLBACK"))
            typed, fallback = runner.classify_import_word("knit", object())
            self.assertEqual(typed.query, "knit photo")

    def test_classify_import_word_passes_hint(self):
        hint = {"meaning": "river edge", "japanese": "岸", "vietnamese": "bờ"}
        typed = runner.policy.TypedQuery("bank", "CONCRETE", "PHOTO", "bank river edge")
        with patch.object(runner.policy, "classify_words", return_value=[typed]) as classify:
            self.assertEqual(runner.classify_import_word("bank", object(), hint), (typed, None))
        classify.assert_called_once_with(["bank"], unittest.mock.ANY, hints=[hint])

    def test_batch_classifier_matches_single_word_fallback(self):
        from query_generator import QueryGenerationError
        words = ["apple", "traffic light"]

        def classify(batch, generator, hints=None):
            if "traffic light" in batch:
                raise QueryGenerationError("concrete query must name the word")
            return [runner.policy.TypedQuery(word, "CONCRETE", "PHOTO", word + " photo") for word in batch]

        with patch.object(runner.policy, "classify_words", side_effect=classify):
            expected = [runner.classify_import_word(word, object()) for word in words]
            actual = runner.classify_import_words(words, object())
        self.assertEqual(actual, expected)

    def test_english_and_japanese_are_independent(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            calls = []

            def synthesize(text, path, *, timeout, locale):
                calls.append((text, locale))
                path.write_bytes(b"audio")

            def validate(path):
                return type("Validation", (), {"ok": True, "size": path.stat().st_size,
                                                 "duration_seconds": 0.8, "reason": None})()

            with patch.object(runner, "synthesize_gtts_mp3", side_effect=synthesize), patch.object(runner, "validate_audio", side_effect=validate):
                en = runner.make_audio("item-test", "en", "apple", root, {})
                ja = runner.make_audio("item-test", "ja", "りんご", root, {})
                again = runner.make_audio("item-test", "en", "apple", root, {})
            self.assertEqual(calls, [("apple", "en"), ("りんご", "ja")])
            self.assertEqual((en["status"], ja["status"], again["status"]), ("GENERATED", "GENERATED", "GENERATED"))
            self.assertTrue(again["resume_reused"])
            self.assertNotEqual(en["path"], ja["path"])

    def test_legacy_pack_still_validates(self):
        pack = json.loads(Path("tests/fixtures/b001/content_pack_states.json").read_text(encoding="utf-8"))
        self.assertTrue(validate_pack(pack, Path("tests/fixtures/b001"))["valid"])

    def test_dual_mode_mapping_rejects_wrong_source_text(self):
        pack = copy.deepcopy(json.loads(Path("tests/fixtures/b001/content_pack_states.json").read_text(encoding="utf-8")))
        item = pack["items"][0]
        item["audio_english"] = item["audio"]
        item["audio_japanese"] = item["audio"]
        item["extensions"] = {"dual_audio_v1": {
            "en": {"locale": "en", "text": item["english"], "sha256": item["audio"]["sha256"]},
            "ja": {"locale": "ja", "text": item["japanese"], "sha256": item["audio"]["sha256"]}}}
        pack["extensions"] = {"language_modes": {
            "ENGLISH_TO_VIETNAMESE": {"source": "english", "translation": "vietnamese", "audio": "audio_english"},
            "JAPANESE_TO_VIETNAMESE": {"source": "japanese", "translation": "vietnamese", "audio": "audio_japanese"}}}
        self.assertTrue(validate_pack(pack, Path("tests/fixtures/b001"))["valid"])
        item["extensions"]["dual_audio_v1"]["en"]["text"] = item["japanese"]
        self.assertFalse(validate_pack(pack, Path("tests/fixtures/b001"))["valid"])

    def test_historical_no_suitable_image_is_preserved(self):
        self.assertIn("sometimes␟ときどき␟thỉnh thoảng", runner.historical_no_suitable())


if __name__ == "__main__":
    unittest.main()


class OverlapTests(unittest.TestCase):
    def setUp(self):
        lookup = patch.object(runner, "DICTIONARY_LOOKUP", return_value=None)   # never call Wiktionary offline
        lookup.start()
        self.addCleanup(lookup.stop)

    def test_dictionary_gloss_is_the_meaning_only_without_a_workbook_sense(self):
        import image_pipeline_v2
        import query_generator
        import image_scorer

        class Generator:
            def __init__(self, **_):
                pass

            def close(self):
                pass

        seen = {}
        typed = runner.policy.TypedQuery("x", "CONCRETE", "PHOTO", "x photo")

        def classify(word, generator, hint=None):
            seen[word] = hint
            return typed, None

        def fetch(row, out_dir, *, typed, **_):
            return {"item_id": row["item_id"], "english": row["english"], "query": typed.query, "_fetched": True,
                    "candidates": [], "raw_result_count": 0}

        gloss = {"pos": "adjective", "gloss": "made up of liquid or moisture", "source": "https://en.wiktionary.org/x"}
        rows = [{"item_id": "item-0", "english": "wet", "japanese": "ja", "vietnamese": "ướt"},
                {"item_id": "item-1", "english": "bat", "japanese": "ja", "vietnamese": "vi", "target_sense": "the flying mammal"},
                {"item_id": "item-2", "english": "zzz", "japanese": "ja", "vietnamese": "vi"}]
        looked = []
        images = {}
        with tempfile.TemporaryDirectory() as tmp, \
                patch.object(runner, "DICTIONARY_LOOKUP", side_effect=lambda w: looked.append(w) or (gloss if w == "wet" else None)), \
                patch.object(query_generator, "QwenQueryGenerator", Generator), \
                patch.object(image_scorer, "SiglipImageScorer", lambda: SimpleNamespace(score_matrix=lambda t, p: [])), \
                patch.object(runner, "classify_import_word", side_effect=classify), \
                patch.object(image_pipeline_v2, "fetch_item", side_effect=fetch):
            runner.process_new_images(rows, Path(tmp), images, {}, Path(tmp) / "m.json")
        self.assertEqual(sorted(looked), ["wet", "zzz"], "a workbook sense skips the lookup")
        self.assertEqual(seen, {"wet": {"meaning": "adjective: made up of liquid or moisture"},
                                "bat": {"meaning": "the flying mammal"}, "zzz": None})
        self.assertEqual(images["item-0"]["dictionary_hint"], gloss)
        self.assertNotIn("dictionary_hint", images["item-2"])

    def test_fetch_starts_before_qwen_closes_and_scoring_after(self):
        import image_pipeline_v2
        import query_generator
        import image_scorer
        events = []
        fetch_started = Event()

        class Generator:
            def __init__(self, **_):
                pass

            def close(self):
                self.assertion = fetch_started.wait(2)
                events.append(("close", self.assertion))

        class Scorer:
            def __init__(self):
                events.append(("scorer",))

            def score_matrix(self, texts, paths):
                return []

        def fetch(row, out_dir, *, typed):
            fetch_started.set()
            return {"item_id": row["item_id"], "english": row["english"], "query": typed.query, "_fetched": True,
                    "candidates": [], "raw_result_count": 0}

        rows = [{"item_id": f"item-{i}", "english": w, "japanese": "ja", "vietnamese": "vi"} for i, w in enumerate(("cat", "dog"))]
        typed = runner.policy.TypedQuery("x", "CONCRETE", "PHOTO", "x photo")
        images, done = {}, []
        with tempfile.TemporaryDirectory() as tmp,                 patch.object(query_generator, "QwenQueryGenerator", Generator),                 patch.object(image_scorer, "SiglipImageScorer", Scorer),                 patch.object(runner, "classify_import_word", return_value=(typed, None)),                 patch.object(image_pipeline_v2, "fetch_item", side_effect=fetch):
            runner.process_new_images(rows, Path(tmp), images, {}, Path(tmp) / "m.json", on_complete=done.append)
        self.assertEqual(events, [("close", True), ("scorer",)])
        self.assertEqual([row["item_id"] for row in done], ["item-0", "item-1"])
        self.assertTrue(all("_fetched" not in r for r in images.values()))

    def test_background_fetch_failure_marks_only_that_item(self):
        import image_pipeline_v2
        import query_generator
        import image_scorer
        calls = []

        class Generator:
            def __init__(self, **_):
                pass

            def close(self):
                pass

        def fetch(row, out_dir, *, typed):
            calls.append(row["item_id"])
            if row["item_id"] == "item-0":
                raise ConnectionError("network down")
            return {"item_id": row["item_id"], "english": row["english"], "query": typed.query, "_fetched": True,
                    "candidates": [], "raw_result_count": 0}

        rows = [{"item_id": f"item-{i}", "english": w, "japanese": "ja", "vietnamese": "vi"} for i, w in enumerate(("cat", "dog", "fox"))]
        typed = runner.policy.TypedQuery("x", "CONCRETE", "PHOTO", "x photo")
        images, done = {}, []
        with tempfile.TemporaryDirectory() as tmp, \
                patch.object(query_generator, "QwenQueryGenerator", Generator), \
                patch.object(image_scorer, "SiglipImageScorer", lambda: SimpleNamespace(score_batch=lambda q, p: [])), \
                patch.object(runner, "classify_import_word", return_value=(typed, None)), \
                patch.object(image_pipeline_v2, "fetch_item", side_effect=fetch):
            runner.process_new_images(rows, Path(tmp), images, {}, Path(tmp) / "m.json", on_complete=done.append)
        self.assertEqual(calls, ["item-0", "item-1", "item-2"])  # one request set per item, none repeated
        self.assertEqual(images["item-0"]["status"], "IMAGE_FAILED")
        self.assertIn("network down", images["item-0"]["error"])
        self.assertEqual([row["item_id"] for row in done], ["item-0", "item-1", "item-2"])


class QueryGuardTests(unittest.TestCase):
    """D-094: code guard on Qwen queries and the verified hard-word table."""

    def typed(self, word, route, query):
        return runner.policy.TypedQuery(word, "STATE", route, query)

    def test_guard_puts_the_word_in_front_of_an_icon_query_that_lacks_it(self):
        self.assertEqual(runner.guard_query(self.typed("angry", "ICON", "red face steam icon")).query, "angry red face steam icon")

    def test_guard_leaves_photo_named_and_inflected_queries_alone(self):
        for word, route, query in (("angry", "PHOTO", "red face steam"), ("swim", "ICON", "person swimming icon"),
                                   ("wet", "ICON", "wet dog icon")):
            self.assertEqual(runner.guard_query(self.typed(word, route, query)).query, query)

    def test_table_is_used_only_without_a_workbook_sense(self):
        table = {"shy": "shy girl blushing cartoon"}
        hit = runner.hard_word_query({"english": " Shy ", "target_sense": None}, table)
        self.assertEqual((hit.route, hit.query), ("ICON", "shy girl blushing cartoon"))
        self.assertIsNone(runner.hard_word_query({"english": "shy", "target_sense": "timid"}, table))
        self.assertIsNone(runner.hard_word_query({"english": "cat"}, table))

    def test_shipped_table_loads_and_a_missing_table_is_empty(self):
        table = runner.load_hard_words()
        self.assertGreaterEqual(len(table), 30)
        self.assertTrue(all(q == runner.policy.normalize_query(q) for q in table.values()))
        self.assertEqual(runner.load_hard_words(Path(tempfile.gettempdir()) / "no-such-table.json"), {})

    def test_table_word_skips_qwen_and_dictionary_and_is_labelled(self):
        import image_pipeline_v2
        import query_generator
        import image_scorer

        class Generator:
            def __init__(self, **_):
                pass

            def close(self):
                pass

        classified, looked, fetched = [], [], {}

        def fetch(row, out_dir, *, typed, **_):
            fetched.setdefault(row["english"], typed.query)   # later calls are the bare-word retry
            return {"item_id": row["item_id"], "english": row["english"], "query": typed.query, "_fetched": True,
                    "candidates": [], "raw_result_count": 0}

        rows = [{"item_id": "item-0", "english": "shy", "japanese": "ja", "vietnamese": "vi"},
                {"item_id": "item-1", "english": "angry", "japanese": "ja", "vietnamese": "vi"}]
        images = {}
        with tempfile.TemporaryDirectory() as tmp,                 patch.object(runner, "DICTIONARY_LOOKUP", side_effect=lambda w: looked.append(w)),                 patch.object(runner, "load_hard_words", return_value={"shy": "shy girl blushing cartoon"}),                 patch.object(query_generator, "QwenQueryGenerator", Generator),                 patch.object(image_scorer, "SiglipImageScorer", lambda: SimpleNamespace(score_matrix=lambda t, p: [])),                 patch.object(runner, "classify_import_word",
                             side_effect=lambda w, g, h=None: classified.append(w) or (self.typed(w, "ICON", "red face icon"), None)),                 patch.object(image_pipeline_v2, "fetch_item", side_effect=fetch):
            runner.process_new_images(rows, Path(tmp), images, {}, Path(tmp) / "m.json")
        self.assertEqual((classified, looked), (["angry"], ["angry"]))
        self.assertEqual(fetched, {"shy": "shy girl blushing cartoon", "angry": "angry red face icon"})
        self.assertEqual(images["item-0"]["query_fallback"], "HARD_WORD_TABLE")
        self.assertNotIn("query_fallback", images["item-1"])


class ImportHintTests(unittest.TestCase):
    def test_hint_carries_only_target_sense(self):
        self.assertEqual(runner.import_hint({"english": "bat", "japanese": "コウモリ", "vietnamese": "con dơi",
                                             "target_sense": "the flying mammal"}), {"meaning": "the flying mammal"})
        self.assertIsNone(runner.import_hint({"english": "cat", "japanese": "猫", "vietnamese": "mèo", "target_sense": None}))
