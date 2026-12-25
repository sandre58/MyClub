# Local persistence environment

This guide describes how Play'Up developers run **PostgreSQL locally** for day-to-day Host work, and how that differs from automated tests and the **Development Workspace** (DevRunner).

Product vision and architecture decisions live in **Notion**. This document is the Git-side bootstrap for the local database.

## One-command setup

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --setup
```

It needs the .NET SDK and either Docker or a running PostgreSQL 18:

1. Creates `.env` with a random password if it is missing, then runs `docker compose up -d --wait`.
2. Creates the database if it is missing.
3. Writes the User Secrets `ConnectionStrings:PlayUp` and `ConnectionStrings:PlayUpDev` if they are missing. Configured values are kept.
4. Applies the Play'Up and Media migrations.
5. Seeds the `ligue-1` template if the database has no competition.
6. Runs the Host; `GET /health/ready` tells when it is ready.

| Option | Effect |
| :----- | :----- |
| `--no-docker` | Uses a PostgreSQL 18 that is already running. Without configured secrets, it connects to `127.0.0.1:5432` as `myclub`, with the password from `PGPASSWORD` or a masked prompt. |
| `--no-run` | Stops before running the Host. |
| `--reset` | Deletes the workspace data first (see **What `--reset` deletes**). |

Running it again deletes nothing without `--reset`. It refuses a database that is not local or whose name does not end with `_dev`, and `PlayUp` / `PlayUpDev` secrets that target different databases. If a server or an existing Docker volume rejects the password, put its password in `.env` (and in the User Secrets if they are set).

## Why Docker

Play'Up persists with **EF Core + PostgreSQL 18**. Local development uses **Docker Desktop** and **Docker Compose** so every developer gets the same PostgreSQL version, port layout, and volume strategy without installing PostgreSQL natively.

Docker is also used by the **Testcontainers** integration tests (including Development.Tests scenario/template seeds), which can instead run against your own server ([Integration tests without Docker](#integration-tests-without-docker)). Test databases are separate from the persistent Compose database (see below).

## Architecture (runtime)

```text
                 Domain
                   ↑
              Application
              ↑          ↑
       Infrastructure  Development
              ↑          ↑
             Host     DevRunner
```

| Layer | Responsibility |
| :---- | :------------- |
| **Host** | Product HTTP only. PostgreSQL via `ConnectionStrings:PlayUp`. No Development reference, no seed, no InMemory mode. Default listen URL and exposure risks: [host-exposure.md](host-exposure.md). |
| **Development** | Scenario/template catalog, JSON datasets, generators, product-driven seed builder `Pipeline/CompetitionSeed` (library; not shipped with Host). |
| **DevRunner** | CLI: reset (`*_dev` DB only), `--templates`, `--scenarios`, progress `prepared\|running\|finished`. |
| **Infrastructure** | EF Core + Npgsql. |
| **Docker Compose** | Persistent local PostgreSQL for developers (`compose.yml`). |
| **Testcontainers** | Ephemeral PostgreSQL for automated integration tests only. |

Target local flow:

```text
docker compose up -d --wait
        ↓
DevRunner --reset --templates … and/or --scenarios …
        ↓
PostgreSQL (*_dev)
        ↓
Host (ConnectionStrings:PlayUp → same DB to browse seeded data)
        ↓
