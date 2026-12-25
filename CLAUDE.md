# Claude Code (MyClub)

Claude does not load `.cursor/rules/*.mdc` by itself, and an `@` import of an `.mdc` file is silently ignored. The configuration under [`.claude/`](.claude/) brings the rules in; their text stays in [`.cursor/rules/`](.cursor/rules/).

@AGENTS.md

## Project rules

- **Always-on** rules are printed into the context by the hooks in [`.claude/settings.json`](.claude/settings.json). If one is missing or truncated, read it from `.cursor/rules/`.
- **Scoped** rules are announced by [`.claude/rules/`](.claude/rules/) when you read a matching file. Read the files they name.

Durable product and architecture decisions live in **Notion** reference pages only. Do not add ADRs, decision journals, or copies of decisions to Git (`documentation.mdc`).

For **tasks and bugs**, use **GitHub Issues** on `sandre58/MyClub` and GitHub Project **[MyClub](https://github.com/users/sandre58/projects/9)** (#9). Follow `documentation.mdc` (**GitHub issues and project**): English, Bug/Task/Feature template, issue type, project Status, one application label (`🏆 playup`, `🎨 design-system`, or `⚙️ repo`), and optional priority (`🔴 high`, `🟡 medium`; none = low) and `⚠️ sensitive` when applicable.

Tasks labeled **`⚠️ sensitive`** follow the mandatory process in `workflow.mdc` (**Task levels & ⚠️ sensitive workflow**): full design, blind challenge before sign-off, separate **`go design`** and **`go implementation`**, stronger verification, stop on design drift, draft PR only.

## Non-negotiables

These mirror Cursor agent practice.

| Area | Rule |
| --- | --- |
| Pull requests | Open as **draft**. Do **not** mark ready for review or merge — the owner does. |
| Before push | Run local checks from `AGENTS.md` (backend: build, warnings baseline on the build log, tests — commands in `AGENTS.md`; web: format, lint, typecheck, tests, `build` from `src/PlayUp/web`). Before opening a PR, use `.cursor/commands/audit-before-pr.md`. |
| Owner approval first | Do not delete, weaken, or change an existing test; do not change baselines, lint/TypeScript (or similar) config, or anything under `.github/**`. |
| Quality | No lint disables, pragmas, or `tabIndex={-1}` as workarounds. |
| Git | No `commit --amend`, force-push, rebase, or merge of `main` unless the owner explicitly asks. |
| Review | Fix nits on the same branch — no separate “Nits” PR (`AGENTS.md`). |

Contributor-facing repository docs: **English** (`documentation.mdc`).