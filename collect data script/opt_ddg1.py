"""OPT-001 experiment: run the real Excel import, but take DuckDuckGo's top result instead of the SigLIP pick.

Everything else is the production path (v3.3 queries, Wiktionary hints, audio, packs, gallery) and is timed by
opt_profile. Only for comparison runs: the pipeline code is not changed and the game never uses this mode.

  - search asks for DDG1_PAGE_SIZE results and downloads only those (rank 2-3 cover a broken rank-1 link);
  - SigLIP is not loaded; the first downloaded, technically usable candidate by DDG rank is proposed;
  - every record is marked selection_mode="ddg_rank1_experiment" and its candidate score is a 0.0 placeholder,
    which the runner needs to accept a proposal; it is not a quality score.

Usage: docker compose --profile gpu run --rm --entrypoint python pipeline-gpu -u "collect data script/opt_ddg1.py" /input/words.xlsx
"""
from __future__ import annotations

import sys
from datetime import datetime, timezone

import image_pipeline_v2
import image_scorer
import opt_profile
import visual_query_policy as policy

DDG1_PAGE_SIZE = 3


class NoScorer:
    """Stands in for SigLIP so the runner does not load it; never asked to score."""

    def score_matrix(self, texts, image_paths):
        raise AssertionError("SigLIP is not used in the DDG rank-1 experiment")


def ddg_rank1(fetched: dict, scorer=None) -> dict:
    if not fetched.get("_fetched"):
        return fetched
    result = {key: value for key, value in fetched.items() if key != "_fetched"}
    usable = sorted((c for c in result["candidates"] if c["status"] == "DOWNLOADED" and not c["rejection"]),
                    key=lambda c: c["retrieval_rank"])
    if usable:
        usable[0]["score"] = 0.0
    proposal = policy.propose(result["candidates"])
    return {**result, **proposal, "selection_mode": "ddg_rank1_experiment",
            "finished_at": datetime.now(timezone.utc).isoformat()}


def install() -> list:
    saved = [(image_pipeline_v2, "score_item", image_pipeline_v2.score_item),
             (image_scorer, "SiglipImageScorer", image_scorer.SiglipImageScorer),
             (image_pipeline_v2.SEARCH_SETTINGS, "page_size", image_pipeline_v2.SEARCH_SETTINGS["page_size"])]
    image_pipeline_v2.score_item = ddg_rank1
    image_scorer.SiglipImageScorer = NoScorer
    image_pipeline_v2.SEARCH_SETTINGS["page_size"] = DDG1_PAGE_SIZE
    return saved


def uninstall(saved: list) -> None:
    for owner, name, value in reversed(saved):
        if isinstance(owner, dict):
            owner[name] = value
        else:
            setattr(owner, name, value)


def main(argv=None) -> int:
    saved = install()
    try:
        return opt_profile.main(argv)
    finally:
        uninstall(saved)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