React
```

## Progress (`prepared` | `running` | `finished`)

Applies to **templates** and most **structured scenarios** (`championship`, `groups`, `cup`, `swiss-8x3`, `random`):

| Value | Meaning |
| :--- | :------ |
| `prepared` | Structure ready; matches Scheduled (or Swiss: Running with **0** rounds yet); no / incomplete results |
| `running` | ~50% matches Finished (default when omitted). Swiss: round 1 finished + round 2 half-played |
| `finished` | All matches Finished; competition Completed. Swiss: all planned rounds generated then finished |

Syntax: `id` or `id:progress` (e.g. `ligue-1:prepared`, `groups:finished`, `swiss-8x3:running`).

Fixed UX / Structure / Règlement scenarios (`empty-workspace`, `draft-empty`, `registration-open`, `registration-withdrawn`, `championship-ready`, `championship-archived`, `championship-structure-draft`, `structure-graph-invalid`, `ctrl-o3-mat-recette`, `groups-suspended`, `groups-draw-pending`, `groups-manual-placement`, `groups-heterogeneous`, `groups-heterogeneous-draft`, `groups-heterogeneous-to-ko`, `groups-to-ko-mid`, `qual-auto-place-mid`, `qual-hybrid-auto-draw-mid`, `prog-auto-place-mid`, `qual-form-to-champ-mid`, `qual-form-champ-ready-partial`, `qual-form-champ-ready-full`, `qual-form-champ-running`, `flux-qualif-draft`, `flux-qual-form-draft`, `flux-prog-placement-draft`, `flux-prog-group-draft`, `flux-empty-relations-draft`, `flux-full-graph-draft`, `regulation-demo`, `regulation-tie-homogeneous`, `confrontation-multi-round`, `cup-draw-pending`, `cup-composition-partial`, `cup-composition-complete`, `cup-qf-sf`, `cup-sf-running`, `swiss-ready`) do **not** accept `:progress`.

### Aliases (compat — do not change silently)

| Alias | Resolves to | Notes |
| :--- | :---------- | :---- |
| `group-stage-mid` | `groups:running` | Historical shorthand |
| `finished` | `groups:finished` | Means that scenario, not “any finished seed” |
| `knockout-qf` | `cup:running` | **Historical only** — single-round cup (~16 teams, ~50% played). **Not** QF→SF. Multi-stage / from-slots demo = `cup-qf-sf` (no redirect). |

## Catalog taxonomy

| Catalog | CLI | Intention |
| :--- | :--- | :-------- |
| **Templates** | `--templates` | Inspired competitions (real-world names / logos). Approximation modulo Domain — not UX mid-states. |
| **Scenarios** | `--scenarios` | UX / métier / QA situations (lifecycle, Structure, Règlement, Confrontation, Flux). |

No third catalog. Règlement / Confrontation / Flux seeds are **scenarios**.

## Templates (inspired competitions)

Five templates today. Capacity demos — not full real calendars. They are built through product use cases (`Pipeline/CompetitionSeed.CreateFromRecipeAsync`, multi-phase ones in `Pipeline/TemplateSeeds`):

| Id | Approximation |
| :--- | :------------ |
| `ligue-1` | Championship, 18 clubs (JSON) — **`DoubleRoundRobin`**, 34 matchdays, PairMirror (`N×(N−1)` = 306). Capacity demo, not a real L1 calendar. Use `:finished` for Standing → `CompetitionOutcome`. |
| `champions-league` | Groups 8×4 · 32 clubs — **Groups capacity** demo (classic CL group-stage shape). **Not** UEFA League Phase; **not** Swiss; no KO. No competition Outcome (aligned Domain). |
| `world-cup` | Groups 8×4 → Top2 → R16 population → **Slot Draw** → QF→SF → Final + Bronze played · FinalRankings ranks 1–4 · **Completed** + `CompetitionOutcome`. `:progress` ignored. |
| `coupe-de-france` | Cup 32 · R32 **draw** · one single-leg phase per round (32es → Finale) · Winner→Population **intents** · **Slot draws** 16es→…→Finale · FinalRankings 1–2 · **Completed** + Outcome. `:progress` ignored. |
| `euro-across-groups` | Groups 6×4 → Top2 + **best 4 thirds** (`AcrossGroups` P=3) → R16 population → Slot Draw → QF→SF→Final · FinalRankings 1–2 · **Completed** + Outcome. `:progress` ignored. |

Team lists live in embedded JSON under `MyClub.PlayUp.Development/Datasets/` (display name, short name, colors, `logoAsset`). Inspired templates also seed:

- **Rosters** — real-inspired squads from `Generators/squads.json` (players + staff) on every dataset club, declared with `AddDeclaredMembers` (one write per squad: one `AddDeclaredMember` per player made every seed several times slower on PostgreSQL)
- **Competition dates** — the dataset window (`scheduledStart` / `scheduledEnd`)
- **Match kickoffs** — a subset of matches get a `MatchPlacement` (date + dummy resource); others stay undated
- **Match sheets, goals, assists, cards, substitutions** — filled through the match use cases on the first four matches of the last matchday or round each phase plays (`:running` / `:finished` / fixed completed templates); earlier matches keep a bare result. A sheet is about fifty use cases, one transaction each, so a sheet on every played match made template seeds several times slower on PostgreSQL. The template regulation authorizes yellow + red.

**Seed logos (internal only):** crest/flag PNGs under `MyClub.PlayUp.Development/Assets/seed-logos/`. Datasets reference relative paths (e.g. `ligue-1/psg.png`); DevRunner imports them into Media on seed (`logo_media_id`). Not for redistribution or product DS.

## Scenarios

| Id | Progress? | Notes |
| :--- | :--- | :---- |
| `empty-workspace` | no | Empty Accueil list |
| `draft-empty` | no | Draft, 0 entries |
| `registration-open` | no | Partial registration (3/16) — construction problem |
| `registration-withdrawn` | no | Championship Running then 1 forfait (Withdraw) — operational problem |
| `championship-structure-draft` | no | Championship materialized + full composition, stays Draft (Structure E4 + Règlement championnat schematic) |
| `structure-graph-invalid` | no | Poules → Barrages → Finale/Bronze Draft with missing qual slots + multi-dest progression — Structure Topology / anomaly QA |
| `championship-ready` | no | Championship Ready (not started) |
| `championship-archived` | no | Championship Completed then Archived |
| `championship` / `groups` / `cup` / `random` | yes | Mono progressive. Cup = pairing draw applied + single principal round. Progressive seeds assign full root composition. `random` = meta-picker over championship\|groups\|cup (prefer explicit ids for QA) |
| `groups-suspended` | no | Groups mid-results then Suspended |
| `groups-draw-pending` | no | Groups + pot DrawRules + full composition, empty groups — Draft awaiting draw (E4) |
| `groups-manual-placement` | no | Two pools of four: empty manual grid, pot rules with an empty grid, and a Ready pool that already has a match |
| `groups-heterogeneous` | no | Three groups with capacities 4, 4 and 3 (11 teams) |
| `groups-heterogeneous-draft` | no | 13 teams · capacities [6,4,3] · composition full · groups empty · 6 pots — Structure spread / balance / manual placement / draw QA |
| `groups-heterogeneous-to-ko` | no | 13 teams · groups [4,4,5] all matches played (5 matchdays) · EachGroup 1–2 + AcrossGroups best 3rd ×2 → KO 8 · qualification **not** applied |
| `groups-to-ko-mid` | no | Groups 2×4 finished → Top2 in QF slots — KO Draft (healthy multi-phase mid) |
| `qual-auto-place-mid` | no | Qual Auto Place into QF mid — WhoFeeds = Qual |
| `qual-hybrid-auto-draw-mid` | no | Qual Top1 Auto + Top2 population + Draw mid |
| `prog-auto-place-mid` | no | Prog Auto Place into SF mid |
| `qual-form-to-champ-mid` | no | Qual ForForm → Championship FormPathResolutions mid |
| `qual-form-champ-ready-partial` | no | Qual ForForm — Champ **Prêt**, roster 2/4 (`PhaseRosterIncomplete`, Matchs empty state) |
| `qual-form-champ-ready-full` | no | Poules terminées — Champ **Prêt**, roster 4/4, Materialize actif, Start bloqué sans production |
| `qual-form-champ-running` | no | Qual ForForm — Champ **En cours**, 6 matchs matérialisés |
| `flux-qualif-draft` | no | Structure flux: Groups Affectation + Qualif → QF Places — Draft |
| `flux-qual-form-draft` | no | Structure flux: Groups + directs → Champ ForForm — Draft |
| `flux-prog-placement-draft` | no | Structure flux: Demi Affectation → Finale/Bronze Prog + Attribution 1–4 — Draft |
| `flux-prog-group-draft` | no | Structure flux: Semi Winner → Groups ForGroup — Draft |
| `flux-empty-relations-draft` | no | Structure flux: Groups + QF sans arêtes — Draft |
| `flux-full-graph-draft` | no | Structure flux: Groups → Demis (Qualif) → Finale/Bronze (Prog + Attribution) — Draft |
| `regulation-demo` | no | Règlement hub: 4 groupes → Top 2 → QF/SF A/R · Finale · ET+TAB · Draft |
| `regulation-tie-homogeneous` | no | Confrontation tokens: Finale A/R riche · Draft |
| `confrontation-multi-round` | no | Confrontation multi-tours + phase aval vide · Draft |
| `cup-draw-pending` | no | Cup bracket + entries, **composition empty (E0)**, no pairing draw. Contrast: `cup-composition-complete` / `cup:prepared` |
| `cup-composition-partial` | no | Cup 16, composition **10/16 (E1)** — Completer les entrées |
| `cup-composition-complete` | no | Cup 16, composition **16/16 (E2)** — Modifier + tirage pending |
| `cup-qf-sf` | no | Multi-stage QF→SF: QF played, SF slots occupied, **stops before** `materialize-from-slots` |
| `cup-sf-running` | no | QF done + SF materialized ~50% played — multi-phase Running |
| `structure-materialize-recette` | no | Structure Materialize recette — G1, G3, C1–C3 (Cup 8 SingleLeg: C1 one pair placed by hand, C2 two pairs placed and one materialized, C3 drawn and materialized), R3. G2, R1, R2 were dropped: the product materializes a group phase all at once |
| `swiss-8x3` | yes | Swiss 8×3; Matchdays via `GenerateNextRound` |
| `swiss-ready` | no | Swiss Ready (0 rounds yet) — also Règlement Swiss schematic |

### Pipeline-first seeds

Every template and scenario is built with `Pipeline/CompetitionSeed`, which only calls product use cases (create, regulation, entries, rosters, configure, affectation, prepare, materialize, start, finish match, withdraw, suspend, complete, archive). A seeded state is therefore one the UI can reach.

One exception, on purpose: `structure-graph-invalid` needs a qualification aimed at a stage that does not exist, which the product never allows. Its valid graph is built through the product, then a single **forged** step (`CompetitionSeed.ForgeStageAsync`, a direct Domain mutation) adds the dangling qualification. Use `ForgeStageAsync` only for such anomalies. `invariants-exec-undecidable` needs no forging: the product accepts the Draft and refuses only when the semi is prepared.

Where they live: `draft-empty`, `registration-open`, `registration-withdrawn`, `championship` (all progress values), `championship-ready`, `championship-archived`, `groups` (all progress values), `groups-suspended`, `cup` (all progress values), `cup-qf-sf`, `cup-sf-running`, `swiss-8x3` (all progress values), `swiss-ready`, the nine `swiss-draft-empty` / `swiss-ready-*` / `swiss-running-*` / `swiss-suspended` states, `random`, and the phase-chaining states `groups-to-ko-mid`, `qual-auto-place-mid`, `qual-hybrid-auto-draw-mid`, `prog-auto-place-mid`, `qual-form-to-champ-mid` and `qual-form-champ-ready-partial` / `-ready-full` / `-running` (`Pipeline/PhaseFlowSeeds`), and the Draft authoring states `cup-draw-pending`, `cup-composition-partial` / `-complete`, `groups-draw-pending`, `groups-manual-placement`, `championship-structure-draft` and the six `flux-*-draft` graphs (`Pipeline/DraftSeeds`), and the Règlement / Confrontation states `regulation-demo`, `regulation-tie-homogeneous` and `confrontation-multi-round` (`Pipeline/RegulationSeeds`), and the QA states `structure-materialize-recette`, `ctrl-o3-mat-recette`, `resolution-freshness-qual-slot`, `deferred-participants-recette`, `cascade-replace-recette`, `freshness-actions-recette` `resolution-visual-recette`, `invariants-exec-undecidable` and `structure-graph-invalid` (`Pipeline/QaSeeds`), and the five templates (`CompetitionSeed.CreateFromRecipeAsync`, multi-phase ones in `Pipeline/TemplateSeeds`). The builder covers cup Slot draws (product draw, seeded random), multi-stage knockouts (`AddCompetitionStage`, winners → next stage places, `ApplyProgressionOutcome`) and single-leg ties decided on penalties, and Swiss (cases, round 1 from the cases, `GenerateNextRound`), and qualification from groups (`ReplaceStageQualificationIntents` to a population, to places, to a form or hybrid, then `ApplyQualification`; a partial Slot Draw fills the remaining places), progression to places or groups (winners and losers), final placement awards, standing rules and confrontation formats per round. Product rules the seeds follow: matches exist only from Ready (`championship-structure-draft` is a Draft without matches) and every group needs two teams before materialization. Templates add dataset names and logos, match sheets (lineups, goals, cards, substitutions) and kickoffs (`ApplySchedule`).

Trade-offs: each step commits on its own, like a user clicking through the app. A seed runs in a single scope, so `RequestScopedUnitOfWork` clears EF tracking around each locked write: like an HTTP request, every use case loads its stages and matches inside the competition lock. The builder reads with the read-only repository methods. Identities the executor creates (competition, team, entry, member) go through the `IIdentityGenerator` port: production registers `VersionSevenIdentityGenerator`, seeds pass `DeterministicIdentityGenerator` (name-based ids per scenario + `--seed`). Since materialization orders entries by id, the same seed gives the same competition id, entries, fixtures and results on every run. Product draws use the executor's `IRandomSource`: `SystemRandomSource` in production, `SeededRandomSource` (seeded per scenario and `--seed`) in seeds. Ids created inside aggregates (stages, matchdays, fixtures, matches, goals) still come from Domain `New()` and change between runs.

On failure, DevRunner wipes the workspace only when `--reset` was passed. Without `--reset`, data seeded earlier is kept and a partial competition may remain.

Multi-stage **templates** `coupe-de-france`, `world-cup` and `euro-across-groups` also ignore `:progress` (fixed seed contracts).

### Structure QA quick start

Each scenario runs in its own seed scope (deterministic ids). Seed the full Structure matrix:

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --scenarios championship-structure-draft,structure-graph-invalid,championship-ready,swiss-ready,groups-draw-pending,cup-draw-pending,cup-composition-partial,cup-composition-complete,registration-open,registration-withdrawn,groups-suspended,championship-archived,groups-to-ko-mid,flux-qualif-draft,flux-qual-form-draft,flux-prog-placement-draft,flux-prog-group-draft,flux-empty-relations-draft,flux-full-graph-draft,cup-qf-sf,cup-sf-running,championship:running,groups:running,cup:prepared,swiss-8x3:running
```

