"""Short English definitions from the Wiktionary REST API, used as a Qwen meaning hint (D-090).

Only words without a workbook meaning are looked up. A slow, failed or empty lookup returns None and the
pipeline continues exactly as before, so the dictionary never blocks or fails a job. Results (including
"not found") are cached on disk; the cache lives in the Hugging Face cache volume because /app/data is
read-only in Docker. Wiktionary text is CC BY-SA: the source URL is kept with every hint.
"""
import hashlib
import html
import json
import os
import re
import threading
import time
from pathlib import Path
from urllib.error import HTTPError
from urllib.parse import quote
from urllib.request import Request, urlopen

API = "https://en.wiktionary.org/api/rest_v1/page/definition/{word}"
USER_AGENT = "VocabImagePipeline/1.0 (educational use; low request rate)"
TIMEOUT_SECONDS = 3.0
POS_ORDER = ("Noun", "Verb", "Adjective", "Adverb")
POS_LABELS = {p.lower() for p in POS_ORDER}
MAX_HINT_WORDS = 14  # keeps the Qwen prompt short; long glosses pulled queries off topic in earlier A/Bs
# Wikimedia answers 429 with Retry-After (12-15 s, measured 2026-12-01) after about ten quick requests, so
# lookups run one at a time with a small gap and honour Retry-After; the runner starts them while Qwen loads.
REQUEST_GAP_SECONDS = 0.5
MAX_RETRY_AFTER_SECONDS = 30.0
RATE_LIMIT_RETRIES = 2


def cache_dir() -> Path:
    base = os.environ.get("WORD_ORBIT_DICT_CACHE")
    if base:
        return Path(base)
    hf = os.environ.get("HF_HOME") or str(Path.home() / ".cache" / "huggingface")
    return Path(hf) / "wordorbit_dictionary" / "wiktionary_en"


def clean(text: str) -> str:
    """Strip markup and parentheticals from one Wiktionary definition."""
    text = html.unescape(re.sub(r"<[^>]+>", "", text or ""))
    text = re.sub(r"\([^)]*\)", "", text)
    return re.sub(r"\s+", " ", text).strip(" .;:")


def parse(data: dict) -> dict | None:
    """First usable sense of the first content part of speech in the English section."""
    entries = [e for e in (data or {}).get("en", []) if e.get("partOfSpeech") in POS_ORDER]
    for entry in entries:
        for definition in entry.get("definitions") or []:
            gloss = clean(definition.get("definition", ""))
            words = gloss.split()
            if len(words) >= 2:
                return {"pos": entry["partOfSpeech"].lower(), "gloss": " ".join(words[:MAX_HINT_WORDS])}
    return None


_pace = threading.Lock()
_last_request = [0.0]


def fetch(word: str, timeout: float = TIMEOUT_SECONDS, sleep=time.sleep) -> dict:
    """One paced request; on 429 wait Retry-After (capped) and try again."""
    for attempt in range(RATE_LIMIT_RETRIES + 1):
        with _pace:
            gap = REQUEST_GAP_SECONDS - (time.monotonic() - _last_request[0])
            if gap > 0:
                sleep(gap)
            _last_request[0] = time.monotonic()
            try:
                with urlopen(Request(API.format(word=quote(word)), headers={"User-Agent": USER_AGENT}), timeout=timeout) as response:
                    return json.loads(response.read().decode("utf-8"))
            except HTTPError as error:
                if error.code != 429 or attempt == RATE_LIMIT_RETRIES:
                    raise
                try:
                    wait = float(error.headers.get("Retry-After") or 5)
                except ValueError:
                    wait = 5.0
                if wait > MAX_RETRY_AFTER_SECONDS:
                    raise
                sleep(wait)  # holding the lock pauses every other lookup too, which is what the limit asks for
    raise RuntimeError("unreachable")


def lookup(word: str, *, fetcher=fetch, directory: Path | None = None) -> dict | None:
    """Return {"pos", "gloss", "source"} or None; never raises."""
    key = (word or "").strip().lower()
    if not key or not re.fullmatch(r"[a-z][a-z '\-]*", key):
        return None
    folder = directory or cache_dir()
    path = folder / (hashlib.sha256(key.encode("utf-8")).hexdigest()[:24] + ".json")
    try:
        cached = json.loads(path.read_text(encoding="utf-8"))
        return cached.get("hint")
    except (OSError, ValueError):
        pass
    try:
        hint = parse(fetcher(key))
    except HTTPError as error:
        if error.code != 404:
            return None
        hint = None  # no entry: cached, so the next run does not wait on it again
    except Exception:  # network, timeout or bad JSON: no hint, not cached, the job continues
        return None
    if hint:
        hint["source"] = API.format(word=quote(key))
    try:
        folder.mkdir(parents=True, exist_ok=True)
        temporary = path.with_suffix(".tmp")
        temporary.write_text(json.dumps({"word": key, "hint": hint}, ensure_ascii=False), encoding="utf-8")
        temporary.replace(path)
    except OSError:
        pass  # an unwritable cache only costs a repeat lookup next time
    return hint


HINT_POS = {"verb", "adjective", "adverb"}  # nouns already get good queries; noun glosses pulled them off (pineapple -> "a tropical plant")


def meaning_hint(hint: dict | None) -> str | None:
    """Text given to Qwen as Meaning, e.g. "adjective: made up of liquid or moisture"; None for nouns."""
    return f"{hint['pos']}: {hint['gloss']}" if hint and hint.get("pos") in HINT_POS else None
