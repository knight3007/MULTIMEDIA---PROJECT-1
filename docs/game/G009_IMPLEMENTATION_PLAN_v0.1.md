# G-009 Implementation Plan v0.1: Excel and Docker integration

Status: **IMPLEMENTED, OWNER_VERIFICATION_REQUIRED** (2026-11-28). Real Docker end-to-end not run yet. Decisions D-054 to D-059 in [DECISIONS](../agent/DECISIONS.md).

## 1. Goal and scope

Close the GDD flow "Select Excel → Validate → Process through Docker → Validate Content Pack → Add to Library" ([GDD](GDD_v0.1.md) §9, [user flow](USER_FLOW_v0.1.md) Excel row, [UX/UI spec](UX_UI_SPEC_v0.1.md) S03/S04). Add the owner review and promotion step that makes generated items playable.

In scope:
- S03 Import Excel
- S04 Processing
- in-game review and promotion
- the Library entry point

Out of scope:
- Pipeline redesign, new models or providers.
- An HTTP server or any other intermediate service.
- Changes to [compose.yaml](../../compose.yaml), the Dockerfile, `image_pipeline_v2.py` (frozen) or the Content Pack contract.
- Windows packaging (G-011).
- Public distribution of generated media.

## 2. Architecture (D-054, PROPOSED)

Unity calls the existing Docker Compose CLI directly with `System.Diagnostics.Process`. There is no server. Every call runs from the repository root (`compose.yaml`) that `VocabularyLibraryController.RepoRoot` already finds. The workbook's folder is bound through the existing `INPUT_DIR` variable.

| Step | Existing code reused | Unity call |
|---|---|---|
| Check | Docker Desktop, image `multimedia-project-1:local` | `docker info`, `docker image inspect` (short timeout) |
| Validate (S03) | `excel_vocabulary_importer.py` `validate()`: JSON preview on stdout, exit 0 valid / 1 invalid, diagnostics with row/column | `docker compose run --rm --entrypoint python pipeline "/app/collect data script/excel_vocabulary_importer.py" /input/<file>.xlsx` |
| Process (S04) | `docker_pipeline.py` → `excel_multimedia_runner.py` (import, Qwen/DDG/SigLIP images, gTTS EN/JA, Content Pack, gallery), fingerprint-checked `--resume` | `docker compose run -d --name wordorbit-g009-<job> pipeline /input/<file>.xlsx [--resume /app/reports/EXCEL_FULL_PIPELINE_FINAL/run-<UUID>]` |
| Status | container state and exit code | `docker inspect`, `docker logs --tail`, then `docker rm` after the result is recorded |
| Pack check | `ContentPackReader`, `PackEligibility`, `MediaSafety` (Unity), `execution_report.json` `active_content_pack` | read-only file access in `docker-output/run-<UUID>/` |
| Review form | `promote_reviewed_pack.py --make-form` (binds manifest and asset SHA-256) | the same script through the `--entrypoint python` override |
| Promote | `promote_reviewed_pack.py --review <form> --output <new folder>` (source never modified; approval needs all four quality passes) | the same, with output inside the run folder (writable mount) |
| Library | `SearchRoots()` already scans `docker-output/`; D-035 hides unusable packs | Rescan after promotion |

Configurations (GDD §9):
- **Player configuration** (no repository or no Docker): the Import button is disabled and the reason is shown. Gameplay is unchanged.
- **Full configuration:** the repository checkout plus Docker Desktop with the built image.

## 3. Owner choices (2026-11-28)

| ID | Question | Choice |
|---|---|---|
| D-055 | How to choose the workbook | Native Windows Open dialog (comdlg32 `GetOpenFileNameW` P/Invoke, `.xlsx` filter), no package |
| D-056 | How to review generated items | In-game review screen on top of the existing Vocabulary Preview (image and EN/JA audio) |
| D-057 | Leaving S04 or closing the game | The job keeps running as a named detached container. Unity reconnects through `job.json`. An interrupted job resumes with the existing `--resume` |

## 4. Ordered tasks

| Task | Content | Depends on |
|---|---|---|
| G-009.0 | Read-only precheck: runner artifact names per stage, `ProcessStartInfo.ArgumentList` availability in Unity 6000.6, Docker and image present. No live run | — |
| G-009.1 | `Scripts/Pipeline/DockerBridge` and an `IProcessRunner` seam: build argument lists, check Docker, short calls with timeout and stdout capture, start/inspect/logs/stop/rm for a named container | .0 |
| G-009.2 | `ImportJob` and `JobStore` (`persistentDataPath/Jobs/<id>/job.json`: workbook path and SHA-256, container name, start time, run dir, state). One active job at a time. Run-dir detection: the new `run-*` folder created after the start of the single active job. Coarse stage from the artifacts present; final counts from `execution_report.json` | .1 |
| G-009.3 | S03 ImportExcel scene: file dialog, Docker validation, row/column error list, normalized preview, warning acknowledgement, Confirm → S04. An invalid workbook never creates a job | .1 |
| G-009.4 | S04 Processing scene: real stage, elapsed time, safe log tail (`<noparse>`, last lines), Stop (with confirmation; partial output kept), Resume, Back (job continues). When finished: pack validation and completed/failed/needs_review counts. Generated items are never labelled approved | .2 |
| G-009.5 | Review mode in Vocabulary Preview, only for `docker-output` packs with `needs_review` items. Per item: approved/rejected/pending, the four quality dimensions and a note. Default pending. Unity fills the `--make-form` form (it never computes hashes itself), saves it, runs promote, and opens the Library on the new reviewed pack | .1, .4 |
| G-009.6 | Library: Import button (full configuration only) and an active-job banner that opens S04 | .3, .4 |
| G-009.7 | `G003Builder` scenes, build-settings list, EditMode/PlayMode tests, build `Builds/G009_Win64`, docs | all |

## 5. Rules

- No Python, workbook or Content Pack logic is rewritten in C#. Unity only builds commands, reads JSON and shows state.
- Arguments come from an argument list, never a shell string. The workbook name is checked before use and the folder is mounted read-only.
- Unity never deletes run folders. Stop keeps partial output for `--resume`, as `docs/DOCKER_PIPELINE.md` requires.
- Review state comes only from the promotion tool. A file existing is never approval. Rejected items become `failed`.
- Job files and forms stay in private locations: `persistentDataPath` or the ignored `docker-output/`. New public docs use relative paths only.

## 6. Tests and verification

- **EditMode, with a fake `IProcessRunner`:**
  - argument lists, including paths with spaces and Vietnamese or Japanese names;
  - the validation JSON → diagnostics mapping;
  - state transitions (running, exited 0, exited 1, missing container, Unity restart);
  - run-dir detection, stage inference, form filling, promotion results;
  - Docker missing or image missing → Import disabled.
- **PlayMode:**
  - S03 and S04 driven by the fake runner and fixture JSON;
  - review mode on a temporary copy of a needs_review fixture pack.
- **Live check (separate owner authorization, task gate):** one Docker run of the [b001 fixture](../../tests/fixtures/b001) or the 15-word workbook. It runs real inference and network media work (gTTS, DDG) and may download models on the first run.

## 7. Risks

- Run time on CPU and the first model download (several GB into `MODEL_CACHE_DIR`).
- `docker compose` from a path with spaces, and Docker Desktop being slow to start. Mitigation: timeouts and clear messages.
- `docker_pipeline.log` is appended by every run, so Unity reads `docker logs` of its own container instead.
- Detached containers left behind if Unity is killed. `JobStore` reconnects by name on start.
- Lecturer acceptance of a desktop submission is still open (GDD). Docker remains an optional full-configuration feature.