**Composition / Entrées QA (minimal):**

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --scenarios cup-draw-pending,cup-composition-partial,cup-composition-complete,championship-structure-draft,groups-draw-pending
```

**Entrées / Sorties / Attribution QA (Structure flux):**

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --scenarios flux-empty-relations-draft,flux-qualif-draft,flux-qual-form-draft,flux-prog-placement-draft,flux-prog-group-draft,flux-full-graph-draft,groups-to-ko-mid,cup-qf-sf
```

**Règlement / Confrontation QA:**

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --scenarios regulation-demo,regulation-tie-homogeneous,confrontation-multi-round,championship-structure-draft,swiss-ready
```
## Three PostgreSQL usages (do not mix)

| Usage | Purpose | Lifetime |
| :---- | :------ | :------- |
| **Docker Compose** | Develop against a real DB (`myclub_dev`; DevRunner requires a `*_dev` name) | Survives `docker compose down` |
| **Testcontainers** | Integration tests (default) | Destroyed after fixture |
| **External test server** | Integration tests without Docker (`MYCLUB_TEST_POSTGRES`) | Temporary databases, dropped after fixture |
| **Fake connection strings** | Mapping/DI unit tests without opening a connection | Never connect |

## Local stack (facts)

| Item | Value |
| :--- | :---- |
| Compose file | `compose.yml` |
| Image | `postgres:18` |
| Host port | `127.0.0.1:5432` (this machine only) |
| Dev Workspace DB | name **must** end with `_dev` (e.g. `myclub_dev`) |
| Host connection | User Secrets `ConnectionStrings:PlayUp` |
| Media connection (optional) | User Secrets `ConnectionStrings:Media` (defaults to PlayUp string; schema `media`) |
| DevRunner connection | User Secrets `ConnectionStrings:PlayUpDev` |
| DevRunner Media connection (optional) | Same `ConnectionStrings:Media` secret (defaults to `PlayUpDev` string) |

### Configuration

```bash
dotnet user-secrets set "ConnectionStrings:PlayUp" "Host=localhost;Port=5432;Database=myclub_dev;Username=myclub;Password=…" --project src/PlayUp/MyClub.PlayUp.Host
dotnet user-secrets set "ConnectionStrings:PlayUpDev" "Host=localhost;Port=5432;Database=myclub_dev;Username=myclub;Password=…" --project src/PlayUp/MyClub.PlayUp.DevRunner
```

The Host and DevRunner share one User Secrets store: with a separate Media database, set `ConnectionStrings:Media` once.

### What `--reset` deletes

- The `PlayUpDev` database is dropped, created again and migrated.
- Media rows are deleted. A separate Media database is migrated and keeps its other content.
- Media files are deleted from `Media:StorageRoot`.

Safety checks, all run before anything is deleted:

- The `PlayUpDev` and Media databases must have a name ending in `_dev` and a local host.
- The media folder may only hold files named by Media (`{32 hex characters}.png|jpg|webp`). Any other file or any subfolder makes DevRunner refuse the reset. `.DS_Store`, `Thumbs.db` and `desktop.ini` are ignored and left in place.

Compose creates `myclub_dev` when it initialises the volume (`POSTGRES_DB` in `.env`). If your volume was initialised with another name, set `POSTGRES_DB=myclub_dev` in `.env` and create the database once:

```bash
docker compose exec postgres psql -U myclub -d postgres -c "CREATE DATABASE myclub_dev;"
```

### Without Docker (portable PostgreSQL, Windows)

For a workstation without Docker or admin rights. No code change: only the connection string matters.

1. Download the **Windows x64 binaries zip** for PostgreSQL 18.x from <https://www.enterprisedb.com/download-postgresql-binaries> (no installer, no Windows service) and extract it to `%LOCALAPPDATA%\pgsql18` (outside the repository).
2. Initialise the cluster once (prompts for the `myclub` password):

   ```powershell
   $pg = "$env:LOCALAPPDATA\pgsql18\pgsql\bin"
   & "$pg\initdb.exe" -D "$env:LOCALAPPDATA\pgsql18\data" -U myclub -A scram-sha-256 -E UTF8 --pwprompt
   ```

3. Start it (after each reboot; listens on `localhost:5432` only) and stop it when done:

   ```powershell
   & "$pg\pg_ctl.exe" -D "$env:LOCALAPPDATA\pgsql18\data" -l "$env:LOCALAPPDATA\pgsql18\pg.log" start
   & "$pg\pg_ctl.exe" -D "$env:LOCALAPPDATA\pgsql18\data" stop
   ```

4. Run the setup: `dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --setup --no-docker`.

Integration tests can use this server too: see **Integration tests without Docker**.

### Integration tests without Docker

Set `MYCLUB_TEST_POSTGRES` to the connection string of a running PostgreSQL server. Each fixture then creates its own `myclub_test_*` databases on it and drops them when it ends, instead of starting a container:

```powershell
$env:MYCLUB_TEST_POSTGRES = "Host=localhost;Port=5432;Database=postgres;Username=myclub;Password=…"
dotnet test
```

The database named in the connection string is only used to create and drop the test databases. Without the variable, the tests use Testcontainers as usual; CI does not set it.

Limits:

- Use PostgreSQL 18, the version of the containers and of CI.
- The account must be a superuser, as in the containers: some tests change server parameters or terminate sessions. The `myclub` account created by `initdb` above is one.
- All test processes share the server, so its `max_connections` applies to the whole run (the default, 100, is usual). If tests fail with `too many clients already`, raise it.
- A run that is stopped before the end leaves its databases behind. When no test is running, drop them with:

  ```powershell
  "SELECT format('DROP DATABASE %I WITH (FORCE)', datname) FROM pg_database WHERE starts_with(datname, 'myclub_test_') \gexec" | & "$pg\psql.exe" -h localhost -U myclub -d postgres
  ```

## DevRunner examples

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --list
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --list-templates

dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --templates ligue-1:prepared,world-cup:finished
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios groups:running,cup:finished
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios swiss-8x3:prepared
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios cup-qf-sf,cup-sf-running,groups-to-ko-mid
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios championship-ready,groups-suspended,championship-archived
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios random:prepared --seed 7
```

