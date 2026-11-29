"""Hiragana reading for Japanese text containing kanji."""

import warnings
from functools import lru_cache


def _has_kanji(text):
    return any('\u3400' <= char <= '\u9fff' or '\uf900' <= char <= '\ufaff' or
               '\U00020000' <= char <= '\U0002fa1f' for char in text)


@lru_cache(maxsize=1)
def _tagger():
    import fugashi
    import unidic_lite
    return fugashi.Tagger(f'-d "{unidic_lite.DICDIR}"')  # dictionary load is slow; reuse it


def reading(text) -> str | None:
    if not _has_kanji(text):
        return None
    try:
        tagger = _tagger()
    except ImportError:
        warnings.warn("Japanese reading unavailable: fugashi and unidic-lite are required", RuntimeWarning)
        return None

    result = []
    for word in tagger(text):
        if _has_kanji(word.surface):
            kana = word.feature.kana
            if not kana or kana == '*':
                warnings.warn(f"Japanese reading unavailable for {word.surface}", RuntimeWarning)
                return None
            result.append(''.join(chr(ord(c) - 0x60) if '\u30a1' <= c <= '\u30f6' else c for c in kana))
        else:
            result.append(word.surface)
    return ''.join(result)
