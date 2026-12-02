import json
import tempfile
import unittest
from pathlib import Path
from urllib.error import HTTPError

import dictionary_lookup as dl

WET = {"en": [
    {"partOfSpeech": "Symbol", "definitions": [{"definition": "<span>label</span>"}]},
    {"partOfSpeech": "Adjective", "definitions": [
        {"definition": 'Made up of <a href="/wiki/liquid">liquid</a> or (especially) moisture.'}]}]}


class DictionaryLookupTests(unittest.TestCase):
    def setUp(self):
        self.dir = Path(self.enterContext(tempfile.TemporaryDirectory()))

    def test_parse_skips_symbols_and_strips_markup(self):
        self.assertEqual(dl.parse(WET), {"pos": "adjective", "gloss": "Made up of liquid or moisture"})
        self.assertIsNone(dl.parse({"en": [{"partOfSpeech": "Noun", "definitions": [{"definition": "x"}]}]}))
        self.assertIsNone(dl.parse({"ja": []}))
        long = {"en": [{"partOfSpeech": "Noun", "definitions": [{"definition": " ".join(["word"] * 40)}]}]}
        self.assertEqual(len(dl.parse(long)["gloss"].split()), dl.MAX_HINT_WORDS)

    def test_lookup_caches_hits_and_misses_but_not_errors(self):
        calls = []

        def fetcher(word):
            calls.append(word)
            if word == "zzz":
                raise HTTPError("u", 404, "not found", None, None)
            if word == "down":
                raise TimeoutError("slow")
            return WET

        hint = dl.lookup("Wet", fetcher=fetcher, directory=self.dir)
        self.assertEqual((hint["pos"], hint["source"]), ("adjective", "https://en.wiktionary.org/api/rest_v1/page/definition/wet"))
        self.assertEqual(dl.lookup("wet", fetcher=fetcher, directory=self.dir), hint)
        self.assertIsNone(dl.lookup("zzz", fetcher=fetcher, directory=self.dir))
        self.assertIsNone(dl.lookup("zzz", fetcher=fetcher, directory=self.dir))
        self.assertIsNone(dl.lookup("down", fetcher=fetcher, directory=self.dir))
        self.assertIsNone(dl.lookup("down", fetcher=fetcher, directory=self.dir))
        self.assertEqual(calls, ["wet", "zzz", "down", "down"], "404 is cached, a timeout is retried next time")
        self.assertEqual(len(list(self.dir.glob("*.json"))), 2)
        self.assertEqual(json.loads(next(self.dir.glob("*.json")).read_text(encoding="utf-8")).keys(), {"word", "hint"})

    def test_fetch_honours_retry_after_then_gives_up_on_long_waits(self):
        import io
        from email.message import Message
        from unittest.mock import patch

        def limited(after):
            headers = Message()
            headers["Retry-After"] = after
            return HTTPError("u", 429, "too many", headers, io.BytesIO(b""))

        answers = [limited("2"), io.BytesIO(json.dumps(WET).encode())]

        def fake_urlopen(request, timeout):
            item = answers.pop(0)
            if isinstance(item, Exception):
                raise item
            return item

        waits = []
        with patch.object(dl, "urlopen", fake_urlopen):
            self.assertEqual(dl.parse(dl.fetch("wet", sleep=waits.append))["pos"], "adjective")
            self.assertIn(2.0, waits)
            answers[:] = [limited("120")]
            with self.assertRaises(HTTPError):
                dl.fetch("wet", sleep=waits.append)
        self.assertNotIn(120.0, waits, "a wait above the cap is not slept")

    def test_lookup_rejects_non_english_text_and_survives_unwritable_cache(self):
        self.assertIsNone(dl.lookup("濡れる", fetcher=lambda w: WET, directory=self.dir))
        self.assertIsNone(dl.lookup("", fetcher=lambda w: WET, directory=self.dir))
        blocker = self.dir / "file"
        blocker.write_text("x", encoding="utf-8")
        self.assertEqual(dl.lookup("wet", fetcher=lambda w: WET, directory=blocker / "sub")["pos"], "adjective")
        self.assertIsNone(dl.meaning_hint({"pos": "noun", "gloss": "a building"}), "noun glosses are recorded, not prompted")
        self.assertEqual(dl.meaning_hint({"pos": "verb", "gloss": "to consume through the mouth"}), "verb: to consume through the mouth")
        self.assertIsNone(dl.meaning_hint(None))


if __name__ == "__main__":
    unittest.main()