Generation demos: `--templates ligue-1:finished` (Championship Outcome) · `--templates coupe-de-france` (cup + intents + draws + Outcome) · `--templates world-cup` (Groups→KO+Bronze + Outcome) · `--templates euro-across-groups` (AcrossGroups best thirds + Outcome) · `--scenarios cup-qf-sf` (mid-bracket from-slots) · `--scenarios swiss-8x3:running` (Swiss progressive rounds). See **Structure QA quick start** above for the full Structure matrix.

Reset is refused unless the DB name ends with `_dev`, the host is localhost/loopback, and the environment is not Production. Host has **no** reset/seed capability.

## Unsupported legacy regulation JSON (Progression / FinalRanking)

Cup V1 Paths are **PairKey-only** (`SourcePairKey` = `BracketPair.PairKey`). There is **no** application migration, dual-read, or fallback from the former FixtureId-based path identity (`SourceFixtureId`, Guid `"N"` as PairKey).

Data produced under that old model is **outside the supported contract**. Loading or applying it fails explicitly.

For a local `*_dev` database that still holds such rows: **purge and reseed** with DevRunner (`--reset` + templates/scenarios). Do not add compatibility code in Host or Domain.

## EF Core migrations (local Host DB)

Restore the local tool first (`dotnet tool restore` — see `.config/dotnet-tools.json`).

