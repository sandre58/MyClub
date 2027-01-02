# Play'Up Host HTTP contract (Phase 12.8)

Stable conventions for the Play'Up Minimal API consumed by the Phase 13 frontend.

## Base path

Every API and media route is under `/api`; `Location` headers are too. The health probes (`/health`, `/health/ready`) stay at the root. Paths without the prefix belong to the web client, and page links returned in payloads (such as `remediation.href`) are not prefixed.

## Serialization

| Kind | JSON representation |
| :--- | :--- |
| `Guid` | string |
| Enums | **string** (enum member name only), e.g. `"Running"` — not numeric |
| Property names | camelCase (ASP.NET Core defaults) |

Host configures a dedicated enum converter via `ConfigureHttpJsonOptions`. Request enums accept the member name only (any casing; surrounding spaces tolerated). Integers, numeric strings, and comma-separated lists are refused. Domain enum numeric values are unchanged and unused on the wire.

### Enums exposed on HTTP responses / request bodies

| Enum | Typical fields |
| :--- | :--- |
| `CompetitionStatus` | workspace / overview / structure / consultation / detail `status` |
| `CompletionMode` | completion mode on workspace / overview / consultation / detail |
| `EntryStatus` | entry rows |
| `StageStatus` | stage / structure format / overview operational focus |
| `MatchStatus` | match list / detail / consultation results |
| `ResultType` | match detail / finish request / consultation |
| `DrawResolutionKind` | draw summaries / stage overview / overview draws |
| `DrawStatus` | draw summaries / stage overview / overview draws |
| `DrawResolutionState` | draw summaries / stage overview / overview draws |
| `StructureFormatKind` | structure / consultation format (`Championship` \| `Groups` \| `Cup` \| `Swiss`) |
| `MatchGenerationFormat` | structure `structure.matchGenerationFormat`; `ConfigureStructureRequest.matchGenerationFormat` (`SingleRoundRobin` \| `DoubleRoundRobin`) |
| `ProgressionOutcome` | progression-rules intents / final-ranking-rules paths (`Winner` \| `Loser`) |
| `RankingCriterion` | standing-rules / competition regulation (`Points` \| `GoalDifference` \| `GoalsFor` \| `GoalsAgainst` \| `Wins` \| `HeadToHead`) |
| `HeadToHeadMode` | standing-rules / competition regulation (`SinglePass` \| `Recursive`) |

## Named response contracts (Phase 12.8)

### `GET /api/competitions/{id}/consultation` → `ConsultationViewDto`

- The response carries codes only for the format: `formatKind` describes the first phase and is `null` when that phase has no structure or when there is no phase (`structure.stages` is then empty). Clients provide the labels.
- `standings.applicable` is `true` as soon as any phase produces a table, whatever its position.
- When not applicable, `standings.notApplicableReason` is `CupFormat` if every phase is a cup, otherwise `NoStructure`.

### `GET /api/competitions` → `CompetitionListItemDto[]`

Organizer list, name then id order. `scheduledStart` / `scheduledEnd` are the **declared** competition dates (`DateTimeOffset?`), not Overview operational min/max kickoff. Null when unset.

```json
{
  "id": "<guid>",
  "name": "…",
  "status": "Draft",
  "shortName": null,
  "logoMediaId": null,
  "scheduledStart": null,
  "scheduledEnd": null
}
```

### `POST /api/competitions` → 201 `WorkspaceSummaryDto`

Creates a competition in `Draft`. Body: `CreateCompetitionRequest` `{ "name": "…" }`. Response body is `WorkspaceSummaryDto`. `Location` is `/api/competitions/{competitionId}/workspace`.

| HTTP | When |
| :--- | :--- |
| **201** | Created |
| **400** | Invalid name (`Competition.NameInvalid`) or unreadable body |
| **409** | — |

### `GET /api/competitions/{competitionId}/workspace` → 200 `WorkspaceSummaryDto`

Organizer workspace summary (lifecycle, next action codes). No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | Competition not found (`Application.CompetitionNotFound`) |

### `GET /api/competitions/{competitionId}/matches-hub` → 200 `MatchHubViewDto`

Match hub read for the organizer. No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | Competition not found (`Application.CompetitionNotFound`) |

### `GET /api/competitions/{competitionId}/attention` → 200 `NeedsAttentionDto`

Needs-attention situations for the organizer (blocking subset used by Overview `attentionSummary`). No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | Competition not found (`Application.CompetitionNotFound`) |

### `GET /api/competitions/{competitionId}` → `CompetitionDetailDto`

Stages + entries for the organizer. **Not** the Vue d'ensemble hub — that is `GET …/overview`.

### `GET /api/competitions/{competitionId}/overview` → `OverviewViewDto` (Phase 16.1)

Aggregated Overview Read projection (Application interpretation). Does **not** replace workspace / structure / attention endpoints.

**String strategy:** organizer-facing copy is **not** on the wire. The API exposes **codes + structured facts** only; the SPA maps codes to i18n labels. Exception diagnostics remain English on ProblemDetails.

```json
{
  "competitionId": "<guid>",
  "name": "…",
  "status": "Draft",
  "completionMode": null,
  "cycleReading": { "code": "Construction" },
  "preparationFocus": "Setup",
  "calendarSummary": null,
  "competitionOutcome": null,
  "constructionDimensions": {
    "teams": { "prominence": "Present", "facts": { "activeCount": "1", "minimumTeams": "2" } },
    "structure": { "prominence": "Present", "facts": { "formatKind": "None" } },
    "regulation": {
      "prominence": "Present",
      "competition": {
        "minimumTeams": 2,
        "maximumTeams": 256,
        "durationPerPeriod": 45,
        "numberOfPeriods": 2,
        "winPoints": 3,
        "drawPoints": 1,
        "lossPoints": 0
      },
      "stage": {
        "stageId": "<guid>",
        "stageName": "…",
        "hasDrawRules": false,
        "numberOfPots": null,
        "hasQualificationRules": false,
        "qualificationPathCount": 0,
        "hasProgressionRules": false,
        "progressionPathCount": 0,
        "hasTieFormat": false
      },
      "competitionRegulationMutable": true,
      "transitionReadiness": [
        {
          "transition": "Draw",
          "ready": false,
          "blockerCodes": ["InsufficientParticipants", "MissingStage"]
        },
        {
          "transition": "MaterializeMatches",
          "ready": false,
          "blockerCodes": ["InsufficientParticipants", "MissingStage"]
        }
      ]
    },
    "matches": { "prominence": "Absent", "facts": { "total": "0" } }
  },
  "operationalFocus": {
    "stages": [{ "stageId": "<guid>", "name": "…", "status": "Draft" }],
    "draws": [{
      "stageId": "<guid>",
      "drawId": "<guid>",
      "kind": "Pairing",
      "status": "Draft",
      "resolutionState": "Resolved",
      "isApplied": false
    }],
    "matchCounts": {
      "live": 0, "scheduled": 0, "finished": 0, "postponed": 0, "cancelled": 0, "total": 0
    },
    "swissByes": [],
    "recentUnit": null,
    "nextUnit": null,
    "standingCompact": null,
    "referenceStageGameRules": null
  },
  "situations": [{
    "source": "InsufficientParticipants",
    "nature": "Blocking",
    "targetType": "Structure",
    "targetId": "<guid>",
    "matchId": null,
    "actionable": true,
    "actionCode": "AddEntry",
    "impactCode": "BlocksConstruction",
    "params": { "minimumTeams": "2", "activeCount": "0" }
  }],
  "attentionSummary": { "count": 1, "items": ["…same situation objects…"] },
  "availableActions": [{
    "code": "AddEntry",
    "guaranteed": false,
    "stageId": null,
    "drawId": null,
    "matchId": null,
    "fixtureId": null,
    "fixtureIds": null,
    "params": null
  }],
  "naturalProgression": null,
  "closureHint": { "canCompleteNormally": false, "blockerCodes": [], "placesLockedByCompletion": 0 },
  "canDelete": true
}
```

Contract notes:

- `status` is the Domain lifecycle status — distinct from `situations` / attention.
- `cycleReading.code`: `Construction` | `InProgress` | `Completed` | `Archived` (Suspended → `InProgress` + informational situation `CompetitionSuspended`).
- `preparationFocus`: Host-owned Préparation sub-situation — **not** a cycle code. Wire values: `Setup` | `GeneratedCalendar`.
  - V1 `GeneratedCalendar` iff **all**: `cycleReading = Construction` · format = `Championship` · `status = Ready` · `matchCounts.total > 0`.
  - Otherwise `Setup` (includes Draft+matches, Ready without matches, Swiss/Cup/Groups, Running+).
  - SPA composes Préparation variants from this field only — must **not** infer from `Ready && total > 0`.
  - Header/Shell pill stays **Préparation** (Domain status / cycle UI) — no « Calendrier » cycle label.
- `calendarSummary`: overview calendar synthesis when `preparationFocus = GeneratedCalendar`; otherwise `null`.
  - Shape: `{ matchdayCount, matchCount, matchdays: [{ matchdayNumber, matchCount }], nextMatch? }` where `nextMatch` is `{ matchId, stageId, matchdayNumber?, scheduledAt?, homeDisplayName, awayDisplayName }` (first upcoming `Scheduled`, placements preferred).
  - Matchdays come from the **primary** Championship stage (may still be Draft/Ready) — not ReferenceStage (Running/Completed).
  - `matchdays` preview capped (Host `CalendarPreviewMatchdayLimit` = 3). Not a Match hub dump.
- `competitionOutcome`: derived final placements for Terminée Résultat surface (Read only — not Domain persistence).
  - Shape: `{ places: [{ rank, entryId, displayName }, …], presentation: "Winner" | "Podium" }` — **only determined** placements (gaps allowed; missing ranks are **not** invented).
  - `presentation` is a **Host UX hint** (not Domain): `Winner` = hero vainqueur; `Podium` = Top-3 mise en scène. Independent of `standingCompact`.
  - A played match is a finished `Played` result with both teams known. Forfeit, walk-over, double forfeit, organizer `Administrative` result, cancelled match, and Swiss bye do not count.
  - Withdrawn teams stay in the standings and are omitted from `competitionOutcome`.
  - Projection asks *which truth sources determine final placements for this competition?* — not a blind Standing ∪ awards merge:
    1. If any stage has `FinalRankingRules` and decided fixtures → places from `ResolveFinalRankings` (Cup / classification / consolantes).
       - Presentation is computed on the awarded places before withdrawn teams are omitted.
       - Unique rank 1 with ranks 2 and 3 present → `Podium` (e.g. World Cup Final+Bronze). After a withdrawal, `Podium` stays while rank 2 or rank 3 remains; if both are omitted, presentation becomes `Winner`.
       - Unique rank 1 without full Top-3 → `Winner` (e.g. Cup final only).
       - No unique rank 1, withdrawn winner, or no played match in the competition → `null` (no fake champion). Award places that become unpresentable do not fall back to Standing.
       - Remaining teams keep their awarded ranks; omitted ranks are not filled.
    2. Else if format is `Championship` or `Swiss` → Overall Standing of ReferenceStage, withdrawn teams omitted, remaining teams renumbered from 1.
       - No played match in the reference phase, no eligible team, or a complete tie for first place → `null`.
       - A complete tie is counted only when at least two eligible teams remain in the same group after every ranking criterion.
       - Publication stops before the first such tie among the places that would occupy ranks 1–3, including a tie between the third and fourth eligible teams.
       - One published team → `Winner`. Two or more published teams → `Podium`.
    3. Else `null` (e.g. Groups-only without global ranking rule; Cup without FinalRankingRules; Groups followed by a final Championship).
  - Also `null` when: not Completed/Archived · `completionMode = Abandoned` · `completionMode = Administrative` · no presentable Result.
  - SPA Résultat consumes `presentation` + `places`; **Classement** Terminée uses `standingCompact` when projected (independent). Classements nav remains full consultation.
