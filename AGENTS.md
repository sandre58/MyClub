# Agent context (MyClub)

Cursor loads project guidance from **`.cursor/rules/`**. Claude Code: [`CLAUDE.md`](CLAUDE.md) and [`.claude/`](.claude/).

| Always-on | Scoped |
| --- | --- |
| `architecture.mdc`, `workflow.mdc`, `general.mdc`, `documentation.mdc` | `csharp.mdc`, `testing.mdc`, `playup-web-quality.mdc`, `design-system.mdc`, `loading-states.mdc`, `design/00`–`11`, `ef-migrations.mdc`, `i18n.mdc`, `host-api.mdc` |

Pointers that are easy to miss from this page alone (existing rules and guides; no new rule files):

| Topic | Where it is documented |
| --- | --- |
| Media boundaries, `MediaService`, Host composition | `architecture.mdc`; [`docs/guides/media.md`](docs/guides/media.md) |
| DevRunner (CLI composition root; must not ship with Host) | `architecture.mdc`; [`docs/guides/local-persistence.md`](docs/guides/local-persistence.md) |
| Host project references (Development, DevRunner, TestKit) | `architecture.mdc` |
| Host network exposure | [`docs/guides/host-exposure.md`](docs/guides/host-exposure.md) |
| Development.Tests (Infrastructure allowed; Host and DevRunner forbidden) | `architecture.mdc`, `testing.mdc` |
| Design source hierarchy (Notion / Lab / rules / code) | `design/00-design-principles.mdc`, `design-system.mdc` |
| HTTP wire contract (`Request` / `Dto`) | `csharp.mdc`; [`docs/guides/http-api-contract.md`](docs/guides/http-api-contract.md) |
| MediatR-style dispatch, Platform layer | `architecture.mdc`, `general.mdc` |
| Task levels, `⚠️ sensitive` workflow | `workflow.mdc` — **Task levels & ⚠️ sensitive workflow** |
| GitHub Issues + Project **MyClub** (#9), labels, project Status | `documentation.mdc` — **GitHub issues and project** |

**Claude Code upkeep:** a new or renamed rule under `.cursor/rules/` also needs its hook in `.claude/settings.json` (always-on) or its pointer in `.claude/rules/` (scoped). Each hook prints one file because Claude Code truncates a hook output above 10,000 characters. Skills under `.claude/skills/` point to `.cursor/commands/`.

Media and DevRunner keep this coverage: dedicated `.mdc` files stay deferred.

Before a PR, use the **Audit before PR** command (`.cursor/commands/audit-before-pr.md`) — align local checks with CI, especially `npm run build` for Play’Up web.

Product and durable decisions: **Notion** reference pages (MyClub project). **Tasks and bugs:** GitHub Issues + Project [MyClub](https://github.com/users/sandre58/projects/9) (#9) — see `documentation.mdc` (**GitHub issues and project**). **`⚠️ sensitive`** tasks: `workflow.mdc` (**Task levels & ⚠️ sensitive workflow**). Git contributor docs: `docs/guides/`, `CONTRIBUTING.md`.

## Checks before a push

Single source for local verification; other files link here.

Backend, from the repo root (the warnings script reads a build log; `--no-incremental` makes every project report its warnings):

```bash
set -o pipefail
dotnet build MyClub.slnx -c Release --no-incremental 2>&1 | tee build.log
bash .github/scripts/verify-dotnet-warnings-baseline.sh build.log
dotnet test
```

- `dotnet test --filter Category!=Integration` does not need Docker or the Compose database. Tests tagged `Category=PerformanceBaseline` are also `Category=Integration` (Testcontainers). Full `dotnet test` needs Docker the same way, or a PostgreSQL server in `MYCLUB_TEST_POSTGRES` (`docs/guides/local-persistence.md`).
- Markdown or Cursor rules touched, or files moved, renamed or deleted: `python3 .github/scripts/verify-markdown-links.py` from the repo root.

Web: run `npm ci` at the repo root first (npm workspaces, one lockfile for `src/DesignSystem/web` and `src/PlayUp/web`).

From `src/PlayUp/web`:

```bash
npm run format:check
npm run lint
npm run lint:css
npm run typecheck
npm run test:run
npm run build
```

From `src/DesignSystem/web`, when touched:

```bash
npm run format:check
npm run lint
npm run lint:css
npm run typecheck
npm run test:run
```

In Play’Up, `typecheck` does not cover test files; `build` (`tsc -b`) does, so do not rely on `typecheck` alone.

## Cursor Cloud specific instructions

Cloud Agent `start` brings up the local stack. Contributor setup stays in `CONTRIBUTING.md` and `docs/guides/local-persistence.md`.

- Docker uses the `fuse-overlayfs` storage driver. PostgreSQL 18 is the `compose.yml` service. The dev database is `myclub_dev` (the name must end with `_dev`).
- Host listens on `http://127.0.0.1:5287` (tmux session `playup-host`). Vite listens on `http://127.0.0.1:5173` (tmux session `playup-web`) and proxies API paths to the Host. Keep the Host on loopback (`docs/guides/host-exposure.md`).
- `start` writes gitignored `.env`, sets user secrets for id `MyClub.PlayUp.Host` (`ConnectionStrings:PlayUp`, `PlayUpDev`, `Media`), and applies EF migrations when the Host is not already ready. `dotnet ef` needs `--context PlayUpDbContext` or `--context MediaDbContext` because the Host references both.
- `GET /health/ready` checks Host readiness (databases reachable and migrated); `GET /health` only tells that the process is alive. `POST /api/competitions` with `{"name":"..."}` creates a competition.
- Always open PRs as draft; never mark ready or merge (the owner does). Fix review nits on the same branch, no separate "Nits" PR.
