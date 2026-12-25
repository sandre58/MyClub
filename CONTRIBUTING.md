# Contributing to MyClub

Thank you for contributing.

## Development setup

**Prerequisites**

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) (see `global.json`)
- Git
- Docker Desktop — local PostgreSQL via `compose.yml`, and Testcontainers for `Category=Integration` tests

```bash
dotnet restore
dotnet build
dotnet test --filter Category!=Integration
```

**Web (Node.js 22 + npm):** the repo root `package.json` declares npm workspaces with one `package-lock.json`: [`src/DesignSystem/web`](src/DesignSystem/web) (`@myclub/design-system`, application-agnostic) and [`src/PlayUp/web`](src/PlayUp/web) (Play'Up SPA). Install once at the root, run scripts from each folder:

```bash
npm ci                                   # repo root
cd src/DesignSystem/web && npm run test:run
cd src/PlayUp/web && npm run dev
```

**Local Host database:** run `dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --setup` (add `--no-docker` to use an existing PostgreSQL 18). Options and manual steps: [docs/guides/local-persistence.md](docs/guides/local-persistence.md). **Listen URLs / exposure:** [docs/guides/host-exposure.md](docs/guides/host-exposure.md).

Full suite, including Testcontainers PostgreSQL tests (ephemeral; not the Compose volume):

```bash
dotnet test
```

Optional coverage:

```bash
dotnet test /p:CollectCoverage=true
```

Local commit message template:

```bash
git config commit.template .gitmessage
```

## Development workflow

Product workflow (Intent → Reconciliation, Cursor Ask / Plan / Agent modes, reference business cases for important business phases) is documented in Notion — Forge _Workflow de développement_ (ecosystem SoT) and MyClub _Workflow de développement_ (roles / local links). Durable decisions live on Notion reference pages, not in Git. Agent behaviour: `.cursor/rules/workflow.mdc`. Do not add ADR Markdown under this repo.

## Issues and task board

**GitHub Issues** on this repository and GitHub Project **[MyClub](https://github.com/users/sandre58/projects/9)** (#9) are the definitive task tracker (replacing Notion Tasks). Open issues in English with a professional tone.

- Use a template from [`.github/ISSUE_TEMPLATE/`](.github/ISSUE_TEMPLATE/) (`bug.yml`, `task.yml`, or `feature.yml`) and fill only its fields (Bug: what happens, expected, steps; Task/Feature: goal, optional out of scope, acceptance criteria).
- Set the issue **type** to `Bug`, `Task`, or `Feature`.
- Add the issue to project **MyClub** (#9). Track progress with project **Status** (`Draft`, `Backlog`, `Todo`, `In Progress`, `In review`, `Done`, `Not planned`) — not status labels on the issue.
- Add exactly one application label: `🏆 playup`, `🎨 design-system`, or `⚙️ repo`.
- Optional priority: `🔴 high` or `🟡 medium` (no priority label = low).
- Optional `⚠️ sensitive` when the work needs the sensitive task process (see below).
- Optional topic labels when helpful: `🔧 ci`, `📝 docs`, `🔒 security`, `🧪 tests`.
- No application prefix in the title — optional `[Zone]` prefix only when it helps.
- Keep issue bodies lightweight (no Tracking block, no milestone). Agent and label rules: `.cursor/rules/documentation.mdc` (**GitHub issues and project**).

Issues labeled **`⚠️ sensitive`** follow `.cursor/rules/workflow.mdc` (**Task levels & ⚠️ sensitive workflow**): full design, blind challenge, separate `go design` and `go implementation`, stronger verification, and draft pull requests only.

Do **not** open public issues for security vulnerabilities — follow [SECURITY.md](SECURITY.md).

## Pull requests

1. Branch from `main` (`feature/…` or `bugfix/…`).
2. Keep changes focused.
3. Run build and tests locally (`dotnet test --filter Category!=Integration`; full `dotnet test` when Docker is available).
4. Fill the [pull request template](.github/PULL_REQUEST_TEMPLATE.md).

**Commit messages:** [Conventional Commits](https://www.conventionalcommits.org/).

## Coding standards

- Target **`net11.0`**.
- Nullable reference types enabled.
- Follow [.editorconfig](.editorconfig) and [StyleCop](stylecop.json).
- Document public APIs with XML comments when packing libraries.

## Dependencies

Central Package Management via [`Directory.Packages.props`](Directory.Packages.props).

- Add a `PackageVersion` entry, then reference the package in the `.csproj` **without** a version.
- Shared test packages: [`build/dependencies.props`](build/dependencies.props).
- Analyzers: [`build/code-analysis.props`](build/code-analysis.props).

### Local MyNet packages (optional)

By default (and in CI), MyNet packages are restored from **nuget.org** at the version pinned by `MyNetVersion` in `Directory.Packages.props`.

To iterate against a sibling MyNet checkout (`../MyNet`) without publishing:

1. In **MyNet**, create `Directory.Build.local.props` that imports `build/local-nuget-pack.props`, then `dotnet build` (writes `0.0.0-local` packages to `MyNet/packages`).
2. In **MyClub**, copy [`Directory.Build.local.props.example`](Directory.Build.local.props.example) to `Directory.Build.local.props` (gitignored), then `dotnet restore` / `dotnet build`.

Without `Directory.Build.local.props`, behaviour matches CI (published NuGets only).

## Testing

- Place tests in `tests/` with project names ending in `Tests`.
- Domain tests live in `tests/MyClub.PlayUp.Domain.Tests` and reference `MyClub.PlayUp.Domain` only.
- Application tests live in `tests/MyClub.PlayUp.Application.Tests` and reference Application + Domain.
- Infrastructure tests live in `tests/MyClub.PlayUp.Infrastructure.Tests` and reference Infrastructure + Application + Domain.
- Tests marked `Category=Integration` use Docker (Testcontainers PostgreSQL). Without Docker, point `MYCLUB_TEST_POSTGRES` at a PostgreSQL server ([Integration tests without Docker](docs/guides/local-persistence.md#integration-tests-without-docker)), or skip them with `--filter Category!=Integration`. They create their own databases and never use `myclub_dev`.
- EF migrations live in `src/PlayUp/MyClub.PlayUp.Infrastructure/Persistence/Migrations` (Media: `src/Media/MyClub.Media.Infrastructure/Persistence/Migrations`). Restore `dotnet-ef` via `dotnet tool restore` (see `.config/dotnet-tools.json`). Apply with `dotnet ef database update --context <PlayUpDbContext|MediaDbContext> --project <matching Infrastructure project> --startup-project src/PlayUp/MyClub.PlayUp.Host`. To create and apply a new migration in one step (EF Core 11): `dotnet ef database update <Name> --add` with the same `--context` / `--project` / `--startup-project`. Details: [docs/guides/local-persistence.md](docs/guides/local-persistence.md).
- Never commit `.env`, User Secrets, or real connection strings. Use `.env.example` as the Compose template only.
- Prefer `docker compose down` over `docker compose down -v` unless you intentionally want to delete the local `myclub-postgres-data` volume.

## Documentation links

CI fails when a relative link in a `.md` or `.mdc` file targets a missing file. After moving, renaming or deleting a file, run from the repository root (Python 3 and Git):

```bash
python3 .github/scripts/verify-markdown-links.py
```

## Security

Follow [SECURITY.md](SECURITY.md) — do not open public issues for vulnerabilities.

Repository: https://github.com/sandre58/MyClub
