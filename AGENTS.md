# Repository Guidelines

## Project Structure & Module Organization

Word Orbit is a Unity Desktop 2D vocabulary game (`game/New Unity Project/`) plus a Python/Docker pipeline that turns an Excel word list into a Content Pack with images and EN/JA audio (`collect data script/`, `Dockerfile`, `compose.yaml`). Product design drafts are in `docs/game/`. Source vocabulary and review decisions live in `data/vocabulary/`. Use `docs/` for contracts and architecture notes and `reports/` for the few evidence files the pipeline still reads. Experiment, Kaggle and staging tooling was removed on 2026-12-02 (see git history).

## Build, Test, and Development Commands

Run these from the repository root in PowerShell:

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
.\.venv\Scripts\python.exe -m unittest discover -s "collect data script" -p "test_*.py"
.\.venv\Scripts\python.exe "collect data script\validate_vocabulary.py"
```

The `unittest` command runs the offline regression suite; validation checks vocabulary data. Install `requirements-audio.txt` only for audio work. There is no frontend build or dev server yet. Collector entry points support `--help`; collection may use network services, local models, or Windows audio facilities.

## Coding Style & Naming Conventions

Follow the existing Python style: four-space indentation, `snake_case` modules/functions, `PascalCase` classes, and `UPPER_SNAKE_CASE` constants. Keep file paths in `pathlib.Path`, write text as UTF-8, and use standard-library utilities where practical. No formatter or linter is configured; keep changes consistent with nearby code.

## Testing Guidelines

Add focused `unittest` cases named `test_*.py` next to the pipeline code. Mock external services and use temporary directories for filesystem tests. Run the relevant suite before a pull request. No coverage threshold is configured.

## Commits & Pull Requests

Git history uses short descriptive subjects, with occasional prefixes such as `chore:`; there is no enforced commit format. Write a specific, imperative subject. In pull requests, summarize behavior and data changes, link the relevant task or issue, list commands run, and include sample output or screenshots when media or UI results change.

## Agent Workflow & Data Safety

At the start of every task, use `using-agent-skills` to select applicable skills and apply `ponytail` before doing the work. Read their instructions and choose the smallest complete change. Keep credentials and local `.env` files out of commits. Preserve source vocabulary IDs and review provenance; do not mark generated media approved solely because a file exists.

## Persistent Context & Handoff

Start with [docs/agent/INDEX.md](docs/agent/INDEX.md), then read `STATE.md`, `TASKS.md`, and `HANDOFF.md` there. Check branch, HEAD and `git status --short` against the recorded checkpoint before trusting it. Read only relevant decisions, source, tests and evidence. Use `docs/agent/TASKS.md` as the current task list; older plans/logs remain historical references. Current user instructions override earlier plans. Separate CONFIRMED decisions from PROPOSED designs and UNKNOWN evidence.

Before completing a task, changing phase, handing off, stopping for a blocker or ending a session, synchronize STATE, TASKS and HANDOFF with task ID/status, changed files, verification/results, remaining issues and next action. Update the map only for structural changes and decisions only for new decisions; preserve replaced decisions/checkpoints in `docs/agent/history/`. Mark DONE only after acceptance is verified. Never claim an unrun test passed.

Claim task ownership and disjoint file scope before parallel work. Coordinate shared context updates through one agent; stop conflicting writes. Recheck Git on takeover. No full repo/media reread, repeated benchmark or architecture reassessment by default. This documentation setup does not authorize further Phase 0 review, inference, media generation, implementation, deployment, commit or push; follow the next user instruction and recorded task gates.
