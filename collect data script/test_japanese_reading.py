import sys
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parent))
import japanese_reading
from japanese_reading import reading
import content_pack_builder


class ReadingTests(unittest.TestCase):
    def setUp(self):
        japanese_reading._tagger.cache_clear()
        def tagger(_options):
            def parse(text):
                mapping = {
                    "虹": [("虹", "ニジ")],
                    "雨が降る": [("雨", "アメ"), ("が", None), ("降る", "フル")],
                    "虹ABC": [("虹", "ニジ"), ("ABC", None)],
                }
                return [SimpleNamespace(surface=surface, feature=SimpleNamespace(kana=kana))
                        for surface, kana in mapping[text]]
            return parse
        modules = {"fugashi": SimpleNamespace(Tagger=tagger), "unidic_lite": SimpleNamespace(DICDIR="mock")}
        module_patch = patch.dict(sys.modules, modules)
        module_patch.start()
        self.addCleanup(module_patch.stop)

    def test_kanji_and_mixed_okurigana(self):
        self.assertEqual("にじ", reading("虹"))
        self.assertEqual("あめがふる", reading("雨が降る"))
        self.assertEqual("にじABC", reading("虹ABC"))

    def test_kana_only_needs_no_tagger(self):
        self.assertIsNone(reading("りんご"))

    def test_missing_library_warns_without_crashing(self):
        with patch.dict(sys.modules, {"fugashi": None}):
            with self.assertWarnsRegex(RuntimeWarning, "fugashi"):
                self.assertIsNone(reading("虹"))

    def test_new_pack_includes_reading(self):
        row = {"item_id": "item-1", "source_row": 2, "english": "rainbow", "japanese": "虹",
               "vietnamese": "cầu vồng", "target_sense": None}
        with patch.object(content_pack_builder, "payload_hash", return_value="hash"):
            pack = content_pack_builder.source_pack({"contract_version": 1, "rows": [row],
                "normalized_payload_sha256": "hash", "pack_id": "pack-1", "import_id": "imp-1"})
        self.assertEqual("にじ", pack["items"][0]["extensions"]["japanese_reading"])


if __name__ == "__main__":
    unittest.main()
