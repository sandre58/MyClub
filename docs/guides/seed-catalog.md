# Seed catalog (DevRunner)

The templates and scenarios DevRunner can seed into a local `*_dev` database. Set up the database first: [getting started](getting-started.md). Connections and what `--reset` deletes: [local persistence](local-persistence.md).

## DevRunner examples

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --list
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --list-templates

dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --templates ligue-1:prepared,world-cup:finished
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios groups:running,cup:finished
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios swiss-8x3:prepared
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios cup-qf-sf,cup-sf-running,groups-to-ko-mid
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios championship-ready,groups-suspended,championship-archived
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --scenarios championship:prepared --seed 7
```

Generation demos: `--templates ligue-1:finished` (Championship Outcome) · `--templates coupe-de-france` (cup + intents + draws + Outcome) · `--templates world-cup` (Groups→KO+Bronze + Outcome) · `--templates euro-across-groups` (AcrossGroups best thirds + Outcome) · `--scenarios cup-qf-sf` (mid-bracket from-slots) · `--scenarios swiss-8x3:running` (Swiss progressive rounds). See [Structure QA quick start](#structure-qa-quick-start) below for the full Structure matrix.

## Progress (`prepared` | `running` | `finished`)

Applies to **templates** and most **structured scenarios** (`championship`, `groups`, `cup`, `swiss-8x3`):

| Value | Meaning |
| :--- | :------ |
| `prepared` | Structure ready; matches Scheduled (Swiss: Running, round 1 scheduled); no / incomplete results |
| `running` | ~50% matches Finished (default when omitted). Swiss: round 1 finished + round 2 half-played |
| `finished` | All matches Finished; competition Completed. Swiss: all planned rounds generated then finished |

Syntax: `id` or `id:progress` (e.g. `ligue-1:prepared`, `groups:finished`, `swiss-8x3:running`).

Every other scenario is a fixed state and does **not** accept `:progress`; the **Progress?** column of the [scenario table](#scenarios) lists each one.

### Aliases (compat — do not change silently)

| Alias | Resolves to | Notes |
| :--- | :---------- | :---- |
| `group-stage-mid` | `groups:running` | Historical shorthand |
| `finished` | `groups:finished` | Means that scenario, not “any finished seed” |
| `knockout-qf` | `cup:running` | **Historical only** — single-round cup (~16 teams, ~50% played). **Not** QF→SF. Multi-stage / from-slots demo = `cup-qf-sf` (no redirect). |

## Catalog taxonomy

| Catalog | CLI | Intention |
| :--- | :--- | :-------- |
| **Templates** | `--templates` | Inspired competitions (real competition names; fictional clubs, players and crests). Approximation modulo Domain — not UX mid-states. |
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

- **Rosters** — fictional squads from `Generators/squads.json` (invented player and staff names) on every dataset club, declared with `AddDeclaredMembers` (one write per squad: one `AddDeclaredMember` per player made every seed several times slower on PostgreSQL)
- **Competition dates** — the dataset window (`scheduledStart` / `scheduledEnd`)
- **Match kickoffs** — a subset of matches get a `MatchPlacement` (date + dummy resource); others stay undated
- **Match sheets, goals, assists, cards, substitutions** — filled through the match use cases on the first four matches of the last matchday or round each phase plays (`:running` / `:finished` / fixed completed templates); earlier matches keep a bare result. A sheet is about fifty use cases, one transaction each, so a sheet on every played match made template seeds several times slower on PostgreSQL. The template regulation authorizes yellow + red.

**Seed logos (internal only):** generated crests under `MyClub.PlayUp.Development/Assets/seed-logos/` (`teams/` and `competitions/`). Datasets reference relative paths (e.g. `teams/as-navadard.png`); DevRunner imports them into Media on seed (`logo_media_id`). The crests are invented, not club or competition artwork, and are not product design-system assets.

### Local seed data (optional, never committed)

Set `MYCLUB_DEV_SEED_DATA` to a folder on your machine to replace the generated data with your own. Keep the folder out of Git: `.local/` is already ignored, so `.local/seed-data` works. The folder mirrors the embedded layout:

- `datasets/<key>.json`: same shape as the embedded datasets. The `key` property inside the JSON selects which embedded dataset is overridden; the filename does not have to match that key.
- `squads.json`: same shape as `Generators/squads.json`; replaces the squad overlay. Teams missing from it get generated rosters.
- `logos/<asset path>`: for example `logos/teams/<slug>.png`; replaces the logo with the same relative path.

Missing entries fall back to the embedded data. The variable is read when the seed runs; it fails only when it names a folder that does not exist.

## Scenarios

| Id | Progress? | Notes |
| :--- | :--- | :---- |
| `empty-workspace` | no | Empty Accueil list |
| `draft-empty` | no | Draft, 0 entries |
| `registration-open` | no | Partial registration (3/16) — construction problem |
| `registration-withdrawn` | no | Championship Running then 1 forfait (Withdraw) — operational problem |
| `championship-structure-draft` | no | Championship with full composition, no matches yet, stays Draft (Structure E4 + Règlement championnat schematic) |
| `structure-graph-invalid` | no | Poules → Barrages → Finale/Bronze Draft with missing qual slots + multi-dest progression — Structure Topology / anomaly QA |
| `championship-ready` | no | Championship Ready (not started) |
| `championship-archived` | no | Championship Completed then Archived |
| `championship` / `groups` / `cup` | yes | Mono progressive. Cup = pairing draw applied + single principal round. Progressive seeds assign full root composition. |
| `groups-suspended` | no | Groups mid-results then Suspended |
| `groups-draw-pending` | no | Groups + pot DrawRules + full composition, empty groups — Draft awaiting draw (E4) |
| `groups-manual-placement` | no | Three competitions: an empty manual grid (2×4), pot rules with an empty grid (2×4), and a Ready one (groups of 3 and 4) that already has matches |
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
| `ctrl-o3-mat-recette` | no | CTRL-O3-MAT recette S1–S8: S1–S4 and S8 Suspended production gate; S5–S7 Cup Ready (bracket / population) |
| `resolution-freshness-qual-slot` | no | Finished league with qualification applied to a Terminal slot — occupants start current |
| `resolution-visual-recette` | no | One competition per reachable staleness case: rule replaced, upstream result, upstream phase, empty selection, population, group, withdrawal |
| `deferred-participants-recette` | no | Semi-final planned before resolution, then one side and the other filled by Apply; a group standing ignores the deferred cup match |
| `cascade-replace-recette` | no | Stale qualification chains: unplayed downstream match, played one, three-level chain, completed phase, direct assignment |
| `freshness-actions-recette` | no | Stale qualification with an upstream-stale progression, then empty selection, unmet points condition and drawn tie, with their attention rows |
| `invariants-exec-undecidable` | no | Semi → Final places with a progression that needs penalties but has none — preparing the semi is refused (`ConfrontationUndecidable`) |
| `swiss-8x3` | yes | Swiss 8×3; Matchdays via `GenerateNextRound` |
| `swiss-ready` | no | Swiss Ready (0 rounds yet) — also Règlement Swiss schematic |
| `swiss-draft-empty` | no | Swiss 8×3 Draft, entry cases empty (not Ready yet) |
| `swiss-ready-cases-full` | no | Swiss 8×3 Ready: cases S1–S8 filled, no round 1 matches |
| `swiss-ready-manual-partial` | no | Swiss 8×3 Ready: 2 teams placed by hand (S1–S2), other cases empty, draw rules set |
| `swiss-ready-odd-7` | no | Swiss 7×3 Ready: cases empty, Exempt case visible (odd team count) |
| `swiss-ready-partial-matches` | no | Swiss 8×3 Ready: pair P1 complete with its match, other cases empty |
| `swiss-ready-r1-complete` | no | Swiss 8×3 Ready: cases filled and all round 1 matches created; round 1 can be removed before start |
| `swiss-running-r1-complete` | no | Swiss 8×3 Running: round 1 finished, round 2 not generated |
| `swiss-suspended` | no | Swiss 8×3 Suspended: round 1 played, round 2 partially played |

### Pipeline-first seeds

Every template and scenario is built with `Pipeline/CompetitionSeed`, which only calls product use cases (create, regulation, entries, rosters, configure, affectation, prepare, materialize, start, finish match, withdraw, suspend, complete, archive). A seeded state is therefore one the UI can reach.

One exception, on purpose: `structure-graph-invalid` needs a qualification aimed at a stage that does not exist, which the product never allows. Its valid graph is built through the product, then a single **forged** step (`CompetitionSeed.ForgeStageAsync`, a direct Domain mutation) adds the dangling qualification. Use `ForgeStageAsync` only for such anomalies. `invariants-exec-undecidable` needs no forging: the product accepts the Draft and refuses only when the semi is prepared.

Where they live: `draft-empty`, `registration-open`, `registration-withdrawn`, `championship` (all progress values), `championship-ready`, `championship-archived`, `groups` (all progress values), `groups-suspended`, `cup` (all progress values), `cup-qf-sf`, `cup-sf-running`, `swiss-8x3` (all progress values), `swiss-ready`, the eight `swiss-draft-empty` / `swiss-ready-*` / `swiss-running-*` / `swiss-suspended` states, and the phase-chaining states `groups-to-ko-mid`, `qual-auto-place-mid`, `qual-hybrid-auto-draw-mid`, `prog-auto-place-mid`, `qual-form-to-champ-mid` and `qual-form-champ-ready-partial` / `-ready-full` / `-running` (`Pipeline/PhaseFlowSeeds`), and the Draft authoring states `cup-draw-pending`, `cup-composition-partial` / `-complete`, `groups-draw-pending`, `groups-manual-placement`, `championship-structure-draft` and the six `flux-*-draft` graphs (`Pipeline/DraftSeeds`), and the Règlement / Confrontation states `regulation-demo`, `regulation-tie-homogeneous` and `confrontation-multi-round` (`Pipeline/RegulationSeeds`), and the QA states `structure-materialize-recette`, `ctrl-o3-mat-recette`, `resolution-freshness-qual-slot`, `deferred-participants-recette`, `cascade-replace-recette`, `freshness-actions-recette` `resolution-visual-recette`, `invariants-exec-undecidable` and `structure-graph-invalid` (`Pipeline/QaSeeds`), and the five templates (`CompetitionSeed.CreateFromRecipeAsync`, multi-phase ones in `Pipeline/TemplateSeeds`). The builder covers cup Slot draws (product draw, seeded random), multi-stage knockouts (`AddCompetitionStage`, winners → next stage places, `ApplyProgressionOutcome`) and single-leg ties decided on penalties, and Swiss (cases, round 1 from the cases, `GenerateNextRound`), and qualification from groups (`ReplaceStageQualificationIntents` to a population, to places, to a form or hybrid, then `ApplyQualification`; a partial Slot Draw fills the remaining places), progression to places or groups (winners and losers), final placement awards, standing rules and confrontation formats per round. Product rules the seeds follow: matches exist only from Ready (`championship-structure-draft` is a Draft without matches) and every group needs two teams before materialization. Templates add dataset names and logos, match sheets (lineups, goals, cards, substitutions) and kickoffs (`ApplySchedule`).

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
