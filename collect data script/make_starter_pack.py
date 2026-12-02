"""Package a ready Content Pack as a starter pack zip that ships inside the game build.

The game extracts each zip into the player's ContentPacks folder on first launch, so a fresh install opens
with vocabulary to learn. Images found by the pipeline have unclear licensing and are left out by default
(the words stay playable, D-092); pass --keep-images only for a build that is not shared publicly.

    python "collect data script/make_starter_pack.py" <pack dir> "<display name>" <output.zip> [--keep-images]
"""
from __future__ import annotations

import argparse
import copy
import json
import shutil
import tempfile
import uuid
import zipfile
from pathlib import Path

from content_pack_builder import IMAGE_QUALITY, validate_pack

MISSING_REASON = "NOT_REDISTRIBUTED"


def starter_pack(pack: dict, name: str, keep_images: bool) -> dict:
    """A copy with its own pack_id (so it never merges with the run it came from) and, by default, no images."""
    out = copy.deepcopy(pack)
    # the contract wants UUIDv4; derive it from the name so a rebuilt zip keeps the same id
    out["pack_id"] = f"pack-{uuid.UUID(bytes=uuid.uuid5(uuid.NAMESPACE_URL, 'word-orbit-starter/' + name).bytes, version=4)}"
    out["pack_version"] = 1
    out["test_only"] = False
    if not keep_images:
        for item in out["items"]:
            if item.get("image") is None:
                continue
            item["image"] = None
            item.setdefault("extensions", {})["image_missing_v1"] = {"reason": MISSING_REASON}
            quality = item["quality"]
            for key in IMAGE_QUALITY:
                quality[key] = "unknown"
            quality["evidence"] = [e for e in quality["evidence"] if e["dimension"] not in IMAGE_QUALITY]
    return out


def assets(pack: dict) -> set[str]:
    paths = set()
    for item in pack["items"]:
        for key in ("image", "audio", "audio_english", "audio_japanese"):
            if isinstance(item.get(key), dict):
                paths.add(item[key]["path"])
    return paths


def build(source_dir: Path, name: str, out_zip: Path, keep_images: bool = False) -> dict:
    pack = starter_pack(json.loads((source_dir / "content_pack.json").read_text(encoding="utf-8")), name, keep_images)
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp) / name
        for rel in sorted(assets(pack)):
            (root / rel).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source_dir / rel, root / rel)
        (root / "content_pack.json").write_text(json.dumps(pack, ensure_ascii=False, indent=2), encoding="utf-8")
        report = validate_pack(pack, root)
        if not report["valid"]:
            raise ValueError(f"Starter pack invalid: {report['errors'][:5]}")
        out_zip.parent.mkdir(parents=True, exist_ok=True)
        with zipfile.ZipFile(out_zip, "w", zipfile.ZIP_DEFLATED) as z:
            for f in sorted(root.rglob("*")):
                if f.is_file():
                    z.write(f, f.relative_to(root.parent).as_posix())
    return {"items": len(pack["items"]), "ready": report["game_ready_count"],
            "images": sum(1 for i in pack["items"] if i.get("image")), "zip": str(out_zip)}


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("pack_dir", type=Path)
    parser.add_argument("name")
    parser.add_argument("out_zip", type=Path)
    parser.add_argument("--keep-images", action="store_true")
    args = parser.parse_args()
    print(json.dumps(build(args.pack_dir, args.name, args.out_zip, args.keep_images), ensure_ascii=False))


if __name__ == "__main__":
    main()
