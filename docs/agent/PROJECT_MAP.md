# Project map

Rewritten 2026-12-02 after the cleanup (experiment, staging and Kaggle tooling removed; see git history).

| Area | Code | Tests |
|---|---|---|
| Docker entry | `collect data script/docker_pipeline.py`, `Dockerfile`, `compose.yaml` | `test_docker_pipeline.py` |
| Excel import | `excel_vocabulary_importer.py`, `import_pipeline_adapter.py` | `test_excel_vocabulary_importer.py`, `test_import_pipeline_adapter.py` |
| Orchestrator | `excel_multimedia_runner.py` (Qwen queries, guard, hard-word table, Wiktionary hint, images, audio, packs) | `test_excel_multimedia_runner.py` |
| Query | `query_generator.py` (local Qwen, lazy), `visual_query_policy.py`, `hard_word_queries_v1.json`, `dictionary_lookup.py` | `test_dictionary_lookup.py`; Qwen and policy covered via `test_excel_multimedia_runner.py`, `test_image_pipeline_v2.py` |
| Image | `image_pipeline_v2.py` (DDG search, download limits, SigLIP via `image_scorer.py`), `imagecollector.py` | `test_image_pipeline_v2.py`, `test_image_scorer_hybrid.py`, `test_image_scorer_matrix.py` |
| Audio | `audiocollector.py` (gTTS), `japanese_reading.py` | `test_audio_collector.py`, `test_japanese_reading.py` |
| Content Pack | `content_pack_builder.py`, `promote_reviewed_pack.py`, `verify_multimedia_run.py`, `build_final_review_gallery.py` | `test_content_pack_builder.py`, `test_promote_reviewed_pack.py`, `test_final_review_gallery.py` |
| Identity/data | `vocabulary_registry.py`, `semantic_decisions.py`, `validate_vocabulary.py`, `collector_common.py` | `test_vocabulary_validation.py` |
| Profiling | `opt_profile.py`, `opt_replay.py`, `opt_ddg1.py` (OPT-001 tools) | `test_opt_tools.py` |
| Unity game | `game/New Unity Project/Assets/Scripts/` (Content, Library, Game, Pipeline, UI, Background, Core, Dev; G-003 prototypes in Sandbox, Typography, Media) | `Assets/Tests/EditMode`, `Assets/Tests/PlayMode` |
| Contracts | `docs/contracts/` (Excel workbook, Content Pack v1), fixtures `tests/fixtures/b001/` | `tests/fixtures/b001/verify_fixtures.py` |

Data the code still reads from `reports/` and `baseline/`: the pipeline freeze manifest, A003 owner image decisions, A002–A004 images referenced by `data/vocabulary/approved_images_v1.json`, the a001 owner audio acceptance, `baseline/media-staging/{audio,images}`, and two test fixtures (`baseline/imports/imp-3e130d77-…`, `reports/b002_import_demo/`).

## Checks

```powershell
.\.venv\Scripts\python.exe -B -m unittest discover -s "collect data script" -p "test_*.py" -q
.\.venv\Scripts\python.exe -B "collect data script\validate_vocabulary.py"
git diff --check
```

Unity: `game/New Unity Project/Tools/headless.ps1 -Step EditMode|PlayMode|Build` with the Editor closed. Tests use mocks; they do not prove live inference or media quality.