- No `label` / `reason` / `summary` / cycle `note` fields — SPA i18n owns copy (`source` + `params` → reason templates; `impactCode` → impact copy).
- Situation identity = `source` + `targetType` + `targetId` (stable; not translated text).
- `actionable` is Host-projected (`true` iff `actionCode` is set). SPA must not infer actionability from `source`.
- `impactCode` is optional (`BlocksConstruction` | `BlocksDraw` | `BlocksProgression` in V1). Omit when not reliably derivable.
- Nature V1: `Blocking` | `Informational` only. Richer natures (e.g. Opportunity) remain OPEN — opportunities live in `availableActions` / `naturalProgression`.
- `draws[].isApplied` is Application-derived (Publish ≠ Apply). Domain has no Applied status. For a Group draw it is true when the published resolution still occupies the stage for every drawn team (resolution minus `FixedGroups`). When that draw has no drawn team, every resolution row must still be in its group. Editing a fixed team does not leave the applied state unless the draw has no drawn team. Slot applied state is unchanged.
- `GET /api/stages/{stageId}` draw lines include `actions` (`cancel`, `release`, `apply`, `publishAndApply`, `redo`). Each action is `{ state: "Hidden" | "Available" | "Blocked", blockCode?, blockDetail? }`. `blockDetail` is present only on a Group `redo` blocked by the shared launch rule, and uses the same fragments as `drawCreateLaunch.blockDetail`. It is omitted when null. `release.drawnTargetCount` is the number of **drawn targets in this execution's resolution** (Slot: `SlotResults` minus `FixedSlots`; Group: `DrawnEntries` — same set `releasableCount` is derived from, without last-author filtering). `release.releasableCount` counts only **drawn targets** (Slot: resolution minus `FixedSlots`; Group: `DrawnEntries`) where this Cancelled execution is still the **last drawn author** on that target, aligned on stage, not a direct assignment, and not Cup Qualification / Progression / Directe provenance (Group: same via `GroupResolutionProvenances` — no new schema). When another Published draw is still applied, an older Cancelled draw is `Blocked` with `Application.DrawReleaseFailure`, `releasableCount` 0, and `releaseCandidateDrawId` null (fiche CTA hidden). `releaseCandidateDrawId` is the most recent Cancelled draw with `releasableCount >= 1` unless that draw is Blocked while an older Cancelled draw is `Available` with count ≥ 1 — then null (fiche shows nothing). A Cancelled draw published then cancelled without Apply leaves no drawn author (historical “hole”; count stays 0). Group release may leave a team manually re-placed after liberate (accepted residue; no new provenance). `Available` does not guarantee the command succeeds. A closed competition hides every action; the executor still rejects the command.
- `GET /api/stages/{stageId}` also carries the Tirage read model below (`inputsIntent`, `origin`, `displayMetrics`, `slotDisplayCells`, `slotDrawDisplayMetrics`). The SPA does not recompute vacant places, unplaced teams, or display origin.
- `attentionSummary` is a **derived subset** of `situations` where `nature === "Blocking"` — not a second independent list / ranking. That Blocking set is **Needs Attention only** (same ensemble as `GET /attention`): `InsufficientParticipants`, `DrawNoSolution`, `QualificationPending` / `Conflict`, `ProgressionPending` / `Conflict`, `TieUndecided`.
- Structure readiness / construction blockers (`MissingStage`, `MissingStructure`, `MissingPotRules`, `CupBracketInvalid`, `StructureGraphInvalid`, capacity/execution readiness blockers, …) stay on Structure readiness / Config / Teams surfaces — **not** Overview situations / `attentionSummary`. `InsufficientParticipants` reaches Attention only via Needs Attention (not a second org-blocker merge).
- `constructionDimensions.regulation` (Phase 16.4): factual Competition summary (`competition`) + optional Stage regulation flags (`stage`) + `competitionRegulationMutable` + `transitionReadiness[]`. **No** global `isValid` / `isSatisfactory`.
- `transitionReadiness[].transition`: `Draw` | `MaterializeMatches` | `MaterializeFromOccupiedSlots` | `GenerateNextRound`. `Draw` / `MaterializeMatches` reuse Structure readiness (construction). `MaterializeFromOccupiedSlots` is a **distinct** Cup opportunity (occupied slots not yet covered by complete SlotA/B fixtures) and may appear while competition is Draft/Ready/**Running** when a target Cup stage is still Draft/Ready. **Championship** omits `Draw`. **Swiss** uses the same slot `Draw` as Cup. **Cup** and **Swiss** omit `MaterializeMatches` (`ReadyForMaterialization` is always false — fixtures come from `materialize-from-slots`). **Swiss** projects `GenerateNextRound` (ready from round 2, when the stage is Running, the previous round is Finished, and rounds remain).
- `transitionReadiness` for Draw / MaterializeMatches reuses Structure readiness (`ReadyForDraw` / `ReadyForMaterialization`) and the same blocker codes as Structure / Situations — not a parallel validation system. **Cup** never uses the MaterializeMatches skeleton path; use `MaterializeFromOccupiedSlots` after Slot draw/apply. From-slots uses its own opportunity check; the Overview projects that transition **only when ready** (no standing `InsufficientOccupiedSlots` regulation gap during early Cup construction). Swiss `GenerateNextRound` does **not** create round 1. `POST …/swiss/generate-next-round` when the next round is 1 returns **409** `Application.SwissRoundOneRequiresCaseMaterialization` (place teams in the phase cases, then `POST …/matches/materialize-from-slots`). `GET …/swiss/next-round-preview` at round 1 returns **200** with `ready: false`, `blockerCodes` containing `Application.SwissRoundOneRequiresCaseMaterialization`, and no pairs or fingerprint. Rounds 2 and later stay on these two calls while the stage is **Running**. Blockers include `Application.SwissRoundOneRequiresCaseMaterialization` | `SwissStageNotRunning` (Draft) | `SwissStageSuspended` | `SwissCompetitionLifecycleBlocked` | `SwissStartPhaseForNextRound` (Ready with round 1 already created) | `SwissAwaitingRoundResults` | `SwissRoundsComplete` | `SwissInsufficientParticipants` | `SwissPhaseRosterIncomplete` | `SwissNoLegalPairing`. A repeated `generate-next-round` is refused and creates nothing (see that endpoint). **Swiss Start (Ready)**: every case must be filled (the message names the empty case, `Application.StartBlockedIncompleteEntryRound`) and every entry-round pair must have its matches (`Application.StartBlockedUnmaterialized`). A Ready phase may hold placed cases without matches. Removing round 1 while the phase is Running → **409** `Application.SwissRoundOneRemovalBlockedRunning` (cancel the start, then remove the round). Forfeit of a team on a Ready round 1 follows the Cup: matches end by forfeit and the team keeps its case.
- Structure facts may include `swissRoundCount` / `swissByeCount` when Kind is Swiss. `operationalFocus.swissByes[]` lists recorded bye pairing events (`roundIndex`, `entryId`, `entryDisplayName`) — **not** fixtures/matches.
- `operationalFocus.recentUnit` / `nextUnit`: temporal sport units on **ReferenceStage** only (Championship/Groups/Swiss → Matchday; Cup → Round). Full unit, **no** silent truncation.
  - `recentUnit` = highest-order unit with ≥1 `Live` or `Finished` match (includes that unit’s `Scheduled` matches). Null → SPA empty state « Dernières » (card still shown in En cours).
  - `nextUnit` = first unit with order strictly greater than `recentUnit` that has matches; before kickoff (`recentUnit` null) = first unit with matches. Null → SPA empty state « Prochaines ».
  - Shape: `{ stageId, stageName, unitKind, unitKey, matchdayNumber?, roundName?, matchCount, matches[] }` where each match is `{ matchId, stageId, status, scheduledAt?, homeDisplayName, awayDisplayName, score? }` (`score` only when Finished; Domain has no in-progress score/minute).
  - No separate `liveMatches` panel — Live is a status inside `recentUnit` (SPA badge).
  - Distinct from `preparationFocus` / `calendarSummary` (Préparation calendar overview — not En cours temporal units).
- `operationalFocus.referenceStageGameRules`: machine facts for En cours **Règlement** from **ReferenceStage** only (`null` when none). SPA selects 2–3 explanatory facts by `formatKind` — does not dump all fields.
  - Includes standing points, match duration, extra-time / shootout presence, effective tie legs / aggregate, optional `swissPlannedRounds`.
  - Distinct from `constructionDimensions.regulation` (construction readiness + competition summary / primary-stage flags).
- `operationalFocus.standingCompact`: compact standing for pilotage derived from **ReferenceStage** only:
  - ReferenceStage = first `StageIds[i]` with `Stage.Status` in (`Running`, `Suspended`), else last `StageIds[i]` with `Completed`, else none → `standingCompact` null.
  - For Vue d’ensemble display, **Suspended = Running**. Multiple active candidates → first wins (no error in V1).
  - Shape: `{ stageId, stageName, tables[] }` where each table is `{ scope, groupId?, groupName?, rows[] }` (Pos · displayName · played · points — **all** rows, no silent top-N truncation).
  - Championship / Swiss → one `Overall` table. Groups → **all** group tables for that stage (SPA may show one at a time).
  - Cup / no standing for ReferenceStage → null.
  - Projected only when competition is Running / Suspended / Completed / Archived.
  - Same `CalculateStanding` path as Consultation (`ProjectStandingsForStage`) — not a second ranking algorithm.
- Natural progression prefers **from-slots** over Championship/Groups `MaterializeMatches` when both apply (multi-stage).
- `naturalProgression` (Draft / Ready): **0 or 1** structural tip from `availableActions` in fixed priority — `ApplyProgression` → `ApplyQualification` → `MaterializeFromOccupiedSlots` → `GenerateNextRound` → `PrepareStage` → `StartStage` → `MaterializeMatches` → `PublishAndApplyDraw` → `ApplyDraw`. **`null` is a valid calm Construction state** (no `ContinueStructure` fallback; SPA hides the card unless a lifecycle Prepare/Start competition action is available alone). Distinct from `availableActions` and from À traiter. `AddEntry` is never a tip.
- `naturalProgression` (Running / Suspended): **0 or 1** structural tip from `availableActions` in fixed priority — `ApplyProgression` → `MaterializeFromOccupiedSlots` → `GenerateNextRound` → `PublishAndApplyDraw` → `ApplyDraw` → `ApplyQualification` → `PrepareStage` → `StartStage` → `MaterializeMatches` → `CompleteCompetition`. **`null` is a valid calm state** (no `OpenMatches` fallback; SPA hides the card). Distinct from `availableActions` and from À traiter.
- Overview `ApplyQualification`: `stageId` is the **source** phase whose qualification paths would be applied; `params.stageName` is that source phase name. One action is projected per applicable source, in competition stage order. `guaranteed` remains `false`. A source is omitted when any of its paths is blocked or targets a completed destination; qualification attention items stay visible.
- `naturalProgression` (Completed / Archived): **`null`** — no Overview tip (consultation is not a “next action”; `OpenConsultation` may still appear on other surfaces such as workspace).
- Absence of optional Stage families (`hasDrawRules: false`, …) is a **fact**, not an automatic invalidity claim.
- Competition Prepare/Start/Suspend/Resume are Host-exposed (`POST …/prepare`, `POST …/start`, `POST …/suspend`, `POST …/resume`) and projected as Overview `availableActions` (`PrepareCompetition` / `StartCompetition` / `SuspendCompetition` / `ResumeCompetition`) when Domain preconditions appear satisfied. They are **not** elevated to `naturalProgression`. SPA shows Prepare/Start on Prochaine action **only when** `naturalProgression` is null — never stacked with a structural tip. Suspend/Resume render on Overview whenever projected, including beside a structural tip. `CompetitionSuspended` stays Informational (not Needs Attention) and carries `actionCode` `ResumeCompetition`. Stage `PrepareStage` / `StartStage` **are** eligible as Préparation tips when projected. Competition suspend/resume does not cascade to stages (`SuspendStage` / `ResumeStage` stay on Structure).
- `canDelete`: true when `DELETE /api/competitions/{competitionId}` is allowed (Draft / Ready, no stage started). It is not part of `availableActions`.
- `closureHint` (CompletionAnalyzer) is **distinct** from attention / situations — completion blockers ≠ À traiter.
- `availableActions` are opportunities from known state — not execution guarantees (R19). Running projects `SuspendCompetition`; Suspended projects `ResumeCompetition`.
- **`MaterializeFromOccupiedSlots` (Overview):** projected with `stageId` + params (`stageName`, `occupiedSlotCount`) when a Cup stage has an from-slots opportunity. The Overview action plans the whole round by posting `planEntireRound: true`. It does not invent pair keys. Selecting specific pairs is a separate request that sends `pairKeys` and leaves the flag false.
- Stage overview `slots[].coveredByCompleteFixture`: true when that slot key is already on a Fixture with the expected legs attached. Confrontations pairing UI excludes those slots (same coverage rule as Overview opportunity).
- `naturalProgression` replaces the workspace `nextAction*` stub for Overview consumption (code only). May be `MaterializeFromOccupiedSlots` when that opportunity is the relevant tip. On Running/Suspended may be **null** when no structural tip applies.
- Fixture → Match: progression / attention situations may carry `matchId` when an attachment exists. (Overview `navigationHints` was removed in #478 — the SPA does not consume it.)

DTO source: `MyClub.PlayUp.Application.Reads.OverviewViewDto`.

### Organizer copy on Read endpoints

All organizer-facing copy is owned by the SPA i18n layer. Read DTOs expose **codes + structured facts** only:

- Workspace: `nextActionCode` (no `nextActionLabel`)
- Structure: `format.kind`, `structure.matchGenerationFormat`, `readiness.blockers` (no `format.label`, no `hints`)
- Needs Attention: `source` / `severity` / targets (no `reason`); optional additive `problem` (organizer semantics pilot)
- Completion: reason `code` only (no `message`)
- Overview: codes + facts only (already)

### `GET /api/competitions/{competitionId}/structure` → `StructureViewDto`

Structure hub read (product name **Structure**). Wire DTO type: `StructureViewDto`.

Each `stages[]` hub row includes **`lifecycle`** — Structure N2 cycle band (Prepare / Start / Complete). Organizer copy is SPA i18n; the wire carries **codes + facts** only.

#### `stages[]` places, population and regulation defaults

The Host owns these values for the **saved** phase; clients do not derive them from other fields. Gauges on an unsaved draft are client-side.

| Field | Type | Notes |
| :--- | :--- | :--- |
| `compositionCapacity` | integer \| null | Places of the phase. Swiss: its team count. Root Championship: the competition entries. Fed Championship: the entries it expects. Groups / Cup: the form. Null when unknown (no gauge) |
| `inboundPopulationCount` | integer | Entries promised by saved qualification and progression paths targeting the phase |
| `expectedPopulationCount` | integer | Manual entries plus inbound |
| `receivesCompetitionDefaults` | boolean | True when replacing the competition regulation updates the bound parts (`defaultsBinding`) of the phase, that is in `Draft` |

The codes `PopulationShortfall` and `OverCapacityEdge` in `structureIssues` are the only shortfall / over-capacity verdict: `expectedPopulationCount` compared with `compositionCapacity`. They apply to root phases too, Championship and Swiss included.

#### `stages[].lifecycle`

| Field | When | Notes |
| :--- | :--- | :--- |
| `transition` | Always | Primary lifecycle command for the current `status` |
| `matchProgress` | `Running` \| `Suspended` \| `Completed` | Match closure stats + `canComplete`; otherwise omitted / null |
| `revertTransition` | `Ready` \| `Running` \| `Suspended` | Optional revert CTA (`RevertToDraftStage` / `RevertToReadyStage`); omitted when unavailable |

**`transition`**

| Field | Type | Notes |
| :--- | :--- | :--- |
| `code` | string \| null | `PrepareStage` \| `StartStage` \| `CompleteStage` (primary) or revert codes on `revertTransition`; null when read-only (e.g. `Completed`) |
| `enabled` | boolean | When `code` is set and `false`, Host would reject the command |
| `disabledReasonCode` | string \| null | Stable blocker (e.g. `ConstructionFrozen`, `OpenMatches`, flow / graph issue codes) |
| `remediation` | object \| null | `{ "href": "/competitions/{id}/structure?stage=…", "labelKey": "<code>" }` — SPA may map `labelKey` under `structure.lifecycle.remediation.*` |
| `problem` | object \| null | Optional pilot semantics: `canonCode`, `semanticLevel`, `blockedActions`, optional `transportCode`, optional `suggestedActionCode` |

Hub rows may include optional `structureIssueSemantics[]` (same object shape) for pilot issue codes alongside `structureIssues[]`.

Each hub row may also include optional `applicableQualificationSources`, `applicableProgressionSources`, and `blockedInboundSources`. `applicableQualificationSources` lists source phases whose qualification can be applied from this destination: `{ "stageId", "stageName", "alsoAppliesToStageNames"? }`. `applicableProgressionSources` lists source phases whose decided confrontations can be applied from this destination: `{ "stageId", "stageName", "fixtureIds", "alsoAppliesToStageNames"?, "alsoAdvancesInSourceCup"? }`. A source appears only when the competition can progress, the source batch or confrontation is applicable, and this destination still has a path to apply. `blockedInboundSources` lists sources that cannot be applied, with `{ "stageId", "stageName", "kind", "reasons" }`. `kind` is `Qualification` or `Progression`. Each reason carries a stable `code` and `correction`; the client translates them. When a reason targets a group (`groupId`), the server also sends `groupName` (display name) for copy. Progression reasons also carry the blocked `fixtureIds`. `feedKeys` lists the inbound rules (`inboundComposition.rules[].feedKey`) the reason blocks, and is null when the reason concerns the whole source. A rule can target another destination of the same source. Both lists are empty when the competition cannot progress or the destination is completed. Overview `availableActions` for `ApplyProgression` may include `fixtureIds` when several ready confrontations of the same source are applied in sequence; `fixtureId` and `matchId` stay filled for the first confrontation.

**`inboundComposition`** also describes what has not been applied yet:

- `rules[].arrival`: `{ "entryId", "displayName", "state" }`, the team the rule will bring in. `state` is `ToApply` when the source can be applied now, `Blocked` otherwise. It is null while the source still has a match to play, when the rule selects no team, when the rule is already applied, and when the destination is completed.
- `sources`: `{ "stageId", "finishedMatches", "plannedMatches" }` for each qualification source whose planned matches are known. Cancelled matches count as finished, and planned matches that are not created yet count as planned, as in the check done by `POST /api/stages/{stageId}/qualification/apply`. It is null when no source qualifies.

An arrival never fills `rules[].seats` and never counts in `resolvedCount`: clients must not treat an announced team as resolved.

**`matchProgress`**: `total`, `finished`, `cancelled`, `open`, `canComplete`. `canComplete` is true when every stage match is `Finished` or `Cancelled` (including **0 matches** on a Running stage).

**`revertTransition`**: same shape as `transition`. Typical disabled codes: `ProductionPresent`, `MatchLifecycleStarted`.

Example (Draft championship):

```json
{
  "stageId": "<guid>",
  "name": "League",
  "status": "Draft",
  "lifecycle": {
    "transition": {
      "code": "PrepareStage",
      "enabled": true,
      "disabledReasonCode": null,
      "remediation": null
    },
    "matchProgress": null,
    "revertTransition": null
  },
  "drawCreateLaunch": {
    "allowed": false,
    "blockReasonCode": "DrawRulesMissing"
  }
}
```

#### `stages[].drawCreateLaunch`

Server decision for starting a new draw execution on that phase. The SPA displays it; it does not recompute the gate.

| Field | Type | Notes |
| :--- | :--- | :--- |
| `allowed` | boolean | True when a new draw may be launched |
| `blockReasonCode` | string \| null | Stable code when `allowed` is false. Slot: `NoFreeSlot`, `NotEnoughTeams`, `TooManyTeams` (free places must match unplaced teams). Group: the gate models `Default` (the shared launch rule only). A partially occupied legal grid is allowed. Refusals: `MissingPots`, `GroupShapeInvalid`, `Application.DrawGroupSeatsReservedByInboundFeed` (an incomplete composition waiting on a qualification returns this, not the upstream-empty code), `Application.DrawFixedPotConflict`, `Application.DrawFixedOutsideComposition`, `Application.DrawFixedExceedsCapacity`. Create with Groups `Rerun` on an occupied grid remains **409** `Application.DrawLaunchGridNotVacant` and is not this read. Also `DrawRulesMissing`, `ActiveDrawPresent`, …. Null when allowed |
| `blockDetail` | string[] \| omitted | Additive. Present on a Groups refusal that names groups, pots, or teams (same strings as ProblemDetails `reasons`). Omitted when allowed or when the refusal has no detail. The SPA shows a readable line under the gate label, naming the group, the pot, and the teams from names already on the hub. An unrecognized fragment is ignored |

#### `stages[].resolutionOccupants`

Optional. Present when the phase stores resolution provenance (slot, group membership, or population). Null or omitted when the phase has none. Computed on this Structure read only; the server does not rewrite occupants.

| Field | Type | Notes |
| :--- | :--- | :--- |
| `target` | string | `Slot` \| `Group` \| `Population` |
| `entryId` | guid | Stored occupant |
| `provenanceKind` | string | `Qualification` \| `Progression` \| `Directe` \| `Tirage` \| `NonVerifiee` |
| `sourcePathId` | string | Persisted path identifier (qualification rule identity lives here) |
| `state` | string | `AJour` \| `Perime` \| `Indetermine` \| `NonVerifiee` |
| `slotKey` | string \| null | Set when `target` is `Slot` |
| `groupId` | guid \| null | Set when `target` is `Group` |
| `stalenessCause` | string \| null | When `state` is `Perime`: `ResultatAmont` \| `RegleQualification` \| `AmontPerime`. Otherwise null |
| `upstreamStageId` | guid \| null | Source stage the selection was read from, when known. `AmontPerime` uses it as the phase to open |
| `indeterminacyCause` | string \| null | When `state` is `Indetermine`: `MatchNonJoue` \| `Egalite` \| `SourceAbsente` \| `SelectionVide` \| `Autre` \| `EgaliteClassement` \| `ConditionNonRemplie` \| `ConfigurationInvalide`. Otherwise null. `EgaliteClassement` is a tied standing. `ConditionNonRemplie` is a qualification condition that no longer holds. `ConfigurationInvalide` is a source-phase setup that threw while the selection was evaluated |
| `actionMatchId` | guid \| null | Match to open for `MatchNonJoue` or `Egalite`, when known |
| `actionMatchLabel` | string \| null | Home and away names of `actionMatchId`, when both are known |
| `releasable` | boolean | True when the shared release guards all pass: qualification or progression, `Indetermine`, cause other than `ConfigurationInvalide`, phase not `Completed`, and no direct assignment, played or cancelled match, attached match, or holding draw blocks the place. False otherwise |
| `definitive` | boolean | True when `state` is `Indetermine` and the cause can no longer be confirmed. Requires a completed source phase, except a removed source phase (the source id parses and is absent from the competition's stage ids). Overall `EgaliteClassement` and `ConditionNonRemplie` stay false while the competition is `Running` or `Suspended`. Overall `SelectionVide` stays false when the competition has no active entry. `ConfigurationInvalide`, `Autre`, and an unreadable source id are never true. False otherwise |

`Directe` stays `AJour`. `NonVerifiee` stays `NonVerifiee`. An unresolved selection is `Indetermine`. `AmontPerime` means an upstream occupant this resolution depends on is already `Perime`.

`GET /api/competitions/{id}/attention` also emits `ResolutionPerime` and `ResolutionIndetermine` (severity `Warning`, target `Stage`) for phases whose status is not `Completed`. `NonVerifiee` is not an attention source. One item per phase and source; `params.count` is the occupant count and `params.stageId` is the phase.

### Stage writes on a closed competition

An **Archived** competition refuses every stage write. A **Completed** competition accepts only `POST /api/stages/{stageId}/rename` on a stage that is not Completed, and `GET …/structure` offers no other stage action. The refusal is **409** (`Application.CompetitionClosed`, or `Application.ConsequenceOperationNotAllowed` for applying progression, qualification, and resolution confirms). Structure, materialization, and Swiss round commands keep their own codes (`Application.StructureNotMutable`, `Application.SwissRoundGenerationFailure`). A stage whose status already refuses the write may answer with its stage code instead.

### Stage lifecycle commands

Distinct from **competition** Prepare/Start/Complete. No request body on these routes.

#### `POST /api/stages/{stageId}/prepare` → 204 No Content

Application `PrepareStage`: Domain `Draft → Ready` (configuration gates + slot feeds when applicable).

| HTTP | When |
| :--- | :--- |
| **204** | Prepared successfully |
| **404** | Stage or competition not found |
| **409** | Domain invalid transition, prepare / graph gates, slot feeds, or `Application.CompetitionClosed` |

#### `POST /api/stages/{stageId}/start` → 204 No Content

Application `StartStage`: Domain `Ready → Running`.

| HTTP | When |
| :--- | :--- |
| **204** | Started successfully |
| **404** | Stage or competition not found |
| **409** | Start readiness (`Application.StartBlockedUnmaterialized`) |
| **409** | Not Ready, initial KO not playable, or `Application.CompetitionClosed` (`Stage.NotReady`, `Stage.InvalidTransition`, …) |

#### `POST /api/stages/{stageId}/complete` → 204 No Content

Application `CompleteStage`: Domain `Running` \| `Suspended` → `Completed`. Requires every planned confrontation of that stage to exist and to be `Finished` or `Cancelled`, unless the confrontation can never receive its teams. Planned confrontations that have not been created yet count as still to play (`MissingPlannedMatches`). A stage with fewer than two teams that can play has no planned match. Independent of other phases’ status.

| HTTP | When |
| :--- | :--- |
| **204** | Completed successfully |
| **404** | Stage or competition not found |
| **409** | Open matches (`Application.StageCompletionBlocked`, `reasons` may include `OpenMatches` and/or `MissingPlannedMatches`), invalid transition, or `Application.CompetitionClosed` |

Structure `lifecycle.transition` for `CompleteStage` mirrors this gate (`matchProgress.canComplete`, `matchProgress.missingPlannedMatchCount`). When planned matches are missing, `lifecycle.transition.disabledReasonCode` is `MissingPlannedMatches`.

#### `POST /api/stages/{stageId}/revert-to-draft` → 204 No Content

Application `RevertToDraft`: Domain `Ready → Draft` when no matches are attached to the stage graph. The stage takes the current competition defaults for its bound parts (`defaultsBinding`); unbound parts are kept.

| HTTP | When |
| :--- | :--- |
| **204** | Reverted successfully |
| **404** | Stage or competition not found |
| **409** | Matches attached (`Application.RevertToDraftBlocked`) |
| **409** | Invalid transition or `Application.CompetitionClosed` |

#### `POST /api/stages/{stageId}/revert-to-ready` → 204 No Content

Application `RevertToReady`: Domain `Running` \| `Suspended` → `Ready` when no match was sportively engaged.

| HTTP | When |
| :--- | :--- |
| **204** | Reverted successfully |
| **404** | Stage or competition not found |
| **409** | Match engaged (`Application.RevertToReadyBlocked`) |
| **409** | Invalid transition or `Application.CompetitionClosed` |

#### `POST /api/stages/{stageId}/suspend` → 204 No Content

Stage lifecycle: Domain `Running → Suspended`. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Suspended |
| **404** | Stage or competition not found |
| **409** | Invalid transition or `Application.CompetitionClosed` |

#### `POST /api/stages/{stageId}/resume` → 204 No Content

Stage lifecycle: Domain `Suspended → Running`. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Resumed |
| **404** | Stage or competition not found |
| **409** | Invalid transition or `Application.CompetitionClosed` |

### `POST /api/competitions/{competitionId}/structure` → 200 `ConfigureStructureResponse`

Creates the primary skeleton (first time) or **explicitly rebuilds** it (clears topology then rebuilds). Rebuild is refused while matches are attached (`StructureNotMutable`). Response includes `stageCreated`, optional `rebuildImpact` counts, and refreshed `structure` (same `StructureViewDto` type). A rebuild keeps group identities by position. `rebuildImpact.removedQualificationPaths` and `removedProgressionPaths` count the exit paths removed with the groups that no longer exist. It is refused when another stage that is not Draft targets a removed group (`Application.StructureNotMutable`), or when the change would break the feed of a Ready stage (`Application.ReadyConsumerWouldBreak`). Rule writes refuse an unknown group (`Application.QualificationGroupNotFound` for a source, `Application.DanglingFeedTarget` for a destination), and Prepare refuses a missing source group (structure issue `MissingQualificationSourceGroup`).

```json
{
  "format": "Championship",
  "stageName": "League",
  "matchdayCount": 1,
  "groupCount": null,
  "participantsPerGroup": null,
  "bracketSize": null,
  "matchGenerationFormat": "DoubleRoundRobin",
  "swissRoundCount": null
}
```

| Field | Notes |
| :--- | :--- |
| `format` | `Championship` \| `Groups` \| `Cup` \| `Swiss` (case-insensitive member name only; integers, numeric strings and comma lists refused) |
| `groupCount` / `participantsPerGroup` | Uniform Groups birth. `participantsPerGroup` is copied onto every group as `Group.Capacity`. |
| `groupCapacities` | Optional Groups birth list (`int[]`, each ≥ 2). Length is the group count. When set, `participantsPerGroup` is ignored. Read models expose `groupCapacities` and `hasHeterogeneousGroupCapacities` when those capacities differ, so AcrossGroups comparisons can warn that groups did not play the same number of matches. |
| `bracketSize` | Mono-round Cup only: power of two (2–64). Creates a single round with `bracketSize / 2` confrontations. **Ignored** when `firstRoundConfrontations` is set (multi-round cup tree). |
| `firstRoundConfrontations` | Cup **tree** (Lot 1): first-round confrontation count (1–128). When set, `ConfigureStructure` materializes rounds, slots, and bracket pairs from `CupShape` instead of the legacy mono-round skeleton. |
| `roundCount` | Cup tree competitive rounds (≥ 1, ≤ halving prefix for `firstRoundConfrontations`). Optional on create — defaults to the maximum halving prefix. |
| `thirdPlace` | Cup tree: include the petite finale when structurally valid (final round has one confrontation and the previous round has two). Omitted or false otherwise. |
| `matchGenerationFormat` | Optional. `SingleRoundRobin` (default) \| `DoubleRoundRobin`. Applies to **Championship / Groups** only. Ignored for Cup / Swiss. |
| `swissRoundCount` | Required when `format` is `Swiss` (≥ 1). Persists `SwissSettings.RoundCount`. |
| `swissTeamCount` | Required when `format` is `Swiss` (2 ≤ N ≤ the entry-rules maximum). Persists `SwissSettings.TeamCount` and builds cases S1–SN plus pairs P1–Pk (`k = floor(N / 2)`). When N is odd, SN is the unpaired Exempt case. Changing N is a structure rebuild, not `ReplaceSwissSettings`. |

**Cup tree create / rebuild**

```json
{
  "format": "Cup",
  "firstRoundConfrontations": 8,
  "roundCount": 4,
  "thirdPlace": true
}
```

| HTTP | When |
| :--- | :--- |
| **200** | Skeleton created or rebuilt |
| **400** | Invalid cup tree parameters (`Application.InvalidStructureIntent`) |
| **409** | Rebuild of a cup tree stage with `bracketSize` only (`Application.CupTreeRebuildRequiresShape`) |
| **409** | Matches attached or lifecycle blocks structure mutation (`Application.StructureNotMutable`, etc.) |

Mono-round cups keep `{ "format": "Cup", "bracketSize": 8 }` with **one** round and **no** persisted `cup_shape`.

### `PUT /api/stages/{stageId}/cup-shape` → 204 No Content

Edit competitive `roundCount` and `thirdPlace` on a cup tree stage in **Draft** without matches. First-round confrontation count is fixed at birth.

```json
{ "roundCount": 4, "thirdPlace": true }
```

| HTTP | When |
| :--- | :--- |
| **204** | Shape replaced; topology rebuilt from retained first-round confrontations |
| **404** | Stage not found |
| **400** | A shape no cup tree can hold (`Application.CupShapeOutOfRange`) |
| **409** | Not a cup tree, not Draft, matches attached, or a shape the stored first round cannot hold (`Stage.CupTreeInvalid`) |

### Cup tree manual round guard

`POST /api/stages/{stageId}/rounds` is refused when the stage has a materialized cup tree (`Application.CupTreeManualRoundForbidden`, **409**). Rounds come from `CupShape`, not organiser AddRound.

**A5 (residual):** on a cup tree stage, round topology is owned by `cupShape` / materialization — manual `POST …/rounds` remains unavailable even when competitive rounds are edited through `PUT …/cup-shape`; organizers reshape the tree, not append rounds ad hoc.

**Materialization principle:** `POST …/matches/materialize` does **not** accept a generation-mode body. `MaterializeMatches` reads `Stage.MatchGenerationFormat` persisted by ConfigureStructure (or Domain defaults). **Swiss** round 1 is created by `materialize-from-slots`, not by `MaterializeMatches` or `GenerateNextRound`.

Structure Read already exposes `structure.matchGenerationFormat` and `structure.swissRoundCount` on `StructureTopologySummaryDto` (same enum / nullable int on wire).

Host contract: `MyClub.PlayUp.Host.Contracts.ConfigureStructureRequest`.

### `POST /api/competitions/{competitionId}/prepare` → 204 No Content

Competition lifecycle: Domain `Draft → Ready`. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Prepared successfully |
| **404** | Competition not found (`Application.CompetitionNotFound`) |
| **409** | Invalid transition / closed competition (`Competition.InvalidTransition` or `Application.CompetitionClosed`) |

### `POST /api/competitions/{competitionId}/start` → 204 No Content

Competition lifecycle: Domain `Ready → Running`. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Started successfully |
| **404** | Competition not found (`Application.CompetitionNotFound`) |
| **409** | Invalid transition / closed competition (`Competition.InvalidTransition` or `Application.CompetitionClosed`) |

### `POST /api/competitions/{competitionId}/suspend` → 204 No Content

Competition lifecycle: Domain `Running → Suspended`. No request body. Does not suspend stages.

| HTTP | When |
| :--- | :--- |
| **204** | Suspended successfully |
| **404** | Competition not found (`Application.CompetitionNotFound`) |
| **409** | Invalid transition / closed competition (`Competition.InvalidTransition` or `Application.CompetitionClosed`) |

### `POST /api/competitions/{competitionId}/resume` → 204 No Content

Competition lifecycle: Domain `Suspended → Running`. No request body. Does not resume stages — a stage that was Suspended stays Suspended.

| HTTP | When |
| :--- | :--- |
| **204** | Resumed successfully |
| **404** | Competition not found (`Application.CompetitionNotFound`) |
| **409** | Invalid transition / closed competition (`Competition.InvalidTransition` or `Application.CompetitionClosed`) |

### `POST /api/competitions/{competitionId}/complete` → 204 No Content

Competition lifecycle: closes the competition with the requested completion mode. Body: `CompleteCompetitionRequest` `{ "mode": "Normal" | "Administrative" | "Abandoned" }` (enum string).

`Normal` requires every stage to be sportively finished (every planned confrontation exists and is closed, or can never be played) and refuses an undecided cup final that decides the competition winner (`TieUndecided`). On success, stages that are `Running` or `Suspended` become `Completed` in the same save; unfillable open matches on those stages are cancelled as on `CompleteStage`. `Draft` and `Ready` stages stay unchanged.

`Administrative` and `Abandoned` may close an incomplete competition. They also complete `Running` or `Suspended` stages, without cancelling their open matches. Those matches stay open and cannot be played while the competition is closed.

| HTTP | When |
| :--- | :--- |
| **204** | Completed |
| **400** | Invalid mode (`Application.InvalidCompletionMode`) or unreadable body |
| **404** | Competition not found (`Application.CompetitionNotFound`) |
| **409** | Blockers remain (`Application.CompletionNotAllowed`, `reasons` may include `MissingPlannedMatches` and `TieUndecided`), invalid transition, or closed competition |

### `POST /api/competitions/{competitionId}/archive` → 204 No Content

Competition lifecycle: Domain `Completed → Archived`. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Archived |
| **404** | Competition not found (`Application.CompetitionNotFound`) |
| **409** | Invalid transition or closed competition (`Competition.InvalidTransition` or `Application.CompetitionClosed`) |

### `DELETE /api/competitions/{competitionId}` → 204 No Content

Deletes a competition with its entries, stages, matches, draws, schedules, and standing penalties. No request body. Allowed only for a `Draft` or `Ready` competition whose stages are all `Draft` or `Ready`; the Overview exposes that rule as `canDelete`. Logos that nothing else uses are removed later by the [media purge](media.md#purge-of-unreferenced-media). Past outbox events stay until their retention purge.

| HTTP | When |
| :--- | :--- |
| **204** | Deleted |
| **404** | Competition not found (`Application.CompetitionNotFound`), including a second delete |
| **409** | The competition or one of its stages has started (`Competition.DeletionNotAllowed`), or another write holds the competition (`Application.CompetitionLockTimeout`) |

### Competition entries, presentation, and regulation

### `POST /api/competitions/{competitionId}/entries` → 200 `StructureViewDto`

Adds an entry to the competition composition. Body: `AddEntryRequest` (`displayName`, optional `teamId`, `shortName`, `logoMediaId`, `primaryColor`, `secondaryColor`).

| HTTP | When |
| :--- | :--- |
| **200** | Entry added; refreshed structure |
| **400** | Invalid display metadata or unreadable body |
| **404** | Competition not found (`Application.CompetitionNotFound`) |
| **409** | Closed competition or domain conflict |

### `POST /api/competitions/{competitionId}/presentation` → 200 `StructureViewDto`

Updates competition presentation fields. Body: `UpdateCompetitionPresentationRequest` — `shortName` and `logoMediaId` are required members and may be `null` to clear.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid short name / missing required members |
| **404** | Competition not found |
| **409** | Closed competition |

### `POST /api/competitions/{competitionId}/schedule` → 200 `StructureViewDto`

Sets declared competition schedule bounds. Body: `SetCompetitionScheduleRequest` — `scheduledStart` and `scheduledEnd` required members; `null` clears.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid schedule (`Competition.InvalidSchedule`) |
| **404** | Competition not found |
| **409** | Closed competition |

### `POST /api/competitions/{competitionId}/entries/{entryId}/presentation` → 200 `StructureViewDto`

Updates entry presentation. Body: `UpdateEntryPresentationRequest` — `logoMediaId`, `primaryColor`, `secondaryColor` may be `null` to clear; `shortName` is required and cannot be cleared.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid presentation fields |
| **404** | Competition or entry not found |
| **409** | Closed competition |

### `POST /api/competitions/{competitionId}/entries/{entryId}/rename` → 200 `StructureViewDto`

Renames an entry. Body: `RenameEntryRequest` `{ "displayName": "…" }`.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid display name |
| **404** | Competition or entry not found |
| **409** | Closed competition |

### `POST /api/competitions/{competitionId}/entries/{entryId}/withdraw` → 200 `StructureViewDto`

Withdraws an entry from the active composition. No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **404** | Competition or entry not found |
| **409** | Closed competition or withdrawal blocked |

### `POST /api/competitions/{competitionId}/entries/{entryId}/delete` → 200 `StructureViewDto`

Deletes an entry when allowed. No request body. On Draft stages, deletion frees every slot and direct assignment held by the entry.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **404** | Competition or entry not found |
| **409** | Closed competition or deletion blocked |

### `POST /api/competitions/{competitionId}/entry-lots/delete` → 200 `StructureViewDto`

Batch delete entries. Body: `EntryIdsRequest` `{ "entryIds": ["<guid>", …] }`. Same place-release rule as single-entry deletion; one refusal cancels the whole lot.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid id list |
| **404** | Competition not found |
| **409** | Closed competition or deletion blocked |

### `POST /api/competitions/{competitionId}/entry-lots/withdraw` → 200 `StructureViewDto`

Batch withdraw entries. Body: `EntryIdsRequest` `{ "entryIds": ["<guid>", …] }`.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid id list |
| **404** | Competition not found |
| **409** | Closed competition or withdrawal blocked |

### `POST /api/competitions/{competitionId}/entries/{entryId}/declared-members` → 200 `StructureViewDto`

Adds a declared member on an entry. Body: `AddDeclaredMemberRequest` (`displayName`, optional `shortName`).

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid member name |
| **404** | Competition or entry not found |
| **409** | Closed competition |

### `DELETE /api/competitions/{competitionId}/entries/{entryId}/declared-members/{memberId}` → 200 `StructureViewDto`

Removes a declared member. No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **404** | Competition, entry, or member not found |
| **409** | Closed competition |

### `POST /api/competitions/{competitionId}/entries/{entryId}/declared-member-lots/remove` → 200 `StructureViewDto`

Batch remove declared members. Body: `MemberIdsRequest` `{ "memberIds": ["<guid>", …] }`.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid id list |
| **404** | Competition or entry not found |
| **409** | Closed competition |

### `POST /api/competitions/{competitionId}/entries/{entryId}/declared-members/{memberId}/rename` → 200 `StructureViewDto`

Renames a declared member. Body: `RenameDeclaredMemberRequest` `{ "displayName": "…" }`.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Invalid member name |
| **404** | Competition, entry, or member not found |
| **409** | Closed competition |

### `PUT /api/competitions/{competitionId}/regulation` → 200 `StructureViewDto`

Replaces competition-level game and standing rules. Body: `ReplaceRegulationRequest` (team limits, periods, points, optional `rankingCriteria`, `headToHeadMode`, forfeit goals, extra-time flags).

`expectedVersion` is required: `regulation.version` of the structure view the change is based on. The value is opaque. When the stored regulation has changed since, the save is refused with **409** `Application.ContentStale` and nothing is written, unless the requested regulation is already the stored one: the call then succeeds without writing.

The bound parts of **Draft** stages take the new values. A Ready stage keeps its own until `revert-to-draft`; Running, Suspended and Completed stages are not updated.

| HTTP | When |
| :--- | :--- |
| **200** | Updated structure |
| **400** | Out-of-range limits (`Application.EntryRulesOutOfRange`) or invalid rule values |
| **404** | Competition not found |
| **409** | Maximum below current entry count, closed competition, or outdated `expectedVersion` (`Application.ContentStale`) |

### Thin authoring (multi-stage Cup)

Additional stages / rounds / slots / progression rules without Domain seeding. Does **not** author Fixtures (Cup confrontations use BracketPair → `materialize-from-slots`).

#### `POST /api/competitions/{competitionId}/structure` → 200 `ConfigureStructureResponse`

Creates the primary skeleton (first time) or **explicitly rebuilds** it (clears topology then rebuilds). Rebuild is refused while matches are attached (`StructureNotMutable`). Response includes `stageCreated`, optional `rebuildImpact` counts, and refreshed `structure`. Group and exit-path behaviour is the same as for the configure route above.

Locale non-destructive skeleton edits (Lot 3):

- `POST /api/stages/{stageId}/rename` → 204, body `RenameStageRequest` `{ "name": "…" }`. **404** stage or competition not found; **409** closed competition or `Stage.StructureLocked` when the phase cannot be edited; **400** invalid name (`Stage.NameInvalid`).
- `POST /api/stages/{stageId}/matchdays` → 201 `AddStageMatchdayResponse`, optional body `AddStageMatchdayRequest` `{ "number": 1 }` (auto-numbered when omitted). `Location` `/api/stages/{stageId}/matchdays/{matchdayId}`. **404** not found; **409** closed competition or structure locked; **400** invalid matchday (`Stage.MatchdayInvalid`).
- `POST /api/stages/{stageId}/groups` → 201, body `AddStageGroupRequest` `{ "name": "C", "capacity": 5 }`. `name` is optional (A/B/… when omitted). `capacity` (≥ 2) is required when existing groups already have different capacities; otherwise the shared capacity is reused. A requested capacity `< 2` is **400** `Application.GroupCapacityOutOfRange`. Response includes `groupId`, `name`, and `capacity`.
- `PUT /api/stages/{stageId}/groups/{groupId}/capacity` → 204, body `SetGroupCapacityRequest` `{ "capacity": 3 }`. Allowed when the competition and the stage are both Draft or Ready, before any match is attached to that group and before an applied draw exists on the stage. While the competition is Running or Suspended the refusal is **409** `Application.StructureNotMutable`, whatever the stage status. A capacity `< 2` is **400** `Application.GroupCapacityOutOfRange`. Refuses with **409** a capacity below occupied seats (`Stage.GroupCapacityBelowAssignedEntries`), capacity below occupied seats plus unresolved inbound feeds (`Stage.GroupCapacityBelowReservedSeats`), attached group matches (`Stage.GroupCapacityLockedByGroupMatches`), and an applied draw (`Stage.GroupCapacityLockedByAppliedDraw`).
- `PUT /api/stages/{stageId}/groups/{groupId}/entries/{entryId}` → 204 (no body; assigning an entry that is already in that group is idempotent)
- `DELETE /api/stages/{stageId}/groups/{groupId}/entries/{entryId}` → 204
- `POST /api/stages/{stageId}/groups/{groupId}/entries/{entryId}/replace` → 204, body `ReplaceEntryInGroupRequest` `{ "replacementEntryId": "<guid>" }`. Replaces the occupant of that seat and keeps the seat index. The same team is 204 with no effect only after the lifecycle, active-draw, and match guards pass. Those guards still apply when the replacement is the occupant: a phase that already has a match returns `Stage.GroupClearLockedByStageMatches` (409). A second identical POST is 204 when the occupant is already absent and the replacement is already in this group, and only after those lifecycle and active-draw checks. In Running or Suspended that replay returns `Stage.StructureLocked` (409). While a non-cancelled, non-applied group draw exists it returns `Application.ManualGroupPlacementBlockedByActiveDraw` (409). When the occupant is absent and the replacement is not in this group, the route returns `Stage.EntryNotFound` (409). A missing or empty `replacementEntryId` is `Application.InvalidStructureIntent` (400).
- `POST /api/stages/{stageId}/groups/{groupId}/entries` → 204, body `AssignEntriesToGroupRequest` `{ "entryIds": ["<guid>", ...] }`. Places the list in body order after the current members, all or nothing. An entry already in this group is ignored and does not consume a seat. A missing body, an empty list, a duplicate in the list, `Guid.Empty`, or more than 64 ids is `Application.InvalidStructureIntent` (400). A lot on a Running or Suspended phase returns `Stage.StructureLocked` (409) first. A refusal of one entry carries `code` and `entryId` (the refused entry). An unknown group is `Stage.GroupNotFound` (409) and does not name an `entryId`.
- `PUT /api/stages/{stageId}/groups/{groupId}/membership` → 204, body `SetGroupEntriesRequest` `{ "entryIds": ["<guid>", ...], "expectedEntryIds": ["<guid>", ...] }`. Atomically sets the group membership, all or nothing. An empty `entryIds` list clears the group when allowed. Evaluation order: (1) lifecycle — `Stage.StructureLocked` (409) on Running or Suspended, including a set noop; (2) when the set of `entryIds` equals the current membership set → 204 with no `SaveChanges`, regardless of `expectedEntryIds` (sort order is not updated); (3) when `expectedEntryIds` is missing or `null` on a mutation → `Application.InvalidStructureIntent` (400); (4) when the set of `expectedEntryIds` differs from the current membership set → `Application.GroupMembershipStale` (409), with no `entryId` and no write; (5) removal and addition guards on the initial state, then the net capacity ceiling (conserved members are exempt from the inbound-feed reserve); first refusal writes nothing. Conserved members keep their current order; removals compact; additions append in `entryIds` body order. A missing body, a missing `entryIds`, a duplicate in either list, `Guid.Empty`, or more than 64 ids in either list is `Application.InvalidStructureIntent` (400). Refusals reuse the manual placement codes with `entryId` when applicable (`Stage.GroupFull`, `Application.GroupSeatReservedByInboundFeed`, draw and match locks, and so on). Unknown group → `Stage.GroupNotFound` (409) without `entryId`.
- `PUT /api/stages/{stageId}/match-generation-format` → 204, body `ReplaceStageMatchGenerationFormatRequest` `{ "format": "SingleRoundRobin" | "DoubleRoundRobin" }`. Championship phases only. **404** not found; **409** closed competition or structure locked; **400** missing or unknown enum.
- `PUT /api/stages/{stageId}/swiss-settings` → 204, body `ReplaceStageSwissSettingsRequest` `{ "roundCount", "teamCount" }`. Swiss phases only. **404** not found; **409** closed competition or structure locked (**409** before **400** when not editable); **400** `teamCount` outside 2–256 (`Application.InvalidStructureIntent`).

Stage hub `actions` may include `RebuildStructure`, `RenameStage`, `AddMatchday`, `AddGroup`, `AddRound`, `AddSlot`, `ReplaceMatchGenerationFormat`, `ReplaceSwissSettings`, `AssignEntryToGroup`, `ClearEntryFromGroup`, `ReplaceEntryInGroup`, `AssignEntriesToGroup`, `SetGroupEntries`.

`AssignEntryToGroup`, `ClearEntryFromGroup`, `ReplaceEntryInGroup`, `AssignEntriesToGroup`, and `SetGroupEntries` are present for a Groups stage in Draft and in Ready, including when matches are attached. They are absent for Championship and Cup, and outside Draft and Ready. Manual assign, clear, replace, and batch place use the same lifecycle rule in Draft and Ready. Clear and replace are refused when the stage has any attached match (`Stage.GroupClearLockedByStageMatches`, 409), including a match in another group. Assign is refused when the target group already has an attached match (`Stage.GroupAssignLockedByGroupMatches`, 409); an assign into a group with no match stays allowed when another group has matches. Putting an entry that is already in the target group stays 204 in Draft and in Ready. Replace does not consult capacity or a reserved inbound seat: a full group, an excess occupant, and a seat reserved for a feed all stay replaceable. The occupant may sit outside the composition. The replacement must be in the composition and must not already occupy another group (`Stage.DuplicateEntry`, 409), including another seat of this group. In Running or Suspended the lifecycle check comes first, including a repeated assign of an entry already in the group, and the route returns `Stage.StructureLocked` (409). Unknown group → `Stage.GroupNotFound` (409). Group already at its declared `capacity` → `Stage.GroupFull` (409) for assign and for the batch. Entry outside the phase composition → `Stage.GroupAssignmentEntryNotInComposition` (409). Placement of a team the applied group draw itself placed → `Application.AppliedDrawGroupPlacementProtected` (409), checked for the occupant and then for the replacement. Teams fixed before that draw, including a qualification or progression arrival, are not covered by this code. A qualification or progression placement stays `Stage.GroupPlacementResolutionLocked` (409). Placement produced by qualification or progression → `Stage.GroupPlacementResolutionLocked` (409). Composition withdrawal blocked by a produced match or by that same qualification/progression placement → `Stage.CompositionWithdrawalGroupMembershipBlocked` (409).

A batch is refused with no mutation when one entry would make the group full or would take a seat reserved for an unresolved feed. Entries already in the group do not count toward that ceiling. The refused entry is named by `entryId` on the problem. A unique violation on `group_entries` (Postgres `23505`, including the deferred `(group_id, sort_order)` key) is `Application.GroupMembershipConflict` (409). Other unique violations are not rewritten to that code. These group writes take the competition advisory lock and load the stage inside that lock: assign, clear, replace, batch place, set membership, draw apply, draw release, draw redo, publish-and-apply, withdraw, delete, structure configure, structure rebuild, stage removal, affectation replace, qualification apply, and progression apply. Publish-and-apply publishes inside the lock and commits, clears tracked entities, then applies inside a second lock and a second commit. An apply failure leaves the draw published. A stage or match already tracked when the lock is taken is a programmer error: the write loads those aggregates after the lock is held.

Manual assign and clear are also refused while a non-cancelled, non-applied **Group** draw exists on the phase. That includes a draft, a published draw that is not applied yet, and a published draw that no longer matches the groups (for example after a pinned team leaves). The route returns `Application.ManualGroupPlacementBlockedByActiveDraw` (409). Cancel that draw, including a draft, or apply it only when it can still be applied, before placing or removing a team. After a pinned team leaves the composition, apply is refused as obsolete and cancel remains available in Draft and Ready. In Running or Suspended the first refusal is `Stage.StructureLocked`, including when such a draw remains. Assign (not clear, and not qualification or progression apply) is refused when the free places in the target group are fewer than or equal to the unresolved qualification/progression feeds into that group (`Application.GroupSeatReservedByInboundFeed`, 409). Free places are the group's `capacity` minus current members. A feed is unresolved until that group still contains a member whose provenance source path id is that ForGroup path. The schematic paints those unresolved paths on empty seats. When free places exceed that count, assign stays allowed.

### `GET /api/stages/{stageId}/schematic` → 200 `StageSchematicDto`

Group-placement schematic read (seat modes, feed origins, draw badges). No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | Stage or competition not found |

`GET /api/stages/{stageId}/schematic` adds four optional fields on each `GroupPlace` case. They are omitted for Cup and roster cases.

| Field | Meaning |
| :--- | :--- |
| `seatMode` | `Editable`, `QualProg`, `Draw`, `MatchLocked`, `Reserved`, or `DrawPending`. |
| `canClear` | `true` only when a manual clear of that occupied seat would succeed. The same guards decide a replace of a valid replacement: capacity and a reserved feed are not among them. |
| `excess` | `true` when the member is past that group's `capacity`. Those members are projected; they are not hidden. |
| `outsideComposition` | `true` when the member is absent from the phase composition. This is not a seventh mode. |

Seat mode is the table of the first refusal the matching route would return. The route checks the lifecycle first (`Stage.StructureLocked`, which stays `Editable` because it is not a seat mode), then an unapplied group draw (`DrawPending`), then applied-draw protection (`Draw`), then the domain refusal. An empty seat whose target group already has a match is `MatchLocked`. An empty seat whose free places do not exceed the unresolved feeds is `Reserved`. Any other code, and a refusal of null, is `Editable`. `canClear` is true only when the clear refusal is null. An empty seat is probed with the first composition entry that is not in any group. When every composition entry is already placed, the probe skips entry-specific checks.

When every group already holds exactly its declared `capacity` members that are still in the composition, `drawExecutionBadge` is null even if draw rules are engaged and no draw execution exists. That means the draw is not required: the readiness next step is not `RunDraw`, and match production is not deferred for a draw. An active non-cancelled draw still reports `InProgress`, `ToApply`, or `Applied`. Cup badges are unchanged.

```json
{
  "formPosition": { "kind": "GroupPlace", "groupId": "<guid>", "groupName": "A", "index": 5 },
  "feedOrigin": null,
  "entry": { "entryId": "<guid>", "displayName": "Extra" },
  "assignment": null,
  "seatMode": "Editable",
  "canClear": true,
  "excess": true,
  "outsideComposition": false
}
```

`GET /api/competitions/{competitionId}/structure` adds optional `compositionEntryPots` on each stage hub row. Each item is `{ "entryId", "pot" }` with pot numbers starting at 1. The list follows the current composition order. It is present only for a Groups phase when pot rules exist, the composition is not empty, and the entry count is divisible by the pot count. It is omitted for every other phase, including Cup, Groups without pot rules, an empty composition, and a count that is not divisible. The value is the current composition, not a pot stored on a past draw. It is computed by `GroupDrawPots`, the same function `DrawInputsFactory.CreateDefault` uses for a Group draw's `PotMembership`.

```json
{
  "compositionEntryPots": [
    { "entryId": "<guid>", "pot": 1 },
    { "entryId": "<guid>", "pot": 1 },
    { "entryId": "<guid>", "pot": 2 }
  ]
}
```

Swiss phases expose optional `swissGenerateNextRound` on each `stages[]` hub row (`ready`, `blockerCodes`, `nextRoundIndex`, `generatedRoundCount`, `plannedRoundCount`). Omitted for non-Swiss phases. Same readiness rules and blocker codes as Overview `GenerateNextRound` and `GET …/swiss/next-round-preview`. At round 1, `ready` is false and `blockerCodes` contains `Application.SwissRoundOneRequiresCaseMaterialization`.

#### `POST /api/competitions/{competitionId}/stages` → 201 `AddCompetitionStageResponse`

Appends the new stage at the end of `StageIds`. Body is the birth payload (`format`, `name`, and the format's skeleton fields). Response is `stageId`, `name`, and the refreshed `structure` view. This route does not take an anchor.

```json
{ "name": "Semi-Finals" }
```

```json
{ "stageId": "<guid>", "name": "Semi-Finals" }
```

#### `POST /api/competitions/{competitionId}/stages/insert` → 201 `InsertCompetitionStageResponse`

Positioned birth. Same skeleton fields as append, plus `anchorStageId` and `position` (`Before` | `After`). Identity, skeleton, and `StageIds` position commit in one SaveChanges. Requires an existing anchor — the first stage stays on the append route. Refused while the competition is Running, Suspended, Completed, or Archived (`Application.StructureNotMutable`). An unknown anchor returns `Application.StageNotInCompetition` and persists nothing.

```json
{
  "format": "Cup",
  "name": "Quarter-Finals",
  "bracketSize": 8,
  "anchorStageId": "<guid>",
  "position": "Before"
}
```

```json
{ "stageId": "<guid>", "name": "Quarter-Finals", "structure": { } }
```

#### `PUT /api/competitions/{competitionId}/stages/order` → 200 `StructureViewDto`

Reorders stages. Body is `stageIds` only — a permutation of the current stage ids. Qualification and progression wires are not rewritten. Same lifecycle refusal as insert (`Application.StructureNotMutable`). A list that is not a permutation returns `Competition.InvalidStageOrder`.

```json
{ "stageIds": ["<guid>", "<guid>"] }
```

#### `DELETE /api/competitions/{competitionId}/stages/{stageId}` → 200 `RemoveCompetitionStageResponse`

Removes a Draft/Ready stage (not the last stage; not when matches are attached). Scrubs peer Qualification/Progression paths that targeted the removed stage. Returns impact counts + refreshed Structure hub view.

```json
{
  "removedStageId": "<guid>",
  "scrubbedQualificationPaths": 1,
  "scrubbedProgressionPaths": 0,
  "structure": { }
}
```

#### `POST /api/stages/{stageId}/rounds` → 201 `AddStageRoundResponse`

**A5 (residual):** `POST …/rounds` is refused when the stage has a materialized cup tree (`Application.CupTreeManualRoundForbidden`, **409**) — round topology comes from `cupShape`, not organiser `AddRound`. Mono-round cup phases **without** a persisted `cupShape` keep the legacy `AddRound` behaviour unchanged (manual round authoring remains available there).

```json
{ "name": "SF", "numberOfLegs": 2, "aggregateScoring": true }
```

`numberOfLegs` / `aggregateScoring` optional. Omit legs to store no round override (`Round.TieFormat` stays null). **Effective contract (live inheritance):** effective legs and rules for materialize / draw / prepare / progression come from `TieFormat.ResolveEffective` / `Stage.ResolveEffectiveTieFormat` — stored round TieFormat when set, otherwise the stage regulation default (`defaultTieFormat`), otherwise single leg (`TieFormat.DefaultOneLeg`). `numberOfLegs` must be `1` or `2` when set.

Structure hub (`StructureViewDto.stages[]`) projects `confrontationSegments` when `hasTieFormat` and the stage has rounds: consecutive rounds that share the same effective TieFormat (legs + aggregate / away goals / tie ET / TAB) are grouped. Flat `numberOfLegs` / tie flags remain the **first** segment (or stage default when there are no rounds). `defaultTieFormat` projects the stage regulation TieFormat (inheritance source for rounds without an override; not copied when a round is added), independent of segments. SPA Règlement uses multiple segments for an aggregate Confrontation line; a single segment keeps the token row.

```json
{ "roundId": "<guid>", "name": "SF" }
```

#### `PUT /api/stages/{stageId}/tie-format` → 204 No Content

Replaces or clears the **stage default** TieFormat (`clear: true` clears).

```json
{
  "clear": false,
  "numberOfLegs": 2,
  "hasAwayGoalsRule": true,
  "hasExtraTimeRule": true,
  "hasPenaltyShootoutRule": true
}
```

**Draft**, including while the competition is Running or Suspended (a Completed or Archived competition → **409** `Application.CompetitionClosed`). **Ready** only when the effective default and every round's effective TieFormat stay unchanged (otherwise **409** `Stage.StructureLocked`). **Ready with attached matches** → **409** `Application.TieFormatFrozenByMatches` for any call, including no-effect payloads. **Running, Suspended, or Completed** → **409** `Stage.StructureLocked`. The Structure hub does not expose `ReplaceDefaultTieFormat` / `ReplaceRoundTieFormat` on **Ready** phases (Modifier is Draft-only).

| Phase | Edit | HTTP | Effect |
|---|---|---|---|
| Draft, competition not Completed/Archived | any | **204** | persisted; stays Draft |
| Draft, competition Completed or Archived | any | **409** `Application.CompetitionClosed` | unchanged |
| Ready, no matches | no effective change | **204** | persisted; stays Ready; no `StageRevertedToDraft` |
| Ready, no matches | effective change | **409** `Stage.StructureLocked` | unchanged |
| Ready, with matches | any (including no-effect) | **409** `Application.TieFormatFrozenByMatches` | unchanged |
| Running, Suspended, or Completed | any | **409** `Stage.StructureLocked` | unchanged |

#### `PUT /api/stages/{stageId}/rounds/{roundId}/tie-format` → 204 No Content

Replaces or clears a **Round** TieFormat (same body shape as stage default). **Draft**, including while the competition is Running or Suspended (a Completed or Archived competition → **409** `Application.CompetitionClosed`). **Ready** only when the effective default and every round's effective TieFormat stay unchanged (otherwise **409** `Stage.StructureLocked`). **Ready with attached matches** → **409** `Application.TieFormatFrozenByMatches` for any call, including no-effect payloads. **Running, Suspended, or Completed** → **409** `Stage.StructureLocked`. The Structure hub does not expose `ReplaceDefaultTieFormat` / `ReplaceRoundTieFormat` on **Ready** phases (Modifier is Draft-only).

#### `PUT /api/stages/{stageId}/tie-format-edits` → 204 No Content

Atomically applies an optional stage-default replace plus zero or more round edits (SPA Confrontation dialog). Body:

```json
{
  "replaceDefault": false,
  "default": null,
  "roundEdits": [
    {
      "roundId": "<guid>",
      "clear": true
    }
  ]
}
```

When `replaceDefault` is `true`, `default` is required (otherwise **400** `Application.TieFormatRequired`). Unknown `roundId` → **409** `Stage.RoundNotFound`. Mutability matches the two unit routes above (same status / code matrix). Does **not** call `RevertToDraft`.

| Phase | Edit | HTTP | Effect |
|---|---|---|---|
| Draft, competition not Completed/Archived | any | **204** | persisted; stays Draft |
| Draft, competition Completed or Archived | any | **409** `Application.CompetitionClosed` | unchanged |
| Ready, no matches | no effective change | **204** | persisted; stays Ready; no `StageRevertedToDraft` |
| Ready, no matches | effective change | **409** `Stage.StructureLocked` | unchanged |
| Ready, with matches | any (including no-effect) | **409** `Application.TieFormatFrozenByMatches` | unchanged |
| Running, Suspended, or Completed | any | **409** `Stage.StructureLocked` | unchanged |

A **no-effect** edit leaves the effective stage default and each round's effective TieFormat (per `Stage.ResolveEffectiveTieFormat`) unchanged — e.g. clearing a round override that matches the default, or replacing the default with an equivalent value.

#### `POST /api/stages/{stageId}/slots` → 201 `AddStageSlotResponse`

```json
{ "slotKey": "SF1-A" }
```

```json
{ "slotKey": "SF1-A" }
```

The regulation of a **Draft** phase (standing, match, draw, tie format, and bind to competition) stays editable while the competition is Running or Suspended. Structure changes on that phase are refused there (`Application.StructureNotMutable`).

#### `PUT /api/stages/{stageId}/standing-rules` → 204 No Content

Replaces stage standing rules. Body: `ReplaceStageStandingRulesRequest` (points, `rankingCriteria`, optional `headToHeadMode`, forfeit goals).

| HTTP | When |
| :--- | :--- |
| **204** | Replaced |
| **400** | Invalid ranking or rule values |
| **404** | Stage or competition not found |
| **409** | Closed competition or structure locked |

#### `PUT /api/stages/{stageId}/match-rules` → 204 No Content

Replaces stage match rules (duration, extra time, shootout, administrative result). Body: `ReplaceStageMatchRulesRequest`.

| HTTP | When |
| :--- | :--- |
| **204** | Replaced |
| **400** | Invalid rule values |
| **404** | Stage or competition not found |
| **409** | Closed competition or structure locked |

#### `POST /api/stages/{stageId}/bind-to-competition` → 204 No Content

Binds stage regulation to competition defaults. Body: `BindStageRegulationRequest` with bind flags for match / standing / disciplinary rules.

| HTTP | When |
| :--- | :--- |
| **204** | Bound |
| **400** | Invalid request |
| **404** | Stage or competition not found |
| **409** | Closed competition or structure locked |

#### `PUT /api/stages/{stageId}/draw-rules` → 204 No Content

Replaces draw rules or clears them. Body: `ReplaceStageDrawRulesRequest` (`clear`, optional `mode`, `numberOfPots`, `numberOfSeeds`).

| HTTP | When |
| :--- | :--- |
| **204** | Replaced |
| **400** | Invalid draw rules (`Rules.DrawRulesInvalid`) |
| **404** | Stage or competition not found |
| **409** | Closed competition or structure locked |

#### `PUT /api/stages/{stageId}/manual-entries` → 204 No Content

Sets the stage manual-entry subset. Body: `ReplaceStageManualEntriesRequest` `{ "entryIds": ["<guid>", …], "expectedEntryIds": ["<guid>", …] }`.

Both members are required. `expectedEntryIds` is the list the change is based on (`manualEntryIds` of the structure view), compared as a set. When the stored set has changed since, the save is refused with **409** `Application.ContentStale` and nothing is written, unless the set of `entryIds` is already the stored one: the call then succeeds without writing. A closed competition is refused before this comparison.

While an applied slot draw has a freed drawn slot, the write accepts adding teams and removing a team that occupies no slot and is not cited by that draw. Any other pool change while a draw is applied stays **409** `Application.AppliedDrawPoolChangeBlocked`. A group draw is unchanged.

| HTTP | When |
| :--- | :--- |
| **204** | Updated |
| **400** | Invalid id list |
| **404** | Stage or competition not found |
| **409** | Closed competition, outdated `expectedEntryIds` (`Application.ContentStale`), unknown entry, structure locked, or applied-draw pool change refused |

#### `PUT /api/stages/{stageId}/slots/{slotKey}/assignment` → 204 No Content

Assigns an entry to a Cup/Swiss slot. Body: `AssignEntryToSlotRequest` `{ "entryId", "expectedEntryId"? }` (JSON). Omitted `entryId` or `expectedEntryId` when empty → **400** `Application.InvalidStructureIntent`.

A drawn slot still occupied by its drawn team stays protected (**409** `Application.AppliedDrawSlotPlacementProtected`). A freed drawn slot — empty, or occupied by a direct-assignment replacement — accepts another phase team.

| HTTP | When |
| :--- | :--- |
| **204** | Assigned |
| **400** | Invalid ids or intent |
| **404** | Stage or competition not found |
| **409** | Closed competition, slot conflict, structure locked, or applied-draw placement refused |

#### `DELETE /api/stages/{stageId}/slots/{slotKey}/assignment` → 204 No Content

Clears a slot assignment. Optional query `expectedEntryId` for optimistic concurrency; `Guid.Empty` → **400** `Application.InvalidStructureIntent`. No request body.

Clearing a replacement on a freed drawn slot is accepted. Clearing a drawn slot still occupied by its drawn team stays **409** `Application.AppliedDrawSlotPlacementProtected`.

| HTTP | When |
| :--- | :--- |
| **204** | Cleared |
| **400** | Invalid `expectedEntryId` |
| **404** | Stage or competition not found |
| **409** | Closed competition, structure locked, or applied-draw placement refused |

#### `PUT /api/stages/{stageId}/structure` → 200 `RebuildStageStructureResponse`

Rebuilds a single stage skeleton in place. Body: `RebuildStageStructureRequest` (same shape family as `ConfigureStructureRequest`). Response includes `rebuildImpact` counts and refreshed `StructureViewDto`.

| HTTP | When |
| :--- | :--- |
| **200** | Rebuilt |
| **400** | Invalid structure intent |
| **404** | Stage or competition not found |
| **409** | Matches attached (`Application.StructureNotMutable`) or closed competition |

#### `PUT /api/stages/{stageId}/progression-rules` → 204 No Content

Authoring body is `intents` (Round × outcome → destination). Send `clear: true` to clear. A body with neither a non-empty list nor `clear: true` (or with both) → **400** `Application.RulesReplaceRequiresListOrClear`.

`expectedVersion` is required: `progressionRulesVersion` of the phase in the structure view (`stages[]`). The value is opaque. When the stored rules have changed since, directly or through another structure change, the save is refused with **409** `Application.ContentStale` and nothing is written, unless the requested rules are already the stored ones: the call then succeeds without writing. Lifecycle and closed-competition refusals come first. A save from an outdated version reports `Application.ContentStale` rather than the refusal its old content would cause.

```json
{
  "expectedVersion": "<progressionRulesVersion>",
  "intents": [
    {
      "intentId": "<guid or null>",
      "order": 1,
      "roundId": "<guid>",
      "outcome": "Winner",
      "destinationStageId": "<guid>",
      "destinationSlotKeys": ["SF1-A"],
      "destinationGroupIds": null,
      "destinationForm": false
    }
  ]
}
```

```json
{ "expectedVersion": "<version>", "clear": true }
```

Exactly one destination among slot (`destinationSlotKeys`), group (`destinationGroupIds`), form (`destinationForm: true`), or population (none of those three). More than one → **400** `Rules.ProgressionRulesInvalid`.

Progression replace refusals (stable Domain codes on **409** unless noted):

| Refusal | When |
| :--- | :--- |
| **Q2** — `Rules.ProgressionSameStageDestination` | Any intent or path targets the source phase (slot, group, form, or population on the same `stageId`) |
| **Q7** — `Rules.ProgressionThirdPlaceExitForbidden` | Any progression exit (Winner or Loser) from the third-place confrontation (`PF-P1` on a cup tree with third place) |
| `Stage.SlotNotFound` | Cross-phase slot destination names a place that does not exist on the target phase (competition stages loaded) |
| `Stage.SlotFeedConflict` | Cross-phase slot destination already has a direct assignment on the target phase |
| `Stage.CupBeyondEntryRoundSlot` | Cross-phase slot destination targets a cup place outside the entry round (tours 2+, third place `PF-…`, included) on a multi-round tree |

`POST /api/stages/{stageId}/fixtures/{fixtureId}/apply-progression` → **409** `Stage.CupBeyondEntryRoundSlot` when a resolved cross-phase path targets a cup slot outside the entry round on a multi-round tree.

#### `PUT /api/stages/{stageId}/qualification-rules` → 204 No Content

Authoring body is `intents`. `sourceKind` is `SingleGroup` | `EachGroup` | `Overall` | `AcrossGroups`. Send `clear: true` to clear. A body with neither a non-empty list nor `clear: true` (or with both) → **400** `Application.RulesReplaceRequiresListOrClear`.

`expectedVersion` is required: `qualificationRulesVersion` of the phase in the structure view (`stages[]`). The value is opaque. When the stored rules have changed since, directly or through another structure change, the save is refused with **409** `Application.ContentStale` and nothing is written, unless the requested rules are already the stored ones: the call then succeeds without writing. Lifecycle and closed-competition refusals come first. A save from an outdated version reports `Application.ContentStale` rather than the refusal its old content would cause.

```json
{
  "expectedVersion": "<qualificationRulesVersion>",
  "intents": [
    {
      "intentId": "<guid>",
      "order": 1,
      "sourceKind": "Overall",
      "positionFrom": 1,
      "positionTo": 2,
      "destinationStageId": "<guid>",
      "groupId": null,
      "acrossGroupsPosition": null,
      "minimumPoints": null,
      "destinationSlotKeys": null,
      "destinationGroupIds": null,
      "destinationForm": false
    }
  ]
}
```

```json
{ "expectedVersion": "<version>", "clear": true }
```

Optional: `groupId` (required for `SingleGroup`), `acrossGroupsPosition` (required for `AcrossGroups`), `minimumPoints`, `destinationSlotKeys`, `destinationGroupIds`, `destinationForm`. Exactly one destination among slot, group, form, or population (same exclusivity as progression). More than one → **400** `Rules.QualificationIntentInvalid`. Rejected while the stage is Running / Suspended / Completed (`StructureNotMutable`).

Qualification replace refusals (stable Domain codes on **409** unless noted):

| Refusal | When |
| :--- | :--- |
| `Stage.CupBeyondEntryRoundSlot` | A slot destination targets a cup place outside the entry round on a multi-round tree (tours 2+, third place `PF-…`, included) |
| `Rules.QualificationRulesInvalid` | A Groups rank exceeds what the stage can produce: `SingleGroup` rank above that group's capacity, `EachGroup` rank above the smallest group capacity, or `AcrossGroups` position above the largest capacity / selection larger than the groups that can produce that position |

Structure hub `stages[]` also projects `actions` (per-phase: `ReplaceQualificationRules`, `ReplaceProgressionRules`, `RemoveStage`), `qualificationIntents` / `progressionIntents` (authoring read model; legacy path-list rules are synthesized into intents on GET), `structureIssues` (Draft-persistable graph validity), and `lifecycle` (see above). `qualificationPathCount` / `progressionPathCount` reflect expanded domain path counts for hub summaries. Competition `actions` includes `AddCompetitionStage`. Readiness may include blocker `StructureGraphInvalid`.

**Cup-tree read (lot 4, persisted `CupShape` only):**

| Field | Location | Notes |
| :--- | :--- | :--- |
| `cupShape` | `stages[]` | `{ firstRoundConfrontations, roundCount, thirdPlace }`. Competitive `roundCount` excludes third place. Omitted when the phase has no persisted shape (legacy mono-round cups). |
| `cupTreeRounds[]` | `stages[]` | Per-round hub row: `cupTreeRoundNumber`, `roundId`, `name`, `tieFormat`, `materializeEligibleCount`, `materializeCommandEnabled`, optional `applyProgressionFixtureIds`. Third place uses sentinel `0`. |
| `compositionCapacity` | `stages[]` | When `cupShape` is set, equals `2 × firstRoundConfrontations` (not `2^roundCount` heuristic). |
| `roundCount` | `stages[]` | **Unchanged:** still `stage.Rounds.Count` (third place round included when materialized). Use `cupShape.roundCount` for competitive tour count. |
| `cupTreeRoundNumber` | `materialize.confrontations[]` | Per-pair round attribution on the workspace materialize rows. |
| `matchProductionPresentation.primaryGauge.capacity` | `stages[]` | When `cupShape` is set, counts **match slots** for every planned confrontation across all competitive rounds plus third place when enabled, using each round's effective `tieFormat.numberOfLegs` (same unit as `current`). Legacy cups without shape keep the entry-round / materialize-derived capacity. |
| `matchProductionPresentation.primaryGauge.messageKind` | `stages[]` | On a Cup phase in `Ready`, `danger` is emitted only when phase start is blocked for a match-production-related reason; otherwise a partial tree (`attention`) signals remaining materialization without implying start is blocked. |

`GET /api/stages/{id}/schematic` also exposes `cupShape` and schematic `feedWires[]` (intra-tree feeds). On multi-round cup trees, each schematic case may include `placeable: false` for slots outside the entry round (occupants remain on `entry` / `assignment`); omitted when the slot is placeable or the phase is not a multi-round tree. `GET /api/stages/{id}` (overview) exposes the same optional `placeable` on each slot row, bracket-pair feeds (`slotAFeed` / `slotBFeed`), and `round.cupTreeRoundNumber` on cup-tree phases but does not surface `cupShape` (use structure hub `stages[]`). Hub `slotCount`, topology `slotCount`, and draw `placeCount` metrics count entry-round places only on multi-round trees. Legacy cups without shape keep prior wire shapes.

#### `PUT /api/stages/{stageId}/final-ranking-rules` → 204 No Content

Configuration only — does **not** resolve awards, mutate slots, or compute `CompetitionOutcome`. `sourcePairKey` is the structural source key (Cup = `BracketPair.PairKey`; see `docs/guides/local-persistence.md`). An empty `sourcePairKey` → **400** `Application.InvalidStructureIntent`. Send `clear: true` to clear. A body with neither a non-empty `paths` list nor `clear: true` (or with both) → **400** `Application.RulesReplaceRequiresListOrClear`.

`expectedVersion` is required: `finalRankingRulesVersion` of the phase in the structure view (`stages[]`). The value is opaque. When the stored rules have changed since, directly or through another structure change, the save is refused with **409** `Application.ContentStale` and nothing is written, unless the requested rules are already the stored ones: the call then succeeds without writing. Lifecycle and closed-competition refusals come first. A save from an outdated version reports `Application.ContentStale` rather than the refusal its old content would cause.

```json
{
  "expectedVersion": "<finalRankingRulesVersion>",
  "paths": [
    {
      "sourcePairKey": "P1",
      "outcome": "Winner",
      "rank": 1
    },
    {
      "sourcePairKey": "P1",
      "outcome": "Loser",
      "rank": 2
    }
  ]
}
```

```json
{ "expectedVersion": "<version>", "clear": true }
```

The source pair must exist on the stage. Unique `(sourcePairKey, outcome)` pairs and unique ranks (`rank ≥ 1`). Rejected while the stage is Running / Suspended / Completed (`StructureNotMutable`).

### `POST /api/stages/{stageId}/resolution/cascade-preview` → `CascadeReplaceResponse`

Read-only preview of an explicit cascade replacement. Computes the version token, the played matches, and the replacements without applying them and without persisting. The body names the stale occupant the organiser confirms (`Slot`, `Group`, or `Population`).

```json
{
  "target": "Slot",
  "entryId": "<guid>",
  "slotKey": "Champ",
  "groupId": null
}
```

```json
{
  "versionToken": "<sha256 hex>",
  "playedMatches": [
    {
      "matchId": "<guid>",
      "stageId": "<guid>",
      "homeEntryId": "<guid>",
      "awayEntryId": "<guid>",
      "homeName": "Alpha",
      "awayName": "Beta",
      "stageName": "Final",
      "legIndex": null
    }
  ],
  "replacements": []
}
```

`playedMatches` lists finished matches the confirmation will return to not played. `homeName` and `awayName` are the display names of the entries captured before the cascade; a missing entry or a blank name is `null`. `stageName` is the name of the match's phase. `legIndex` is set only when that confrontation has more than one leg and the fixture attachment is known; otherwise `null`. `versionToken` is the state the confirmation must send back. Unknown occupant → **404** `Application.CascadeReplaceOccupantNotFound`. Direct assignment, a non-replayable kind, an occupant that is not stale, a completed phase in the chain, a cycle, an indeterminate origin, or a live match → **409** with `Application.CascadeReplaceDirectAssignment`, `Application.CascadeReplaceNotReplayable`, `Application.CascadeReplaceNotStale`, `Application.CascadeReplaceCompleted`, `Application.CascadeReplaceCycle`, `Application.CascadeReplaceIndeterminate`, or `Application.CascadeReplaceLiveBlocked`.

### `POST /api/stages/{stageId}/resolution/cascade-replace` → `CascadeReplaceResponse`

Confirms the preview. One save. The body is the preview body plus `versionToken`. A token that no longer matches the stored stages and matches → **409** `Application.CascadeReplaceConflict`. The same codes as the preview apply. `replacements` lists occupants whose entry changed. A finished match in `playedMatches` is left Scheduled, with no result and no player sheet, and drops out of standings until a new result is recorded.

### `POST /api/stages/{stageId}/resolution/release-preview` → `ResolutionReleaseResponse`

Read-only preview of releasing one unconfirmed place. Computes the version token, the place that would be cleared, the unplayed matches whose side becomes to be determined, and the other places whose freshness would change. Nothing is persisted. The body names the occupant.

```json
{
  "target": "Slot",
  "entryId": "<guid>",
  "slotKey": "Champ",
  "groupId": null
}
```

```json
{
  "versionToken": "<sha256 hex>",
  "releases": [
    {
      "stageId": "<guid>",
      "target": "Slot",
      "slotKey": "Champ",
      "groupId": null,
      "entryId": "<guid>",
      "entryName": "Nord"
    },
    {
      "stageId": "<guid>",
      "target": "Population",
      "slotKey": null,
      "groupId": null,
      "entryId": "<guid>",
      "entryName": "Nord"
    }
  ],
  "detachedMatches": [
    {
      "matchId": "<guid>",
      "stageId": "<guid>",
      "legIndex": 1,
      "side": "Home",
      "homeEntryId": "<guid>",
      "awayEntryId": "<guid>",
      "homeName": "Nord",
      "awayName": "Sud"
    }
  ],
  "affectedOccupants": [
    {
      "stageId": "<guid>",
      "target": "Slot",
      "slotKey": "Suite",
      "groupId": null,
      "entryId": "<guid>",
      "stateBefore": "Perime",
      "stateAfter": "AJour",
      "entryName": "Nord",
      "stageName": "Aval",
      "placeLabel": "Suite"
    }
  ]
}
```

`releases` lists the place that is cleared. It also lists a `Population` row when that release removes the team from the composition. The row is absent when a slot, a group, or a direct assignment on the same phase still holds the team. `entryName` is the competition display name. `detachedMatches` lists each leg of the bracket pair, with `homeName` and `awayName` when the competition still lists those entries. On leg 2, slot A is away. `affectedOccupants` lists other places whose freshness state changes after a full recalculation. `stateBefore` and `stateAfter` are `AJour`, `Perime`, or `Indetermine`. `placeLabel` is the slot key or the group name. `stageName` is the phase. An occupant that disappears is not a row here; the population removal is a `releases` row. Unknown occupant → **404** `Application.ResolutionReleaseOccupantNotFound`. A provenance other than qualification or progression, a configuration cause, or a population entry that is still referenced → **409** `Application.ResolutionReleaseNotReleasable`. A place that is not unconfirmed → **409** `Application.ResolutionReleaseNotIndeterminate`. A completed phase → **409** `Application.ResolutionReleaseCompleted`. A direct assignment → **409** `Application.ResolutionReleaseDirectAssignment`. A live or finished match that involves the team → **409** `Application.ResolutionReleaseBlockedByPlayedMatch`. A cancelled match that involves the team → **409** `Application.ResolutionReleaseBlockedByCancelledMatch`. The release guard and the detachment use that same code. An attached match on a group, a population, or a non-bracket place while the phase is Draft or Ready → **409** `Application.ResolutionReleaseBlockedByMatches`. The same case while the phase is Running or Suspended → **409** `Application.ResolutionReleaseBlockedByMatchesRunning`. A team still held by a published draw, or by a cancelled draw whose placements remain → **409** `Application.ResolutionReleaseBlockedByDraw`.

A stored provenance of `Directe` returns `Application.ResolutionReleaseDirectAssignment` at the first kind check. The guard list also uses that code when a qualification or progression place still holds a direct assignment. `Application.ResolutionReleaseNotReleasable` stays the code for every other kind, including a draw. The direct-provenance message names the assignment the organiser can remove.

Witnesses removed with the place are the form-path rows whose fingerprint is the released path. A witness for another path is left in place, including when the team remains seated in a group of the same phase. `releasable` is false when the structure read was given no match summaries. A summary dictionary that contains the phase with an empty list means that phase has no matches.

### `POST /api/stages/{stageId}/resolution/release` → `ResolutionReleaseResponse`

Confirms the preview. One save. The body is the preview body plus `versionToken`. A token that no longer matches → **409** `Application.ResolutionReleaseConflict`. The same codes as the preview apply, and the unconfirmed check is evaluated again under the exclusive lock. The place is left empty. A second confirmation conflicts because the token changed. A new preview of the empty place is **404**.

### `POST /api/stages/{sourceId}/resolution/release-definitive-preview` → `DefinitiveResolutionReleaseResponse`

Read-only preview of releasing every definitive place fed by the source phase. An optional `destinationStageId` keeps only the places stored on that phase. Nothing is persisted. A missing source phase is **404** `Application.StageNotFound`.

```json
{ "destinationStageId": "<guid>" }
```

```json
{
  "versionToken": "<sha256 hex>",
  "releases": [
    {
      "stageId": "<guid>",
      "target": "Slot",
      "slotKey": "Champ",
      "groupId": null,
      "entryId": "<guid>",
      "entryName": "Nord",
      "stageName": "Terminal",
      "placeLabel": "Champ",
      "populationRemoved": true,
      "sideEffect": false
    }
  ],
  "detachedMatches": [],
  "exclusions": [
    {
      "stageId": "<guid>",
      "target": "Slot",
      "slotKey": "B",
      "groupId": null,
      "entryId": "<guid>",
      "entryName": "Sud",
      "stageName": "Terminal",
      "placeLabel": "B",
      "code": "Application.ResolutionReleaseBlockedByCancelledMatch"
    }
  ],
  "affectedOccupants": []
}
```

`releases` lists each primary place, then a `Population` row with `sideEffect: true` when that release removes the team from the composition. `populationRemoved` is true on the primary row in that case, and on a primary row whose target is already `Population`. `detachedMatches` uses the same shape as the single release, with home and away names. `exclusions` lists definitive places the guards refuse, or a place whose release throws, each with the refusal or exception `code`. A place that is not definitive is omitted, not excluded. `affectedOccupants` lists other places whose freshness changes after a full recalculation, before and after the releases. The same definitiveness function feeds this preview, the structure occupant `definitive` / `releasable` fields, and the confirmation.

### `POST /api/stages/{sourceId}/resolution/release-definitive` → `DefinitiveResolutionReleaseResponse`

Confirms the preview. One save. The body repeats `destinationStageId` and `versionToken`, plus `places`: the primary rows only (`sideEffect` false), in the preview order.

```json
{
  "destinationStageId": null,
  "versionToken": "<sha256 hex>",
  "places": [
    {
      "stageId": "<guid>",
      "target": "Slot",
      "entryId": "<guid>",
      "slotKey": "Champ",
      "groupId": null
    }
  ]
}
```

The confirmation rechecks the token and judges each place again. A missing `places` array or a blank `versionToken` is **400** `Application.InvalidStructureIntent`. A malformed body is **400**. A stale non-blank token → **409** `Application.ResolutionReleaseConflict`. A named place that is no longer definitive → **409** `Application.ResolutionReleaseNotDefinitive`. Any other difference in the primary list → **409** `Application.ResolutionReleaseBatchChanged`. Either conflict writes nothing. A missing source phase is **404**.

### `POST /api/stages/{destinationId}/resolution/release-definitive-deleted-preview` → `DefinitiveResolutionReleaseResponse`

Read-only preview of the definitive places on that destination whose source phase was removed from the competition. The body is empty. The response is the same as the source-scoped preview, including `versionToken`, exclusions, and the same refusal codes. A missing destination is **404** `Application.StageNotFound`. Places whose source phase still exists are not included.

### `POST /api/stages/{destinationId}/resolution/release-definitive-deleted` → `DefinitiveResolutionReleaseResponse`

Confirms that preview. One save, under the same exclusive lock. The body is `versionToken` plus `places` (primary rows only, in preview order). A missing `places` array or a blank `versionToken` is **400** `Application.InvalidStructureIntent`. A stale token, a place that is no longer definitive, and any other change of the primary list return the same **409** codes as the source-scoped confirmation, and write nothing. A missing destination is **404**.

### `POST /api/stages/{stageId}/qualification/apply` → `QualificationApplyResponse`

Refusals include **409** `Stage.CupBeyondEntryRoundSlot` when a resolved path targets a cup slot outside the entry round on a multi-round tree.

The command also refuses **409** `Application.QualificationMatchesRequired` when a source match is still open or a planned match is missing, and **409** `Application.QualificationAlreadyApplied` when a Population, Group, or non-Swiss Form path was already applied and the expected team has changed. Swiss Form and Swiss Population qualification stay allowed when the previous team can leave.

```json
{
  "appliedCount": 1,
  "assignments": [
    { "stageId": "<guid>", "slotKey": "Champ", "entryId": "<guid>" }
  ]
}
```

### `POST /api/stages/{stageId}/matches/materialize` → `MaterializeMatchesResponse`

Creates Fixtures/Matches for Championship / Groups round-robin. No request body. Reads persisted `Stage.MatchGenerationFormat` for RR (see ConfigureStructure above). **Not applicable to Cup or Swiss** (`Application.MaterializationFailure` — Cup and Swiss round 1 use `materialize-from-slots`).

```json
{
  "createdCount": 6,
  "attachedMatchIds": ["<guid>", "..."],
  "alreadyComplete": false
}
```

### `GET /api/stages/{stageId}/swiss/next-round-preview` → `SwissNextRoundPreviewDto`

Read-only pairing plan for the **next** Swiss round (round 2 and later). Uses the same calculation as `POST …/swiss/generate-next-round` but **writes nothing** (no Matchday, Fixture, Match, or bye). At round 1 the response is HTTP 200 with `ready: false`, `blockerCodes` containing `Application.SwissRoundOneRequiresCaseMaterialization`, empty `pairs`, and no fingerprint. When generation is not possible, returns `ready: false` with `blockerCodes` (HTTP 200), not 5xx.

```json
{
  "ready": true,
  "blockerCodes": [],
  "nextRoundIndex": 2,
  "generatedRoundCount": 1,
  "plannedRoundCount": 8,
  "pairs": [
    {
      "homeEntryId": "<guid>",
      "homeDisplayName": "Team A",
      "awayEntryId": "<guid>",
      "awayDisplayName": "Team B"
    }
  ],
  "bye": null,
  "previewFingerprint": "<sha256-hex>",
  "standings": [
    {
      "entryId": "<guid>",
      "rank": 1,
      "points": 6
    }
  ]
}
```

`previewFingerprint` is omitted when `ready` is false. It is deterministic from `nextRoundIndex`, home/away pair order, and optional bye (no timestamp).

`standings` is optional. Omitted when `ready` is false or when no match of the phase is finished yet (first round preview). When present, one row per team in the phase composition (pairings and optional bye), sorted by ascending `rank`, with engine rank and points (phase penalties and bye points included). Distinct ranks even when points tie.

### `POST /api/stages/{stageId}/swiss/generate-next-round` → `GenerateNextRoundResponse`

Generates the next Swiss round from round 2 (pairings + Matchday + Matches, optional bye). Stage must be **Running**. Round 1 returns **409** `Application.SwissRoundOneRequiresCaseMaterialization` and is created by `POST …/matches/materialize-from-slots` (home = case A, pair key Pk, bye written from SN when N is odd). Distinct from `…/matches/materialize` (Championship / Groups RR).

Optional request body:

```json
{
  "previewFingerprint": "<sha256-hex from GET …/next-round-preview>"
}
```

When omitted, behaviour is unchanged from earlier API versions. When provided and the recalculated preview (under the competition lock) no longer matches, the server refuses without writing — **`Application.SwissRoundPreviewStale`** (HTTP 409).

```json
{
  "roundIndex": 2,
  "createdCount": 4,
  "attachedMatchIds": ["<guid>", "..."],
  "byeEntryId": null
}
```

A repeated confirmation never returns the round it already created. It is refused with HTTP 409 and writes nothing:

| State when the request is repeated with the same fingerprint | Code |
| :--- | :--- |
| Created round not finished, or it was the last planned round | `Application.SwissRoundGenerationFailure` |
| Created round finished and the following round can be generated | `Application.SwissRoundPreviewStale` |

Without a fingerprint, the request always targets the following round.

| Gate | Allowed |
| :--- | :--- |
| Stage | Swiss (`SwissSettings`) + `Running`, and the next round is 2 or later |
| Previous round | Fully **Finished** before generating the next |
| Planned rounds | At most `SwissSettings.RoundCount` |
| Competition | Not Suspended / Completed / Archived |

Host contract: `MyClub.PlayUp.Host.Contracts.GenerateNextRoundResponse`.

### `POST /api/stages/{stageId}/matches/materialize-from-slots` → `MaterializeMatchesResponse`

**Distinct from** `…/matches/materialize`. Materializes Cup and Swiss round-1 confrontations from stage **`BracketPair`** identities (creates Fixture with `BracketPairKey` + Matches). Swiss writes the round-1 bye from the unpaired case when N is odd. Does **not** invent pairs — only existing stage `BracketPairs`. The stage must be **Ready**.

```json
{
  "pairKeys": ["P1", "P3"],
  "planEntireRound": false
}
```

| Body | Behaviour |
| :--- | :--- |
| non-empty `pairKeys` | Only those pairs. Each key must exist on the stage **and** be eligible; unknown or ineligible → fail-closed (**409** `Application.MaterializationFailure`). A blank, malformed or repeated key → **400** `Application.MaterializationPairKeyInvalid`. `planEntireRound` is ignored. |
| `planEntireRound: true` and omitted / `null` / `[]` `pairKeys` | Every **eligible** pair on the round, including a pair whose side is still unknown |
| omitted keys and `planEntireRound` omitted or `false` | Refused (`Application.CupRoundPlanSelectionRequired`) |

**Eligible (cup):** the bracket pair exists, its slots exist, and any sides that are already known are distinct. A side may still be unknown (`EntryId` null) so the confrontation can be planned before Apply. An empty pair stays eligible; planning the whole round still requires `planEntireRound`. Championship and group materialization still require two entries on every match. A Fixture whose attachments already cover the tie legs counts as materialized, including when a side is null.

### Deferred match participants

`Match.home.entryId` and `Match.away.entryId` (list, detail, consultation) are nullable. `null` means that side is not known yet. `sourceSlotKey`, when present, is the fixture slot that feeds that side (Slot A is home on leg 1; leg 2 mirrors). Existing rows keep both identifiers. Start (`POST /api/matches/{id}/start`), finish (`POST /api/matches/{id}/finish`), and result correction (`PUT /api/matches/{id}/result`) return `Match.ParticipantsUnresolved` while either side is null. A known side is not replaced by Apply (`Match.ParticipantAlreadyResolved`); replacement is out of scope.

When `planEntireRound` resolves to no eligible pairs: if every stage `BracketPair` already has a Fixture → `AlreadyComplete` with empty created; otherwise `MaterializationFailure` (“no eligible pairs”). Explicit `pairKeys` that already have a Fixture are **not** eligible (fail), not treated as idempotent success.

Response shape is the same `MaterializeMatchesResponse` as materialize.

| Gate | Allowed |
| :--- | :--- |
| Competition | `Draft` \| `Ready` \| `Running` |
| Target stage | `Draft` \| `Ready` only |
| Target stage `Running` | Rejected (`Application.StructureNotMutable`) |
| StructureLocked / AttachMatch on Running stage | Unchanged — not unlocked by this endpoint |

### `GET /api/stages/{stageId}/matches` → 200 `MatchSummaryDto[]`

Lists matches for the stage. No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | Stage or competition not found |

### `POST /api/stages/{stageId}/matches/dematerialize` → 200 `DematerializePhaseResponse`

Removes generated matches for the phase when structure mutation requires it (Championship dematerialize). No request body. Response: `removedMatchCount`, `removedRoundNumber`.

| HTTP | When |
| :--- | :--- |
| **200** | Dematerialized (or nothing to remove) |
| **404** | Stage or competition not found |
| **409** | Closed competition or structure not mutable |

### Match sheet

### `GET /api/matches/{matchId}` → 200 `MatchDetailDto`

Match sheet read. No request body.

- `resultEntry` is `null` unless the match is the deciding leg of a round confrontation. Otherwise `{ extraTimeAllowed, penaltyShootoutAllowed, shootoutWhen }`. `shootoutWhen` is the score of this leg that leaves the tie level: `{ goalDifference, exactScore }`, where `goalDifference` is home minus away goals and `exactScore` is set only when away goals apply. It is `null` when no shootout is allowed, or when the first leg is not a played result between the same two entries.
- `canCorrectResult` is `true` when the match is finished, its stage is `Running` or `Suspended`, and the competition is neither `Completed` nor `Archived`.

`GET /attention` reports `TieUndecided` (blocking, target `Match`, the deciding leg; `params.stageId`) when every leg of a round confrontation is over and no side wins it. It is not reported after a forfeit or walkover, once the stage is `Completed`, or once the competition is closed. Attention `TieUndecided` is not itself a completion reason. Normal competition completion still refuses an undecided cup final that decides the winner of the last stage, including after that stage is `Completed`.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | Match not found (`Application.MatchNotFound`) |

### `POST /api/matches/{matchId}/start` → 204 No Content

Starts the match (Domain → `Live`). No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Started |
| **404** | Match not found |
| **409** | Unresolved participants (`Match.ParticipantsUnresolved`), invalid transition, or closed competition |

### `POST /api/matches/{matchId}/finish` → 204 No Content

Finishes the match. Body: `FinishMatchRequest` (scores, `resultType`, optional shootout fields, `expectedRunningScore`).

`expectedRunningScore` `{ "homeGoals": 1, "awayGoals": 0 }` is the running score the caller saw; omit it or send `null` when it saw none. The finish is refused when it differs from the stored running score, so a match being played live cannot be finished without it. The submitted result may differ from the running score.

| HTTP | When |
| :--- | :--- |
| **204** | Finished |
| **400** | Invalid result (`Match.InvalidResult`) |
| **404** | Match not found |
| **409** | Running score changed in the meantime (`Application.RunningScoreChanged`), unresolved participants, or invalid transition |

### `PUT /api/matches/{matchId}/result` → 204 No Content

Corrects a finished match result. Body: `CorrectMatchResultRequest` (`type`, `homeGoals`, `awayGoals`, optional `extraTimePlayed` and shootout fields, `expectedResult`).

`expectedResult` is required, with every member: `{ "type": "Played", "homeGoals": 2, "awayGoals": 1, "extraTimePlayed": false, "shootout": null, "homeEntryId": "…", "awayEntryId": "…" }`. It is the result and teams the caller based the correction on, as `GET /api/matches/{matchId}` returns them (`result`, `home.entryId`, `away.entryId`). When the stored result or either team differs, nothing is written, even if the requested result equals the stored one.

| HTTP | When |
| :--- | :--- |
| **204** | Corrected |
| **400** | Invalid result, or `expectedResult` missing |
| **404** | Match not found |
| **409** | Result or teams changed in the meantime (`Application.MatchResultChanged`), or match not finished or domain conflict |

### `POST /api/matches/{matchId}/declared-participations` → 204 No Content

Adds a declared participation on the match sheet. Body: `AddDeclaredParticipationRequest` (`memberId`, `side`, `compositionStatus`, optional `jerseyNumber`).

| HTTP | When |
| :--- | :--- |
| **204** | Added |
| **400** | Invalid jersey number |
| **404** | Match not found |
| **409** | Member or composition conflict |

### `DELETE /api/matches/{matchId}/declared-participations/{memberId}` → 204 No Content

Removes a declared participation. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Removed |
| **404** | Match or member not found |
| **409** | Domain conflict |

### `PUT /api/matches/{matchId}/declared-participations/{memberId}/composition-status` → 204 No Content

Changes composition status for a declared participation. Body: `ChangeDeclaredParticipationCompositionStatusRequest` `{ "compositionStatus": "…" }`.

| HTTP | When |
| :--- | :--- |
| **204** | Updated |
| **404** | Match or member not found |
| **409** | Domain conflict |

### `PUT /api/matches/{matchId}/declared-participations/{memberId}/jersey-number` → 204 No Content

Sets jersey number; `jerseyNumber` required member may be `null` to clear. Body: `SetDeclaredParticipationJerseyNumberRequest`.

| HTTP | When |
| :--- | :--- |
| **204** | Updated |
| **400** | Invalid jersey number |
| **404** | Match or member not found |
| **409** | Domain conflict |

### `PUT /api/matches/{matchId}/running-score` → 204 No Content

Sets in-play running score. Body: `SetRunningScoreRequest` (`homeGoals`, `awayGoals`, `expectedRunningScore`). `expectedRunningScore` `{ "homeGoals": 0, "awayGoals": 0 }` is required: it is the score the caller based the change on. When the stored score differs, nothing is written, even if the requested score equals the stored one.

| HTTP | When |
| :--- | :--- |
| **204** | Updated |
| **400** | Invalid running score, or `expectedRunningScore` missing |
| **404** | Match not found |
| **409** | Running score changed in the meantime (`Application.RunningScoreChanged`), match not live, or domain conflict |

### `POST /api/matches/{matchId}/recorded-goals` → 204 No Content

Records a goal. Body: `RecordGoalRequest` (scorer, period, minute, optional assister).

| HTTP | When |
| :--- | :--- |
| **204** | Recorded |
| **400** | Invalid goal data |
| **404** | Match not found |
| **409** | Match state conflict |

### `PUT /api/matches/{matchId}/recorded-goals/{goalId}` → 204 No Content

Corrects a recorded goal. Body: `RecordGoalRequest`.

| HTTP | When |
| :--- | :--- |
| **204** | Updated |
| **400** | Invalid goal data |
| **404** | Match or goal not found |
| **409** | Domain conflict |

### `DELETE /api/matches/{matchId}/recorded-goals/{goalId}` → 204 No Content

Removes a recorded goal. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Removed |
| **404** | Match or goal not found |
| **409** | Domain conflict |

### `POST /api/matches/{matchId}/recorded-substitutions` → 204 No Content

Records a substitution. Body: `RecordSubstitutionRequest`.

| HTTP | When |
| :--- | :--- |
| **204** | Recorded |
| **400** | Invalid substitution |
| **404** | Match not found |
| **409** | Domain conflict |

### `PUT /api/matches/{matchId}/recorded-substitutions/{substitutionId}` → 204 No Content

Corrects a substitution. Body: `RecordSubstitutionRequest`.

| HTTP | When |
| :--- | :--- |
| **204** | Updated |
| **404** | Match or substitution not found |
| **409** | Domain conflict |

### `DELETE /api/matches/{matchId}/recorded-substitutions/{substitutionId}` → 204 No Content

Removes a substitution. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Removed |
| **404** | Match or substitution not found |
| **409** | Domain conflict |

### `POST /api/matches/{matchId}/recorded-disciplinary-events` → 204 No Content

Records a disciplinary event. Body: `RecordDisciplinaryEventRequest`.

| HTTP | When |
| :--- | :--- |
| **204** | Recorded |
| **400** | Invalid event |
| **404** | Match not found |
| **409** | Domain conflict |

### `PUT /api/matches/{matchId}/recorded-disciplinary-events/{disciplinaryEventId}` → 204 No Content

Corrects a disciplinary event. Body: `RecordDisciplinaryEventRequest`.

| HTTP | When |
| :--- | :--- |
| **204** | Updated |
| **404** | Match or event not found |
| **409** | Domain conflict |

### `DELETE /api/matches/{matchId}/recorded-disciplinary-events/{disciplinaryEventId}` → 204 No Content

Removes a disciplinary event. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Removed |
| **404** | Match or event not found |
| **409** | Domain conflict |

### Media (Play'Up Host)

Full storage behaviour is documented in [`media.md`](media.md). The Host exposes:

### `POST /api/media` → 201 `MediaMetadataDto`

Upload binary media. `multipart/form-data` with non-empty field `file`. Response metadata includes `id`, `contentType`, `byteSize`, `originalName`, `createdAt`. `Location` `/api/media/{mediaId}`.

| HTTP | When |
| :--- | :--- |
| **201** | Stored |
| **400** | Invalid content type, size, signature mismatch, or unreadable multipart (see `media.md`) |

### `GET /api/media/{mediaId}` → 200 `MediaMetadataDto`

Metadata for one item. No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | `Media.NotFound` |

### `GET /api/media/{mediaId}/content` → 200 (binary)

Streams bytes with stored `Content-Type`. No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | `Media.NotFound` |
| **500** | Storage read failure (`Media.StorageReadFailed`) |

Typical product flow (Overview is readiness + navigation only):

```text
Overview (MaterializeFromOccupiedSlots)
  → navigate to Stage
  → user selects BracketPair keys, or confirms planning the whole round (`planEntireRound`)
  → POST /api/stages/{id}/matches/materialize-from-slots
```

These DTOs live in `MyClub.PlayUp.Host/Contracts`. They expose Guids only — no Domain aggregates.

### `POST /api/stages/{stageId}/draws` → 201 `DrawSummaryDto`

Creates a draw on the stage. Body: `CreateDrawRequest` (`kind`, optional `intent`). `Location` `/api/stages/{stageId}/draws/{drawId}`.

| HTTP | When |
| :--- | :--- |
| **201** | Created |
| **400** | Invalid kind or intent |
| **404** | Stage or competition not found |
| **409** | Launch blocked (grid not vacant, active draw, inbound feed reserve, …) or closed competition |

### `POST /api/stages/{stageId}/draws/{drawId}/inputs` → 200 `DrawSummaryDto`

Configures draw inputs. Body: optional `ConfigureDrawInputsRequest` `{ "intent": "Default" | "Rerun" | "Partial" }` (omitted → `Default`).

| HTTP | When |
| :--- | :--- |
| **200** | Configured |
| **404** | Stage, draw, or competition not found |
| **409** | Configure blocked or closed competition |

### `POST /api/stages/{stageId}/draws/{drawId}/generate` → 200 `DrawGenerationDto`

Generates draw resolution candidates. No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Generated (or existing resolution returned per use case) |
| **404** | Stage or draw not found |
| **409** | No solution, invalid draw state, or closed competition |

### `POST /api/stages/{stageId}/draws/{drawId}/publish` → 204 No Content

Publishes the draw resolution. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Published |
| **404** | Stage or draw not found |
| **409** | Invalid draw transition or closed competition |

### `POST /api/stages/{stageId}/draws/{drawId}/publish-and-apply` → 204 No Content

Publishes then applies the draw in sequence. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Published and applied (apply failure leaves draw published) |
| **404** | Stage or draw not found |
| **409** | Invalid draw transition or closed competition |

### `POST /api/stages/{stageId}/draws/{drawId}/apply` → 204 No Content

Applies a published draw to structure. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Applied |
| **404** | Stage or draw not found |
| **409** | Draw not publishable/applicable or closed competition |

### `POST /api/stages/{stageId}/draws/{drawId}/cancel` → 204 No Content

Cancels the draw. No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Cancelled |
| **404** | Stage or draw not found |
| **409** | Invalid transition or closed competition |

### `POST /api/stages/{stageId}/fixtures/{fixtureId}/apply-progression` → 204 No Content

Applies progression for one fixture (Cup / bracket). No request body.

| HTTP | When |
| :--- | :--- |
| **204** | Applied |
| **404** | Stage or fixture not found |
| **409** | Progression pending/conflict, fixture without round (`Application.ProgressionRequiresRound`), reapplication after the expected team changed (`Application.ProgressionAlreadyApplied`), or closed competition |

### Slot draw inputs — `Partial`

`POST /api/stages/{stageId}/draws` and `POST /api/stages/{stageId}/draws/{drawId}/inputs` accept `intent`: `Default`, `Rerun`, or `Partial` (omitted → `Default`). Create applies that intent. Groups `Rerun` runs the vacant-grid guard before the draft exists, so an occupied grid is **409** `Application.DrawLaunchGridNotVacant` and no draw is stored.

| Intent | What is drawn | Occupants |
| :--- | :--- | :--- |
| `Default` | Encoding F: composition pool, current occupants as Fixed*. **Groups:** fixed = current occupants that belong to the composition (manual, qualified, or left by a previous apply). Pots are the current composition via the shared pot function. Refused (409, no new behaviour on an already refused create) when an inbound feed reserves a place (`Application.DrawGroupSeatsReservedByInboundFeed`), an occupant is outside the composition (`Application.DrawFixedOutsideComposition`), two fixed teams share a pot in one group (`Application.DrawFixedPotConflict`), a group holds more teams than the draw capacity (`Application.DrawFixedExceedsCapacity`), pots are missing (`Application.DrawPotsMissing`), or the shape cannot be drawn (`Application.DrawGroupShapeInvalid`). `reasons` names the groups, pots, and teams. **Slot:** unchanged — Apply skips a slot whose occupant is already the instructed team and refuses a different occupant or a move |
| `Rerun` | Full reshuffle. Refused when the grid is not vacant or a direct assignment exists (`Application.DrawLaunchDirectAssignmentPresent` when a direct assignment is present; otherwise `Application.DrawLaunchGridNotVacant`), including on Groups create, before any draft. A Cup rerun pool stays the applied pool intersected with the composition. Groups redo is not this intent: it is `Default` | Not cleared by configure or generate |
| `Partial` | Slot only. Unplaced teams into free slots (no occupant and feed Missing), exact count | Left out of the pool and the resolution, so a later release of this draw does not clear them |

`Partial` refusals are HTTP 409: `Application.DrawNoFreeSlot` (no free slot, even if extra teams remain), `Application.DrawNotEnoughTeams`, `Application.DrawTooManyTeams`. Generate does not write slot occupants. Publish-and-apply is what fills the free slots. Cup redo on a Partial draw (no fixed slots) re-runs the same Partial after releasing only aligned draw placements; Default + fixed Cup redo stays a `Rerun`. Redo stays hidden until the draw is applied (`Application.DrawRedoRequiresApplied`).

### `GET /api/stages/{stageId}` → 200 `StageOverviewDto`

Stage hub read (draws, lifecycle, tirage display metrics). No request body.

| HTTP | When |
| :--- | :--- |
| **200** | Found |
| **404** | Stage or competition not found |

Tirage read model (cup draw display derived at read time):

Cup draw display is derived at read time. It is not a stored provenance (“this team came from draw #2”).

`draws[]` (every draw):

| Field | Values | Notes |
| :--- | :--- | :--- |
| `inputsIntent` | `Default` \| `Rerun` \| `Partial` | Intent recorded when inputs were configured. Omitted configuration stays `Default`. |
| `slotPlacements[].origin` | `Draw` | Present on resolution lines. A line in **this** draw's resolution is `Draw`. |
| `groupPlacements[].origin` | `Draw` \| `Feed` \| `Manual` | `Draw` when the entry is absent from `Inputs.FixedGroups` (a draw with no inputs is entirely `Draw`). `Feed` when it is fixed and `GroupResolutionProvenances` still records that group and entry as `Qualification` or `Progression`. `Manual` for every other fixed entry, including a qualified team that has left its group. The value is the place at draw time. |
| `displayMetrics` | object \| null | Draft **Slot** draws only. Same counts as `slotDrawDisplayMetrics`. Null for Group draws and for Published / Cancelled draws (those must not mirror the phase's current occupation). |
| `slotDisplayCells` | array \| null | Cup slots. Null for Group draws (no `alreadyPlaced` on a group rerun). |

`slotDrawDisplayMetrics` on the stage (null when the stage has no slots) is the current partial-draw count. It is **not** a historical snapshot.

When an applied slot draw has a freed drawn slot and the phase still accepts manual-entry edits, the overview also carries `manualEntriesAddAllowed: true` and `manualEntriesRemovableIds` (manual entries that occupy no slot and are not cited by that draw). Both fields are omitted otherwise.

`displayMetrics` / `slotDrawDisplayMetrics`:

| Field | Meaning |
| :--- | :--- |
| `unplacedEntryCount` | Composition entries that do not occupy a slot |
| `vacantSlotKeyCount` | Free slots |
| `vacantSlotKeys` | Those keys, stage order |
| `alreadyPlacedEntryCount` | Composition occupants without a structural feed |
| `entryCount` | Composition size (duo hero, teams) |
| `placeCount` | Slot count (duo hero, places) |

A free slot has no occupant and a missing feed. An occupant **outside composition** is withdrawn: the slot is not in `vacantSlotKeys`, and that entry is not in the unplaced count. Withdrawn does not become a free place until the domain clears the slot.

`slotDisplayCells[]` for a **Draft** Slot draw (`cellState`, team fields, `origin`):

| `cellState` | `origin` | When |
| :--- | :--- | :--- |
| `Drawn` | `Draw` | Slot is in this draw's resolution |
| `AlreadyPlaced` | `Manual` | Composition occupant preserved beside the draw (direct assignment, resolved occupant, or an occupant left by a previous Published draw after that draw was cancelled) |
| `Reserved` | `Feed` | Filled structural feed and the slot is not in this resolution. Qualification, progression, draw-target, and non-unique feeds. A qualification feed with an occupant is `Reserved`, not `Withdrawn`. A unique direct feed with no team on the slot is `Reserved` / `Feed`: not free, and not `AlreadyPlaced`. The JSON name is `Reserved`; the C# member is `HeldByFeed` |
| `Withdrawn` | `Manual` | Occupant outside composition, no structural feed. Not `Reserved`. Not a free place |
| `Free` | omitted / null | No occupant, feed missing |

A **unique direct assignment with the team on the slot** (`AssignEntryToSlot`) is `Manual` / `AlreadyPlaced` (« Déjà placée »), not `Feed`. That placement is the manual one. A unique direct feed **without** a team on the slot is not a free place and not « Déjà placée »: `Reserved` / `Feed`.

Published and Cancelled Slot draws do not use the current phase. Each structural slot is either `Drawn` (in **that** draw's resolution, team and `origin: Draw` from the resolution) or `OutsideDraw` (absent from that resolution, no team, no origin). They are not `AlreadyPlaced`, `Reserved`, `Free`, or `Withdrawn` derived from the present. Releasing an occupant on the phase does not change those cells.

Contributor copy for a manual origin, when a tooltip is shown: “Display origin: manual or from a previous draw.” The API does not send that sentence.

### `POST /api/stages/{stageId}/draws/{drawId}/release-aligned-placements` → `ReleaseDrawAlignedPlacementsDto`

Decision D — explicit liberate: clears occupants that still exactly match this draw’s resolution. Slot: `SlotResults` (`EntryId` match, no DirectAssignment). Group: `GroupResults` when the entry is still in that group, via the draw removal path (Draft or Ready). Does **not** cancel the draw, does **not** replace divergent occupants, and does **not** revert Ready to Draft. The draw must be Cancelled; otherwise `Application.DrawReleaseRequiresCancelled` (409), including when the draw is also not Resolved. A Cancelled draw that is not Resolved, or a published draw still applied on the stage → `DrawReleaseFailure` (409). Group release on a Ready stage with attached matches → `Application.DrawReleaseBlockedByAttachedMatches` (409). Slot and Group release on Running, Suspended, and Completed → `Stage.StructureLocked` (409). Draft Group release keeps the per-entry opponent coherence check (`Stage.MaterializedOpponentConflict`).

```json
{
  "releasedCount": 2,
  "skippedCount": 1
}
```

| Gate | Allowed |
| :--- | :--- |
| Competition | Not `Completed` \| `Archived` (same lifecycle mutation gate as Cancel) |
| Draw | Slot or Group, Cancelled, and Resolved. Not Cancelled → `DrawReleaseRequiresCancelled` (409) |
| Stage | Draft or Ready. Running, Suspended, and Completed → `Stage.StructureLocked` (409). Ready Group release is refused when matches are attached (`DrawReleaseBlockedByAttachedMatches`, 409) |
| Per placement | Skip when direct assignment (Slot), vacant, or divergent occupant |

### `POST /api/stages/{stageId}/draws/{drawId}/redo` → `DrawGenerationDto`

Atomic "Refaire le tirage": in one `UseCaseExecutor` command (single `SaveChanges`), cancels the current draw, releases the placements the draw itself assigned, then creates, configures, and generates the preview of a new draw of the same kind. No request body. On any guard failure or mid-sequence domain error nothing is persisted — the original draw stays `Published`/applied and its placements stay occupied.

**Groups.** Drawn teams are the resolution minus `FixedGroups`. Release removes only those. The new draw is `Default` on the composition at redo time: every remaining occupant (manual, qualified, or left by the previous apply) is fixed, and pots come from the launch rule. A team that joined the composition after Apply is not included by Redo. Removing or moving a drawn occupant makes the draw no longer applied. Fixed occupants (`FixedGroups`) can be edited after Apply without leaving the applied state, except when the draw has no drawn entry. Removing a drawn occupant makes Redo **409** `Application.DrawRedoRequiresApplied`; Cancel, Release, then a new `Default` create is what takes the current composition and recomputes pots. The launch rule runs before Cancel, treating the drawn teams as vacant. A Groups refusal carries ProblemDetails `reasons`, the same fragments as `redo.blockDetail` on the stage projection.

**Cup.** On a Partial draw (no `FixedSlots`), redo cancels, releases only aligned draw placements, then configures and generates a new Partial on the current free slots and unplaced teams—the same launch rule as create. Direct assignments and qualification/progression reservations are kept; a late entrant is drawn when there is room, otherwise redo is **409** `Application.DrawTooManyTeams` before cancel. On a Default draw with `FixedSlots`, redo stays `Rerun` (full reshuffle on the applied pool intersected with the composition, vacant-grid guard and direct-assignment guard unchanged).

The guard reuses the `DrawActionEvaluator` `Redo` action (the same evaluator backing the stage projection) before running the sequence:

The command rejects any `Redo` state other than `Available`, not just `Blocked`:

| Check | Code (409) |
| :--- | :--- |
| Draw not applied on the stage (Hidden on the read projection — Draft, Published not yet consumed, or already Cancelled) | `Application.DrawRedoRequiresApplied` |
| Release guard (same as explicit Release, evaluated as if the draw were already cancelled) | `Application.DrawReleaseBlockedByAttachedMatches`, `Stage.StructureLocked`, `Stage.MaterializedOpponentConflict` |
| Cup Partial redo: partial reservation on a releasing slot while another free slot remains | `Application.DrawLaunchGridNotVacant` |
| Cup Partial redo: no free slot, or bijection mismatch on unplaced teams vs free slots | `Application.DrawNoFreeSlot`, `Application.DrawNotEnoughTeams`, `Application.DrawTooManyTeams` |
| Cup Default + `FixedSlots`: any stage direct assignment | `Application.DrawLaunchDirectAssignmentPresent` |
| Cup Default + `FixedSlots`: target slots not vacant once this draw's own placements are excluded | `Application.DrawLaunchGridNotVacant` |
| Groups: the shared launch rule, with this draw's drawn teams (resolution minus fixed groups) treated as vacant, refuses before Cancel. Nothing is saved. Typical codes: `Application.DrawGroupShapeInvalid`, `Application.DrawGroupSeatsReservedByInboundFeed`, `Application.DrawFixedPotConflict`, `Application.DrawFixedOutsideComposition`, `Application.DrawFixedExceedsCapacity`, `Application.DrawPotsMissing` | same code |

The upfront check runs with the full competition stage list (same as the stage read model when the repository loads every phase). Apply, Release, and Cancel keep the single-stage evaluator; only Redo and the read projection pass every phase. When the upfront check is `Available`, a mid-sequence failure (for example applying a preview after a new direct assignment on a targeted slot) still rolls back the whole command; publish-and-apply on such a stale preview returns **409** `Application.DrawApplyFailure` with nothing applied.

```json
{
  "drawId": "<guid>",
  "isResolved": true,
  "isNoSolution": false,
  "status": "Draft",
  "resolutionState": "Resolved"
}
```

| Gate | Allowed |
| :--- | :--- |
| Competition | Not `Completed` \| `Archived` (same lifecycle mutation gate as Cancel) |
| Draw | Applied (Published and consumed) Slot or Group draw. Not applied (Hidden on the read projection) → `Application.DrawRedoRequiresApplied` (409) |
| Stage | Draft or Ready. Running, Suspended, and Completed → `Stage.StructureLocked` (409) |

### `POST /api/stages/{stageId}/schedule/generate` → `ScheduleProposalDto`

Proposes placements without saving them. **Clients should treat `outcome` as the canonical result** (`Success`, `NoSolution`, `InvalidRequest`, `SearchLimitReached`); it is serialized as a JSON string enum. The legacy `isSuccess` / `isNoSolution` / `isInvalidRequest` flags remain for existing callers; all three are `false` on `SearchLimitReached`. `assignments` is filled only on `Success`. `errors` is always present: it is filled only on `InvalidRequest`, and is `[]` otherwise.

- `InvalidRequest` → the scheduling engine rejected the request as inconsistent. Each `errors` item is `{ code, message, subjects }`:
  - `code` — stable machine-readable code, one per validation rule (table below). `Scheduling.InvalidRequest` is a reserved fallback and is no longer emitted. Clients that matched it must match the specific code instead.
  - `message` — English diagnostic text. Not contractual: do not parse it or show it as-is.
  - `subjects` — GUID strings of the match or resource ids the error refers to, in the order given in the table. Empty when the error is about the whole request. The table states which kind of id each subject is.
  - An invalid horizon (start after end) is rejected when the horizon is built, as `Scheduling.HorizonInvalid`, and never reaches this response.

Only `Scheduled` and `Postponed` matches are scheduled. Without `targetMatchIds`, all of them are targets; a requested match with another status returns **409** `Application.ScheduleGenerationFailure` with `reasons`, as does a stage with no attached match or nothing left to schedule. An empty `resourceIds` → **400** `Application.ScheduleResourceRequired`. Placements of cancelled matches are ignored.

The sporting order is a constraint: a leg starts after the previous leg ends; a Swiss matchday and a cup round start after the previous one ends; the third-place match starts after the semi-finals. Championship and group matchdays are not ordered. A match that keeps its placement constrains the targets even outside the horizon; when no room is left, the outcome is `NoSolution`. Targets are explored in sporting order, whatever the order of `targetMatchIds`.

Repeated ids are rejected before any load as **400** `Application.ScheduleRequestDuplicateId` (a `ProblemDetails` error, not a 200 `InvalidRequest`). This covers a repeated id in `resourceIds`, and a repeated id in a non-empty `targetMatchIds`. `extensions.reasons` lists one entry per repeated id. The check runs before the stage lookup, so a request with duplicates and an unknown stage returns **400**, not **404**.

Current stage placements are taken into account as follows: placements of the target matches are ignored (apply replaces them); placements that do not overlap the horizon are ignored; a placement that overlaps the horizon is kept as a fixed occupation only when it lies fully inside the horizon and on a requested resource. Any other overlapping placement blocks the request with **409** `Application.ScheduleBlockedByExistingPlacement`, with one `reasons` entry per blocking placement, so that a proposal never double-books a resource already used by the stage. The `Scheduling.FixedOutsideHorizon` and `Scheduling.ExistingAssignmentResourceUnknown` codes are therefore not produced by this endpoint.

The `Scheduling.DuplicateTargetMatch` and `Scheduling.DuplicateResourceContext` codes below are no longer produced by this endpoint for those inputs. They remain as domain codes for callers of the domain generator.

| Code | Meaning | Subjects |
| :--- | :--- | :--- |
| `Scheduling.DuplicateMatchContext` | Match contexts share a match id. | duplicated match ids |
| `Scheduling.DuplicateResourceContext` | Resource contexts share a resource id. | duplicated resource ids |
| `Scheduling.DuplicateTargetMatch` | `targetMatchIds` contains a duplicate. | duplicated match ids |
| `Scheduling.MatchParticipantMissing` | A match has an expected participant that is missing. | `[matchId]` |
| `Scheduling.AllowedStartWindowsEmpty` | A match declares an empty list of allowed start windows. | `[matchId]` |
| `Scheduling.AllowedStartWindowsOverlap` | A match's allowed start windows overlap or are adjacent. | `[matchId]` |
| `Scheduling.AllowedResourceUnknown` | A match allows a resource that is not in the request. | `[matchId, resourceId]` |
| `Scheduling.ResourceAvailabilityOverlap` | A resource's availability windows overlap or are adjacent. | `[resourceId]` |
| `Scheduling.TargetMatchUnknown` | A target match has no scheduling context. | `[matchId]` |
| `Scheduling.ExistingAssignmentMatchUnknown` | An existing assignment refers to a match with no scheduling context. | `[matchId]` |
| `Scheduling.ExistingAssignmentResourceUnknown` | An existing assignment refers to a resource not in the request. | `[resourceId]` |
| `Scheduling.MatchContextUnused` | A match context is neither a target nor part of an assignment or constraint. | `[matchId]` |
| `Scheduling.PrecedenceEndpointUnknown` | A precedence refers to a match with no scheduling context. Reported alone, without the unschedulable code. | `[predecessorId, successorId]` |
| `Scheduling.PrecedenceEndpointUnschedulable` | A precedence endpoint is neither fixed nor a target. | `[predecessorId, successorId]` |
| `Scheduling.PrecedenceCycle` | Precedences form a cycle. | the match ids of the cycle, in traversal order |
| `Scheduling.SameStartEndpointUnknown` | A same-start constraint refers to a match with no scheduling context. Reported alone. | `[matchAId, matchBId]` |
| `Scheduling.SameStartEndpointUnschedulable` | A same-start endpoint is neither fixed nor a target. | `[matchAId, matchBId]` |
| `Scheduling.MinimumSeparationEndpointUnknown` | A minimum separation refers to a match with no scheduling context. Reported alone. | `[matchAId, matchBId]` |
| `Scheduling.MinimumSeparationEndpointUnschedulable` | A minimum separation endpoint is neither fixed nor a target. | `[matchAId, matchBId]` |
| `Scheduling.FixedOutsideHorizon` | A fixed assignment falls outside the horizon. | `[matchId]` |
| `Scheduling.FixedOutsideAvailability` | A fixed assignment falls outside its resource's availability. | `[matchId]` |
| `Scheduling.FixedSameStartConflict` | Fixed assignments force two same-start matches to different starts. | `[matchId]` |
| `Scheduling.FixedOverlap` | Two fixed assignments overlap on the same resource. | `[matchAId, matchBId]`, the earlier-starting match first (ties: request order) |
| `Scheduling.FixedMinimumGap` | Two fixed assignments on the same resource violate the minimum gap. | `[matchAId, matchBId]`, the earlier-starting match first (ties: request order) |
| `Scheduling.FixedPrecedenceViolation` | Fixed assignments violate a precedence. | `[predecessorId, successorId]` |
| `Scheduling.FixedSeparationViolation` | Fixed assignments violate a minimum separation. | `[matchAId, matchBId]`, ordered by ascending `Guid` value (the separation is normalised) |

```json
{
  "isSuccess": false,
  "isNoSolution": false,
  "isInvalidRequest": true,
  "assignments": [],
  "outcome": "InvalidRequest",
  "errors": [
    { "code": "Scheduling.DuplicateResourceContext", "message": "Resource contexts must have unique resource identities.", "subjects": ["0193a1b2-0000-7000-8000-000000000001"] }
  ]
}
```

- `SearchLimitReached` → the search stopped at its step budget before finding or ruling out a schedule. Nothing is known about feasibility; narrow the targets, horizon or resources and retry.
- Inputs above `ScheduleGenerationLimits` → **400** `Application.ScheduleGenerationLimitExceeded`, with `reasons`: granularity below 5 minutes, match duration outside 1–1440 minutes, horizon over 366 days, or more than 2,000,000 candidate placements (targets × resources × start slots).
- A client that disconnects cancels the search; ASP.NET Core records **499**.

### `POST /api/stages/{stageId}/schedule/apply` → **204**

Body: `{ assignments: [{ matchId, start, resourceId }], targetMatchIds, matchDurationMinutes? }`. Only the targets are written. `matchDurationMinutes` (1–1440, default 90) is used to check overlaps and is not stored; send the value used to generate.

The calendar that would result is checked. **409** `Application.ScheduleApplyConflict`, with one `reasons` entry per conflict and nothing saved, when a changed placement: belongs to a match that is not `Scheduled` or `Postponed`; overlaps another match on the same resource or for the same participant; or breaks the sporting order described above. Conflicts between placements that the request leaves unchanged are not reported. Placements of cancelled matches are ignored.

## Health endpoints

Both answer in `text/plain` with only `Healthy` (**200**) or `Unhealthy` (**503**).

| Endpoint | Answers | Checks |
| :--- | :--- | :--- |
| `GET /health` | Is the process alive? | None: it stays **200** when a database is down |
| `GET /health/ready` | Can the Host serve requests? | Play'Up and Media databases are reachable, have no pending migration and none unknown to the application; the Media storage folder exists and is writable |

The cause of a **503** is only in the Host logs: one `Error` entry per failing check (`playup-database`, `media-database`, `media-storage`), with the exception when there is one. EF Core may add its own entry when a query fails.

| Log message | Cause |
| :--- | :--- |
| `Database is unreachable.` | The connection failed |
| `Database has pending migrations: <names>.` | The schema is behind the code |
| `Database has migrations unknown to this application: <names>.` | The schema was migrated by a newer version: install that version, or restore a backup |
| `Database migration state could not be read.` | The connection works but reading the applied migrations failed |
| `Media storage folder is missing: <path>` | `Media:StorageRoot` is not an existing folder |
| `Media storage folder is not writable: <path>` | A file cannot be created in the folder |

## Error contract (`ProblemDetails`)

Every 4xx and 5xx API response is `application/problem+json`, whatever the request `Accept` header, with `status`, `title` and `correlationId`. `code` is present when the refusal has one; `detail`, when present, is an English diagnostic. This includes the responses no endpoint writes, such as an unknown route or an unsupported method.

Health probes (`/health`, `/health/ready`) and the rejection of an invalid `Host` header are not API responses and keep their own body.

| HTTP | When |
| :--- | :--- |
| **403** | A `POST`, `PUT`, `PATCH` or `DELETE` whose `Sec-Fetch-Site` header is `cross-site` (case-insensitive). No `code`. See [host-exposure.md](host-exposure.md). |
| **404** | Missing resource — `ApplicationFailureException` in the `NotFound` category, or a `DomainException` whose code ends with `NotFound` |
| **409** | The current state refuses the request — `ApplicationFailureException` in the `Conflict` category, or any other `DomainException` (`extensions.code` = Domain code) |
| **400** | The request is wrong whatever the current state — `ApplicationFailureException` in the `Invalid` category, or an unreadable request |
| **405** | The route exists but not for this method |
| **413** | The request body exceeds the server limit |
| **415** | An endpoint with a JSON body receives a body whose `Content-Type` is absent or not JSON |
| **500** | Unhandled exception, or mapped server failure (e.g. Media `Media.StorageDeleteFailed`) |

### Correlation

- Request may send `X-Correlation-Id` (non-empty, ≤ 128 chars, `[A-Za-z0-9._-]`). Invalid or missing values are replaced by a server-generated Guid (`D` format).
- Every response includes `X-Correlation-Id` with the resolved value.
- Error `ProblemDetails` include the same value as `extensions.correlationId` (serialized alongside other extensions on the wire).

ProblemDetails extensions:

- `correlationId` — links the client-visible error to server logs for the same request
- `code` — machine-readable string (SPA maps via `errors` i18n namespace; English `detail` is diagnostic fallback)
- `reasons` — optional string array (e.g. completion blockers)

### Application error categories

Every code in `ApplicationErrorCodes` declares one category (`ApplicationErrorCategory`), and the Host derives the status from it. A code that is not listed below is a `Conflict` (409). `title` names the category (`Not found`, `Conflict`, `Invalid request`); clients select their message from `code`.

`PUT /api/competitions/{id}/regulation` with a minimum below 1, a maximum below the minimum or a maximum above 256 → **400** `Application.EntryRulesOutOfRange`; a maximum the current competition cannot accept stays **409**. `PUT /api/stages/{stageId}/swiss-settings` with a `teamCount` outside 2–256 → **400** `Application.InvalidStructureIntent` (**409** first when the stage is not editable). `PUT /api/stages/{stageId}/cup-shape` on a stage that is not a cup tree → **409** `Application.CupShapeNotApplicable`. `apply-progression` on a fixture that no round hosts → **409** `Application.ProgressionRequiresRound`.

A rule value the request carries that no state could accept is **400**. On the competition regulation and on stage `match-rules`, `standing-rules`, `tie-format`, `rounds/{roundId}/tie-format`, `tie-format-edits`, `draw-rules` and `rounds`, it keeps its Domain code: `Rules.MatchDurationInvalid`, `Rules.ExtraTimePolicyInvalid`, `Rules.PenaltyShootoutPolicyInvalid`, `Rules.AdministrativeResultPolicyInvalid`, `Rules.RankingCriteriaInvalid`, `Rules.HeadToHeadModeInvalid`, `Rules.DisciplinaryRulesInvalid`, `Rules.TieFormatInvalid`, `Rules.DrawRulesInvalid`. A saved forfeit scale must award the winner strictly more goals than the loser (`forfeitWinnerGoals` > `forfeitLoserGoals`); a scale already stored that does not meet that rule stays readable.

A group capacity below 2 (add group, set capacity) → **400** `Application.GroupCapacityOutOfRange`. On `cup-shape`, a round count outside 1–8 or a third place with fewer than 2 rounds → **400** `Application.CupShapeOutOfRange`; shapes the stored first round cannot hold stay **409** `Stage.CupTreeInvalid`. Both are checked after the phase status, so a phase whose status locks the edit answers **409** first (as does set capacity while the competition is Running or Suspended); they are checked before the match and applied-draw locks, which then answer **400** for these values.

The same holds for these values, which keep their Domain code:

| Value | Code |
| :--- | :--- |
| Blank or too long competition name | `Competition.NameInvalid` |
| Blank or too long entry name, declared member name | `Competition.InvalidDisplayName`, `Competition.InvalidMemberDisplayName` |
| Too long short name (or blank where it is required), malformed team color | `Competition.InvalidShortName`, `Competition.InvalidTeamColor` |
| Scheduled start after scheduled end | `Competition.InvalidSchedule` |
| Too long stage name, or blank one on rename | `Stage.NameInvalid` |
| Blank or too long round name, too long group name | `Stage.InvalidDisplayName` |
| Blank or too long slot key; matchday number below 1 | `Stage.SlotKeyInvalid`, `Stage.MatchdayInvalid` |
| Empty identifier, where the route does not document `Application.InvalidStructureIntent` for it | `Common.IdEmpty` |
| Negative goals, unknown result type, shootout with one side only, forfeit or walk-over with an equal score | `Match.InvalidResult` |
| Negative running score; negative jersey number | `Match.InvalidRunningScore`, `Match.InvalidJerseyNumber` |
| Qualification intents: order or positions out of range, fields that do not fit `sourceKind`, negative `minimumPoints`, two destination kinds, blank or repeated slot key, duplicate order or id, destination count other than the number of positions (not `EachGroup`), a slot targeted twice | `Rules.QualificationIntentInvalid`, `Rules.QualificationConditionInvalid`, `Rules.QualificationPathInvalid`, `Rules.QualificationDestinationInvalid` |
| Progression intents: order below 1, two destination kinds, duplicate order, blank or repeated slot key, a slot targeted twice | `Rules.ProgressionRulesInvalid` |
| Final ranking paths: rank below 1, duplicate rank or source and outcome, too long `sourcePairKey` | `Rules.FinalRankingRulesInvalid`, `Stage.CupTreeInvalid` |

Where the value is checked while the operation runs, a phase or competition state that refuses the operation first still answers **409**.

A request body that omits a required member, sends `null` for a non-nullable one, or cannot be read is **400** without `code`, except that an enum value refused while reading carries the field's existing business `code` when that field has one. Other unreadable bodies stay without `code`. So is a `POST /api/media` request that is not multipart, cannot be read, or has no non-empty `file` field. A `null` element in `intents`, `paths`, `roundEdits`, `assignments` or `places` is **400** `Application.InvalidStructureIntent`.

#### Required and optional request members

Every member of a request body is required, has a default, or is refused by the endpoint with its own code when it is absent. The refusal of an omitted required member comes before the resource is read, so it also precedes **404** and **409**, and nothing is written. It has no `code`, except on `PUT /api/stages/{stageId}/slots/{slotKey}/assignment`, which returns `Application.InvalidStructureIntent`. An unknown member is ignored: a misspelled required member is **400**, a misspelled optional one takes its default.

**Set or clear.** These members are required and accept `null`, which clears the stored value. Omitting one is **400**:

| Route | Members |
| :--- | :--- |
| `POST /api/competitions/{id}/presentation` | `shortName`, `logoMediaId` |
| `POST /api/competitions/{id}/schedule` | `scheduledStart`, `scheduledEnd` |
| `POST /api/competitions/{id}/entries/{entryId}/presentation` | `logoMediaId`, `primaryColor`, `secondaryColor` (`shortName` is required and cannot be cleared: `null` is `Competition.InvalidShortName`) |
| `PUT /api/matches/{id}/declared-participations/{memberId}/jersey-number` | `jerseyNumber` |

**Defaults.** A replace route writes the default over the stored value when the member is omitted, unless the table says that the stored value is kept:

| Body | Omitted member | Default |
| :--- | :--- | :--- |
| Match `finish`, `result` | `extraTimePlayed` | `false` |
| | `penaltyShootoutHomeGoals`, `penaltyShootoutAwayGoals` | no shootout |
| Match `declared-participations` | `jerseyNumber` | no number |
| Match `recorded-goals`, record and correct | `assisterMemberId` | no assister |
| Competition `entries` | `teamId` | generated |
| Competition `regulation`, stage `match-rules` | `forfeitWinnerGoals`, `forfeitLoserGoals` | `3`, `0` |
| | `hasExtraTime`, `hasPenaltyShootout` | `false` |
| Competition `regulation` | `allowedTypes`, `headToHeadMode` | stored value kept |
| | `rankingCriteria` | `Points`, `GoalDifference`, `GoalsFor`, `HeadToHead` |
| Stage `standing-rules` | `headToHeadMode` | stored value kept |
| Stage and round `tie-format`, `tie-format-edits` entries | `clear` | `false` |
| | `numberOfLegs` | `1` |
| | `hasAwayGoalsRule`, `hasExtraTimeRule`, `hasPenaltyShootoutRule` | `false` |
| `tie-format-edits` | `replaceDefault` | `false` |
| Stage `draw-rules` | `clear` | `false` (`mode` is then required, otherwise `Application.InvalidStructureIntent`) |
| | `numberOfPots`, `numberOfSeeds` | none |
| Qualification, progression and final ranking rules | `clear` | `false` |
| Qualification and progression intents | `destinationForm` | `false` |
| `schedule/generate`, `schedule/apply` | `matchDurationMinutes` | `90` |
| `schedule/generate` | `targetMatchIds` | every schedulable match |
| `materialize-from-slots` | `planEntireRound` | `false` |

For any other nullable member, omitting it is the same as sending `null`: the value is absent, or the endpoint refuses it with its own code. `replacementEntryId` is refused with `Application.InvalidStructureIntent` when omitted, and without `code` when `null`.

Other codes thrown as Application failures but declared by the Domain (`Rules.EntryRulesInvalid`, `Match.ParticipantsUnresolved`, cup capacity refusals) are 409. A Swiss `teamCount` outside 2–256 on `POST /api/competitions/{id}/structure` → **400** `Application.InvalidStructureIntent`; a count above the competition maximum stays **409** `Rules.EntryRulesInvalid`.

Partial draw inputs are built by the server from the unplaced teams. The `Application.DrawGenerationFailure` guards on them (fixed occupants, pool mismatch) protect that invariant and stay **409**.

#### `NotFound` (404)

- `Application.StageNotFound`
- `Application.CompetitionNotFound`
- `Application.MatchNotFound`
- `Application.DeclaredMemberNotFound`
- `Application.CascadeReplaceOccupantNotFound`
- `Application.ResolutionReleaseOccupantNotFound`

#### `Invalid` (400)

- `Application.StageNotInCompetition`
- `Application.TieFormatRequired`
- `Application.DrawKindNotSupported`
- `Application.DrawInputsIntentNotSupported`
- `Application.ScheduleGenerationLimitExceeded`
- `Application.ScheduleRequestDuplicateId`
- `Application.ScheduleApplyFailure`
- `Application.InvalidStructureIntent`
- `Application.EntryRulesOutOfRange`
- `Application.GroupCapacityOutOfRange`
- `Application.CupShapeOutOfRange`
- `Application.RulesReplaceRequiresListOrClear`
- `Application.CupBracketNotPowerOfTwo`
- `Application.MaterializationPairKeyInvalid`
- `Application.ScheduleResourceRequired`
- `Application.CupRoundPlanSelectionRequired`
- `Application.InvalidCompletionMode`
- `Application.MediaNotFound`
- `Application.InvalidDeclaredMemberRole`
- `Application.EmptyEntryLot`
- `Application.DuplicateEntryLotId`
- `Application.InvalidSide`
- `Application.InvalidCompositionStatus`
- `Application.MatchNotInCompetition`
- `Application.InvalidDisciplinaryType`

#### Extra extensions

`Application.ReadyConsumerWouldBreak` also returns `consumerStageIds`. A refused group lot entry also returns `entryId`.

Overview from-slots readiness is projected only when an opportunity exists (occupied uncovered slots). It does **not** leave a standing regulation blocker `InsufficientOccupiedSlots` when slots are still empty during early Cup construction.

## Frontend boundary

The client should depend only on:

- HTTP routes + named JSON DTOs
- Guid strings + enum strings
- ProblemDetails `code` / `reasons`

It must not depend on Domain entities, EF, repositories, `UseCaseExecutor`, or Application assemblers.