Apply pending migrations (Play’Up context). The Host is the startup project so connection strings / User Secrets resolve; it references two DbContexts, so every `dotnet ef` command names one with `--context`:

```bash
dotnet ef database update --context PlayUpDbContext --project src/PlayUp/MyClub.PlayUp.Infrastructure --startup-project src/PlayUp/MyClub.PlayUp.Host
```

Media (schema `media`):

```bash
dotnet ef database update --context MediaDbContext --project src/Media/MyClub.Media.Infrastructure --startup-project src/PlayUp/MyClub.PlayUp.Host
```

**EF Core 11:** create a migration and apply it in one step with `--add` (name required as the migration argument):

```bash
dotnet ef database update MigrationName --add --context PlayUpDbContext --project src/PlayUp/MyClub.PlayUp.Infrastructure --startup-project src/PlayUp/MyClub.PlayUp.Host
```

Use `--add` only when you intentionally create a new migration; day-to-day “bring my local DB up to date” remains plain `database update` without `--add`.

Runtime note (no code change required): projects targeting `net11.0` use the .NET 11 runtime-async implementation by default.

## Useful commands

| Command | Purpose |
| :------ | :------ |
| `docker compose up -d --wait` | Start PostgreSQL and wait until it accepts connections |
| `dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --scenarios groups:running` | Reset + seed |
| `dotnet test --filter Category!=Integration` | Fast suite |
| `dotnet test` | Full suite (Docker required for Integration) |
