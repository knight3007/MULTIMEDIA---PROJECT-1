import copy
import json
import shutil
import tempfile
import unittest
import zipfile
from pathlib import Path

import make_starter_pack as starter
import promote_reviewed_pack as promote
from content_pack_builder import validate_pack
from test_promote_reviewed_pack import make_source


def ready_pack(tmp: str) -> Path:
    """A one-item dual-audio ready pack, promoted the same way the pipeline does."""
    source = make_source(tmp)
    manifest = source / "content_pack.json"
    pack = json.loads(manifest.read_text(encoding="utf-8"))
    item = pack["items"][0]
    item["audio_english"] = copy.deepcopy(item["audio"])
    item["audio_japanese"] = copy.deepcopy(item["audio"])
    item["extensions"] = {"dual_audio_v1": {
        "en": {"locale": "en", "text": item["english"], "sha256": item["audio"]["sha256"]},
        "ja": {"locale": "ja", "text": item["japanese"], "sha256": item["audio"]["sha256"]}}}
    pack["extensions"] = {"language_modes": {
        "ENGLISH_TO_VIETNAMESE": {"source": "english", "translation": "vietnamese", "audio": "audio_english"},
        "JAPANESE_TO_VIETNAMESE": {"source": "japanese", "translation": "vietnamese", "audio": "audio_japanese"}}}
    manifest.write_text(json.dumps(pack), encoding="utf-8")
    out = Path(tmp) / "ready"
    promote.auto_promote(manifest, out)
    return out


class StarterPackTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, self.tmp)
        self.source = ready_pack(self.tmp)

    def unpack(self, zip_path):
        target = Path(self.tmp) / "unzipped"
        with zipfile.ZipFile(zip_path) as z:
            z.extractall(target)
        (root,) = list(target.iterdir())
        return root, json.loads((root / "content_pack.json").read_text(encoding="utf-8"))

    def test_default_drops_images_and_stays_ready(self):
        report = starter.build(self.source, "Từ cơ bản 1", Path(self.tmp) / "s.zip")
        self.assertEqual((report["items"], report["ready"], report["images"]), (1, 1, 0))
        root, pack = self.unpack(Path(self.tmp) / "s.zip")
        self.assertEqual(root.name, "Từ cơ bản 1")
        item = pack["items"][0]
        self.assertIsNone(item["image"])
        self.assertEqual(item["extensions"]["image_missing_v1"], {"reason": "NOT_REDISTRIBUTED"})
        self.assertFalse(any(e["dimension"].startswith("image_") for e in item["quality"]["evidence"]))
        self.assertFalse(list(root.rglob("*.png")) + list(root.rglob("*.jpg")), "no image bytes in the zip")
        self.assertFalse(pack["test_only"])
        self.assertTrue(validate_pack(pack, root)["valid"])

    def test_keep_images_and_own_pack_id(self):
        report = starter.build(self.source, "A", Path(self.tmp) / "a.zip", keep_images=True)
        self.assertEqual(report["images"], 1)
        source_id = json.loads((self.source / "content_pack.json").read_text(encoding="utf-8"))["pack_id"]
        _, pack = self.unpack(Path(self.tmp) / "a.zip")
        self.assertNotEqual(pack["pack_id"], source_id)
        self.assertEqual(pack["pack_id"], starter.starter_pack(pack, "A", True)["pack_id"], "id is stable per name")


if __name__ == "__main__":
    unittest.main()
