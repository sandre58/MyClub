# Claude Code (MyClub)

Claude does not load `.cursor/rules/*.mdc` automatically. **Start with [`AGENTS.md`](AGENTS.md)** — the same agent entry point as Cursor (rule inventory, contributor guides, pre-PR audit).

## Load the project rules yourself

Read the **always-on** files under [`.cursor/rules/`](.cursor/rules/) (see `AGENTS.md` and [`docs/audit/cursor-rules-inventory.md`](docs/audit/cursor-rules-inventory.md)):

`architecture.mdc`, `workflow.mdc`, `general.mdc`, `documentation.mdc`, `no-cargo-cult.mdc`

For files you touch, also read the **scoped** rules listed in `AGENTS.md` (for example `csharp.mdc`, `testing.mdc`, Play’Up web quality, design-system, and `design/00`–`11` under `.cursor/rules/design/`).

Durable product and architecture decisions live in **Notion** reference pages only. Do not add ADRs, decision journals, or copies of decisions to Git (`documentation.mdc`).

For **tasks and bugs**, use **GitHub Issues** on `sandre58/MyClub` and GitHub Project **[MyClub](https://github.com/users/sandre58/projects/9)** (#9). Follow `documentation.mdc` (**GitHub issues and project**): English, Bug/Task/Feature template, issue type, project Status, one application label (`🏆 playup`, `🎨 design-system`, or `⚙️ repo`), and optional priority (`🔴 high`, `🟡 medium`; none = low) and `⚠️ sensitive` when applicable.

Tasks labeled **`⚠️ sensitive`** follow the mandatory process in `workflow.mdc` (**Task levels & ⚠️ sensitive workflow**): full design, blind challenge before sign-off, separate **`go design`** and **`go implementation`**, stronger verification, stop on design drift, draft PR only.

## Non-negotiables

These mirror Cursor agent practice; they are restated here because Claude will not see always-on `.mdc` rules unless you read them.

| Area | Rule |
| --- | --- |
| Pull requests | Open as **draft**. Do **not** mark ready for review or merge — the owner does. |
| Before push | Run local checks from `AGENTS.md` (backend: build, warnings baseline on the build log, tests — commands in `AGENTS.md`; web: format, lint, typecheck, tests, `build` from `src/PlayUp/web`). Before opening a PR, use `.cursor/commands/audit-before-pr.md`. |
| Owner approval first | Do not delete, weaken, or change an existing test; do not change baselines, lint/TypeScript (or similar) config, or anything under `.github/**`. |
| Quality | No lint disables, pragmas, or `tabIndex={-1}` as workarounds. |
| Git | No `commit --amend`, force-push, rebase, or merge of `main` unless the owner explicitly asks. |
| Review | Fix nits on the same branch — no separate “Nits” PR (`AGENTS.md`). |

Contributor-facing repository docs: **English** (`documentation.mdc`).