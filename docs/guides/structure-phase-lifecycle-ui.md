# Structure — phase lifecycle UI (spec appendix)

**Purpose:** Git-side design reference for Structure phase **lifecycle UI on the phase fiche (header)** and **Matchs operational content** (`#operational-matchs`), including match stats during exploitation and the **fiche vs aside** responsibility split.

**Problems messaging (Matchs column):** [structure-problems-contract.md](./structure-problems-contract.md) (**paused** — local pilot). Transversal audit: [organizer-problems-audit.md](./organizer-problems-audit.md) (working draft). Product intent and durable UX decisions remain in **Notion** (*MyClub*); this document records **agreed direction**, **open product choices**, and **facts verified in code** so mockups and PRs do not drift from the domain.

**Last code audit:** 2026-10-17 — Lifecycle V2 **aligned**; **fiche / aside Matchs split** (`omitLifecycle` on `#operational-matchs`) **VERIFIED** (Vitest `50c4354f`). Earlier audit (2026-10-13): Matchs lifecycle block, reverts, Start gates, materialize Ready-only, exploitation gauge **clos/total**. Places N Qual→Forme: **Acceptée** Notion. Stepper / matrice 2b **N/A** (removed).

**Notion validation:** 2026-10-12 — [Arbitrage Structure — cycle de vie et gel construction](https://app.notion.com/p/3f775fb92d10817eb795ddb5fc52dd9c).

**Product SoT (V2 lifecycle contract):** [Lifecycle phase — UI Structure](https://app.notion.com/p/3f575fb92d10816a96a9cf3c70de7bca) — **Contrat cycle de phase V2** (2026-10-12, DECIDED). This appendix records **code facts** and **gaps vs that contract**; narrative contract lives in Notion only.

**Cup Start / R0 (accepted 2026-10-17):** [cup-lifecycle-start-mutability-arbitration.md](../design/structure-lifecycle/cup-lifecycle-start-mutability-arbitration.md) — Start 1a, preventive materialize UX, dematerialize CTA discoverability.

**PR gate (2026-10-13):** Lifecycle V2 SPA **shipped**; matrice 2b **superseded** (stepper removed). **2c** destination meter **delivered**.

**Notion arbitration (product):** [Arbitrage matrice 2b — bandeau cycle Structure (2026-10-11)](https://app.notion.com/p/3f675fb92d1081dba56afcbfacbd32e7) — **superseded** by Matchs-column lifecycle UI (2026-10-12). Update [Lifecycle phase — UI Structure](https://app.notion.com/p/3f575fb92d10816a96a9cf3c70de7bca) after merge.

---

## Product arbitrations (2026-10-11)

| Topic | Status |
| :---- | :----- |
| Lifecycle — five domain statuses | **DECIDED** |
| UX separation — badge / stepper / match stats | **DECIDED** |
| Rename « Réglement » (step `Regulation`) | **OPEN** — confirm exact scope of `StructureGraphInvalid` first (§ below) |
| Prepare gates absent from stepper (false green) | **ALIGNED** — Matchs column `disabledReasonCode` + copy (no stepper) |
| Error fallback (2b) | **ALIGNED** (2026-10-13) — `problems.lifecycle.*` + `problems.mutation._unknown` |
| Read-model extension (2a) | **CONDITIONAL** — after 2b limits evaluated in use |

---

## How to read this document

| Tag | Meaning |
| :-- | :------ |
| **DECIDED** | Direction validated in conversation; treat as contract unless explicitly re-opened in Notion. |
| **OPEN** | Wording or product choice not fixed; do not ship copy as final. |
| **VERIFIED** | Statement checked against current C# / TypeScript implementation (file references). |
| **GAP** | Observed mismatch between UI projection and domain/read model. |

---

## Three notions (DECIDED)

These must stay **separate** in copy and layout; none replaces another.

1. **Cycle de vie** — domain `StageStatus`: `Draft`, `Ready`, `Running`, `Suspended`, `Completed`.
2. **État de construction sportive** — structure, équipes, places, tirage, sorties, matérialisation (read-model checklist + structure issues).
3. **Actions organisateur** — `PrepareStage`, `StartStage`, `CompleteStage`, `SuspendStage` / `ResumeStage`, reverts (**fiche header** lifecycle toolbar); competition-level actions may also appear on Overview.

**Presentation rule (DECIDED; fiche/aside split shipped 2026-10-17):**

| Surface | Role |
| :------ | :--- |
| **Fiche header** (`StructurePhaseFicheHeader` + `StructurePhaseHeaderLifecycle`) | Official **badge**; lifecycle **transition + revert** buttons; **why** Start/Prepare/Complete is blocked (`disabledReasonCode` copy when shown); **remediation** deep links. |
| **Aside Matchs** (`#operational-matchs`, `StructurePhaseOperationalStrip` with `layoutVariant: 'aside-matchs'`, **`omitLifecycle={true}`**) | Match **production** (materialize/dematerialize), exploitation **match stats**, link to match list, format-specific production guidance — **no** lifecycle CTAs and **no** duplication of lifecycle block paragraphs suppressed elsewhere (`shouldShowPrimaryBlockMessage` in `problems/matchsColumnVisibility.ts`). |
| **Composition strip** (`layoutVariant: 'composition'`) | **Out of scope** for the Matchs aside product contract; may still embed lifecycle when `omitLifecycle` is false. |

**Cross-surface copy (DECIDED):** the same underlying gate may appear on **fiche** (transition impact + remediation) and in **Matchs** (operational production state + materialize action) with **different** wording — do **not** repeat the fiche lifecycle paragraph inside `#operational-matchs`.

**Removed:** header status band and Prepare stepper (false-green checklist).

**Product SoT (aside visibility):** [Matrice UI Structure — présentation par statut de phase](https://app.notion.com/p/3fa75fb92d10811abec9fc2c771584c4) — **O-MAT-VIS-1** (2026-10-17, DECIDED). Summary below; full tables live in Notion.

---

## Matchs aside tile — product contract (O-MAT-VIS-1)

**Scope:** `#operational-matchs` only (`layoutVariant: 'aside-matchs'`, `omitLifecycle={true}`). **Not** `structure-problems-contract.md` (Paused).

**Visibility (product):** show the tile (status ≠ Draft) only when the aside **presents** at least one useful block: hub **production** (gauge, production empty state explaining a real blocker, primary Materialize when `presentation === 'actionable'`, dematerialize when `dematerialize.enabled` and production visibility rules apply), **match progression** rendered per status contract, or **view matches** link when the strip shows it. Non-actionable production empty states (e.g. `PhaseRosterIncomplete`) **are** useful. **Not sufficient:** Matchs title alone; Ready lifecycle alone; composition/placement/draw signals without tile content. **Swiss Ready (2a):** hide when no useful tile content (guidance `readyNoRounds` is not rendered in aside today). **`GenerateNextRound`:** in scope for Swiss Running/Suspended when the hub exposes `swissGenerateNextRound` (button opens shared preview dialog; blocker copy from server). Revision of **O-MAT-CH-1** / decision A4 (2026-12-10).

**Per-status (content when visible):**

| Status | Tile | Content / CTAs in tile | Fiche owns |
| :----- | :--- | :--------------------- | :--------- |
| Draft | Hidden | — | Prepare |
| Ready | O-MAT-VIS-1 | Production cluster from read model; no Start/Revert | Start, gates, § H Cup |
| Running / Suspended | O-MAT-VIS-1 | Progression if rendered; production per `shouldShowProductionInMatchsSection` + presentation | Complete, Suspend/Resume, Revert |
| Completed | O-MAT-VIS-1 | Progression or matches link **only if strip renders them** — hub signals alone do not force visibility | No lifecycle band |

**Invariants:** I-3 — primary Materialize iff `presentation === 'actionable'`; dematerialize separate (`dematerialize.enabled`). Lifecycle and remediations stay on fiche header only.

**Technical mirror (not normative UX):** `resolveAsideMatchsStripContent`, `shouldShowAsideMatchsTile(stage, presentation)`, `shouldShowProductionInMatchsSection`, `shouldShowMatchExploitationProgress`, `classifyMaterializePresentation` — `structureMatchsSectionUi.ts`, `structureMaterializeCopy.ts`, `StructurePhaseOperationalStrip.tsx`, `swissMatchsGuidance.ts`.

**Tests:** `structureMatchsSectionUi.test.ts`, `StructurePhaseOperationalStrip.test.tsx` (`omitLifecycle`, Suspended production), `phase3MatchsAsideRecette.test.tsx`.

**SPA alignment:** fiche tile visibility uses the same resolver as aside strip content (useful production, progression, view-matches link). Composition strip still gates on `shouldShowMatchsSection(stage)`.

---

## Lifecycle contract (DECIDED narrative, VERIFIED mechanics)

### Status semantics

| Status | Organiser question | VERIFIED domain / application behaviour (summary) |
| :----- | :----------------- | :------------------------------------------------ |
| **Draft** | Still configuring; Prepare not (yet) acquired. | `Stage.Prepare` only from Draft (`Stage.cs`). Many structural edits call `DemoteToDraftIfReady()` when status was Ready. |
| **Ready** | Configuration passed **Prepare** at time T. | `PrepareStage.Execute` then `Stage.Prepare` → Ready. **Not** “matches started” or “exploitation opened”. |
| **Running** | Exploitation **opened** via Start. | `Stage.Start` Ready → Running; `EnsureStructureMutable` blocks structural mutation (`Stage.cs`). |
| **Suspended** | Paused; not closed. | Domain suspend/resume exists; Structure read projects `SuspendStage` / `ResumeStage` on `lifecycle.revertTransition` (fiche header lifecycle toolbar). |
| **Completed** | Phase closed. | `CompleteStage` requires every match Finished or Cancelled (Application); domain allows Complete with **zero** matches (assembler test). |

### Actions (Structure read model today)

| Action | From → To | VERIFIED projection |
| :----- | :-------- | :------------------ |
| **Prepare** | Draft → Ready | `StructureStageLifecycleAssembler.ResolvePrepareTransition` |
| **Start** | Ready → Running | `ResolveStartTransition`; blocked with `InitialRoundNotPlayable` when first cup round has slotted but non-playable fixtures |
| **Complete** | Running / Suspended → Completed | `ResolveCompleteTransition`; disabled with `OpenMatches` when any match not Finished/Cancelled |

**Competition-level gates (VERIFIED):** If competition is `Completed` / `Archived` → `CompetitionClosed`. If competition is `Running` and the phase is a lone Draft or Ready (no peer `Running`, `Suspended`, or `Completed`) → `ConstructionFrozen` on Prepare or Start. A downstream Draft phase with a live peer stays preparable. Its hub actions are the Ready operational set. Heavy structure edits on that Draft phase are denied in Application (`StageStructureEditGuard`, `StructureNotMutable`).

**Copy intent (DECIDED, not final strings):**

- **Ready:** “Configuration validée pour lancer la phase” — distinct from exploitation opened.
- **Start:** Opens sportive phase and **locks structure** for that phase.

**Secondary transitions (VERIFIED):** `RevertToDraftStage`, `SuspendStage`, `ResumeStage` on `lifecycle.revertTransition`; `RevertToReadyStage` on `lifecycle.cancelStartTransition` (Running / Suspended, engagement gate = dematerialize predicate).

**Action order on fiche lifecycle chrome (VERIFIED DOM):** primary transition (Prepare / Start / Complete) → Suspend / Resume icons → cancel start → Revert to draft. Manual browser pass on desktop and narrow viewport recommended before release.

---

## Fiche vs aside — executable verification recipes (VERIFIED 2026-10-17)

**Scope:** documents **current** read + SPA behaviour. Product **§ H** (Option A + 2026-10-18 Ch/G exploitable situation) → **Notion** SoT; open domain predicate → [start-readiness-exploitable-arbitration.md](../design/structure-lifecycle/start-readiness-exploitable-arbitration.md).

| Track | Format / situation | Read `disabledReasonCode` (Start) | Production command (hub) | Remediation (when projected) | Proof |
| :---- | :----------------- | :-------------------------------- | :------------------------- | :--------------------------- | :---- |
| **A** | Cup Ready, R0 fixtures **slotted** with **empty slots**, no **determined** confrontations (`materializedCount` stays 0 until matches are attached) | `IncompleteEntryRound` | `MaterializeFromOccupiedSlots` enabled — an unknown side may be planned | Fiche: `focus=operational-placement&manual=1` — **not** `section=matchs` | Read `10166fbb`; SPA separation `50c4354f` |
| **Poules partial** | Groups Ready, partial materialization, eligible confrontations remain | `UnmaterializedConfrontations` | **`MaterializeMatches`** (actionable partial production) | Fiche: `section=matchs` when remediation link shown; Matchs aside: production CTA only — **no** `UnmaterializedConfrontations` paragraph | Read `32c6186e`; SPA `50c4354f` |
| **Cup partial** | Cup Ready, some pairs determined, not all materialized | `UnmaterializedConfrontations` | **`MaterializeFromOccupiedSlots`** (not `MaterializeMatches`) | Same suppression rule on aside; fiche carries Start gate | Read `fb14feb7`; SPA `50c4354f` |

**Start gate order (VERIFIED, Cup/Ch/G):** `StageStartReadinessGuard` — `UnmaterializedConfrontations` → `DrawObsoleteForConsumption` → `InitialRoundNotPlayable` (Cup). Remediation mapping: `StructureStageLifecycleAssembler.MapRemediationDeepLink`.

**SPA proof (`50c4354f`):** `StructurePhaseFicheHeader.test.tsx` (IRR on fiche + placement `href`); `StructurePhaseOperationalStrip.test.tsx` (`aside-matchs lifecycle separation (omitLifecycle)`).

### Piste C — not an executable recipe

**Claim (invalid under current canonical Cup model):** Ready Cup with **100 % of determined confrontations materialized** **and** Start blocked with **`InitialRoundNotPlayable`**.

**Why it does not hold today:** mono-round canonical Cup production via `MaterializeCupFromOccupiedSlots` can plan a first-round fixture before both sides are known; slotted-but-empty R0 shells without determined confrontations are a **different** situation (piste **A** — production available for unknown sides, Start still blocked). Do **not** add automated tests or manual recette scripts for the piste C combination.

---

## Read model sources (VERIFIED)

| Concern | Location |
| :------ | :------- |
| Lifecycle DTO (transition, checklist, match progress) | `StructureStageLifecycleAssembler.cs` |
| Per-hub assembly inputs | `StructureViewAssembler.cs` → `StructureStageLifecycleInput` |
| Prepare execution (gates + slot feeds + domain) | `PrepareStage/PrepareStage.cs` |
| Flow facts / gate vs graph policy | `CompetitionFlowAnalyzer.cs` (`IsStructureGraphGateIssue`, `IsPrepareGateIssue`) |
| SPA lifecycle UI (fiche) | `StructurePhaseFicheHeader.tsx`, `StructurePhaseHeaderLifecycle.tsx`, `StructurePhaseMatchsLifecycleBlock.tsx` |
| SPA Matchs operational aside | `StructurePhaseOperationalStrip.tsx` (`omitLifecycle` when `layoutVariant === 'aside-matchs'`), `StructurePhaseSchematicAndAside.tsx` (`#operational-matchs`) |
| Matchs column visibility / dedup | `problems/matchsColumnVisibility.ts` (`shouldShowPrimaryBlockMessage`, `shouldShowLifecycleRemediationLink`, `remediationHref`) |
| Lifecycle visibility helpers | `structurePhaseStatusBandModel.ts`, `structureMatchsSectionUi.ts` |
| Transition copy keys | `structure.json` → `lifecycle.disabled.*`, `lifecycle.statusBand.*` (legacy key prefix) |

HTTP: structure hub includes `lifecycle.transition`, optional `lifecycle.revertTransition`, and `lifecycle.matchProgress` (Running / Suspended / Completed). **Prepare stepper / `prepareChecklist` removed** (transition + disabled reasons only).

---

## Prepare: what blocks the transition (VERIFIED)

Order in `ResolvePrepareTransition`:

1. **`DomainAllowsPrepare`** → `disabledReasonCode: StageNotReady`  
   - Swiss: `SwissSettings` required.  
   - Groups: ≥1 matchday and ≥1 group with an entry.  
   - Rounds: always allowed (elimination).  
   - Else: ≥1 matchday.

2. **Structure graph gate** → `disabledReasonCode: StructureGraphInvalid` (always this **aggregate** code on the wire, not the underlying issue id).  
   - True when any `structureIssues` entry satisfies `IsStructureGraphGateIssue`.

3. **Prepare gate diagnostics** → `disabledReasonCode` = **first** matching analyzer code on this stage:  
   `SlotFeedInvalid`, `SlotFeedMultiple`, `SlotFeedMissing`, `CycleDetected`, `RoutingNondeterminism`, `OverCapacityEdge`, `OverExtraction`, `ConfrontationUndecidable`.

4. Else → `enabled: true`.

**Checklist (`prepareChecklist`)** is built in parallel for Draft; `allSatisfied` is **not** equivalent to `transition.enabled` (VERIFIED).

### Prepare checklist items (Host)

| Code | Applicability (summary) | Satisfied when |
| :--- | :---------------------- | :------------- |
| `Entries` | Root composition | Active entries ≥ competition minimum |
| `Places` | `compositionCapacity > 0` | Pool filled (Champ/Swiss: max(composition, active entries)) |
| `Draw` | Draw rules engaged | Draw badge `Applied` |
| `Matches` | Materialize command exposed | Label variant `complete` |
| `Exits` | Qual or prog rules | No exit-related structure issues (incl. `ConfrontationUndecidable` in issue list) |
| `Attribution` | Root Groups/Cup | Affectation / composition rules |

**Attribution** is on the wire but **not** shown in the six-step SPA stepper (DECIDED product layout).

### POST `/stages/{id}/prepare` errors (VERIFIED)

Read model may show `enabled: true` only when gates pass; execution can still fail on race or load skew. Application throws include:

| Problem `code` (representative) | When |
| :------------------------------ | :--- |
| `Application.SlotFeedsInvalid` | Non-unique slot feed resolutions (also used as bucket for several gate codes in `EnsurePrepareGateDiagnostics`) |
| `Application.StructureCycleDetected` | Cycle in Qual/Prog graph |
| `Application.RoutingNondeterminism` | Routing ambiguity |
| `Application.OverCapacityEdge` / `Application.OverExtraction` | Capacity gates |
| `Application.ConfrontationUndecidable` | Tie format cannot decide necessary confrontation |
| Domain `StageErrorCodes.NotReady` / `InvalidConfiguration` | Local structure rules inside `Stage.Prepare` after Application gates |

SPA lifecycle mutations map ProblemDetails via `normalizeLifecycleMutationError` → `problems.lifecycle.*` (prepare gates + `Application.Attribution`) or `errors:*`, else `problems.mutation._unknown` (**ALIGNED** 2026-10-13).

---

## What `StructureGraphInvalid` actually covers (VERIFIED)

**Readiness blocker** (`StructureViewAssembler.BuildReadiness`): competition-level flag when **any** hub has a structure issue with `IsStructureGraphGateIssue(code) == true`.

**Prepare transition** uses the **same** predicate on **this stage’s** `structureIssues` list before prepare-gate codes.

`IsStructureGraphGateIssue` (`CompetitionFlowAnalyzer.cs`):

- **Excluded** from graph gate (treated as Signal or Prepare-only elsewhere):  
  `SlotFeedMissing`, `NonRootUnfed`, `OverCapacityEdge`, `OverExtraction`, `SourcePopulationShortfall`, `PopulationShortfall`, `AuthoredAwardUnreachable`, `ExpectedRankUnreachable`, `ConfrontationUndecidable`.
- **Included** (default `_ => true`): among others, dangling/missing Qual/Prog destination issues from `BuildStructureIssues`, `SlotFeedInvalid`, `SlotFeedMultiple`, `CycleDetected`, `RoutingNondeterminism`, and other analyzer codes not in the exclusion list.

**Important (GAP):** Several codes that **block Prepare** via step 3 (`OverCapacityEdge`, `OverExtraction`, `ConfrontationUndecidable`, `SlotFeedMissing`) are **not** counted as `StructureGraphInvalid`. The Draft stepper step `Regulation` only marks KO when `disabledReasonCode === 'StructureGraphInvalid'`, so Prepare can be disabled while that step stays **green**.

**Not covered by `StructureGraphInvalid` or the six checklist rows (VERIFIED):**

- `StageNotReady` (`DomainAllowsPrepare`) — e.g. Swiss without settings, poule without matchday.
- Prepare gate codes listed above when they are the **first** disabled reason.
- `Attribution` checklist failures.
- Outbound path destination failures detected only at **execute** in `PrepareStage.EnsureOutboundPathDestinations` (may not appear in lifecycle transition).

---

## SPA stepper mapping (VERIFIED)

| Step id (`draftStep`) | Checklist / logic | i18n key (fr today) |
| :-------------------- | :---------------- | :------------------ |
| `Regulation` | KO iff `disabledReasonCode === 'StructureGraphInvalid'` | « Réglement » (**OPEN** label — misaligned with measured signal) |
| `Teams` | `Entries` | « Équipes » |
| `Places` | `Places` | « Places » |
| `Draw` | `Draw` | « Tirage » |
| `Exits` | `Exits` | « Sorties » |
| `Matches` | `Matches` | « Matchs » |

---

## 2b — Fallback matrix (OPEN — spec for arbitration, VERIFIED codes)

Two channels must stay distinct:

| Channel | When | Source of truth |
| :------ | :--- | :-------------- |
| **Anticipated block** | Primary action projected, `enabled: false` | Structure read `lifecycle.transition.disabledReasonCode` (+ optional `remediation`) |
| **Mutation refusal** | User clicked while `enabled: true`, or state changed between read and POST | HTTP ProblemDetails `code` (+ optional `reasons`) |

**Global rules (DECIDED — implement only after Notion signs off the matrix):**

1. **Dedup = same cause, not semantic proximity** — suppress the band paragraph only when the **same gate / same wire code** is already explained elsewhere (e.g. `StructureGraphInvalid` ↔ step `Regulation` KO; `ConfrontationUndecidable` ↔ Exits KO). Do **not** dedup because topics “sound related” (e.g. open-match **stats** do **not** cover every POST completion refusal).
2. **No raw codes in product UI** — every **known** code maps to localized copy; **unknown** codes use a generic localized fallback (not the wire string). Keys `_unknown` remain **OPEN** until the translation contract is validated.
3. **Do not mask gaps** — if `enabled: false` and no step explains it, the UI must still signal blockage. **`StageNotReady`** (VERIFIED): aggregate code only — no sub-cause on `StructureStageLifecycleTransitionDto`; copy must be **honest** (blocked without naming a false precise rule) or the read model must be extended (2a).
4. **Checklist ≠ transition** (VERIFIED) — `prepareChecklist.allSatisfied` does not drive `transition.enabled`.
5. **Anticipated vs POST** — separate rules; a POST refusal must stay understandable when the read had `enabled: true` (stale state, execute-only gates, checklist KO with button enabled). Use **MutationError** + refresh; map `errors:{code}` when known.

**Copy namespaces (today):**

| Surface | Namespace | Notes |
| :------ | :-------- | :---- |
| Band anticipated block | `structure:lifecycle.disabled.{disabledReasonCode}` | Six keys exist today; prepare-gate codes missing |
| Band mutation error | `errors:{ProblemDetails.code}` via `apiErrorLabel` | Full wire code, e.g. `Application.SlotFeedsInvalid` → `errors:Application.SlotFeedsInvalid` |
| Unknown mutation | `problems.mutation._unknown` (then `errors:*` if mapped) | **ALIGNED** |

**Proposed generic fallbacks (OPEN — keys not implemented):**

| Situation | Proposed key |
| :-------- | :----------- |
| Unknown `disabledReasonCode` on band | `structure:lifecycle.disabled._unknown` |
| Unknown ProblemDetails `code` on lifecycle mutation | `structure:lifecycle.mutation._unknown` |

---

### Prepare — anticipated block (`disabledReasonCode`, Draft)

Projection order: `StructureStageLifecycleAssembler.ResolvePrepareTransition`.  
Action code on wire: `PrepareStage`.

| `disabledReasonCode` | Stepper already explains? | Proposed band message (OPEN copy) | i18n key (target) | If already explained elsewhere | Unknown / today |
| :------------------- | :-------------------------- | :-------------------------------- | :---------------- | :----------------------------- | :-------------- |
| `CompetitionClosed` | No | Competition closed — lifecycle actions unavailable | `lifecycle.disabled.CompetitionClosed` | Show band only | **VERIFIED** today |
| `ConstructionFrozen` | No | Lone phase left behind a live competition — not every Draft phase | `lifecycle.disabled.ConstructionFrozen` | Show band + overview link | **VERIFIED** today |
| `StageNotReady` | **No** — aggregate `DomainAllowsPrepare` only | Draft Matchs body uses `lifecycle.state.Draft.detail` (honest aggregate); other surfaces use `problems.lifecycle.StageNotReady` | `problems.lifecycle.StageNotReady` | Show band / draft detail | **ALIGNED** |
| `StructureGraphInvalid` | Yes — step `Regulation` KO | (use stepper + remediation link) | `lifecycle.disabled.StructureGraphInvalid` | **Suppress band** | **VERIFIED** today |
| `ConfrontationUndecidable` | Yes — step `Exits` KO (issue in exit set) | Tie format / exits | `lifecycle.disabled.ConfrontationUndecidable` or reuse `errors:Application.ConfrontationUndecidable` | **Suppress band** (to add) | Today: band may show **raw code** |
| `OverCapacityEdge` | No | Capacity / places | `lifecycle.disabled.OverCapacityEdge` or `errors:Application.OverCapacityEdge` | Show band | Today: **raw code** |
| `OverExtraction` | No | Outbound extraction vs capacity | `lifecycle.disabled.OverExtraction` or `errors:Application.OverExtraction` | Show band | Today: **raw code** |
| `SlotFeedMissing` | No | Missing slot feed | `lifecycle.disabled.SlotFeedMissing` | Show band | Today: **raw code**; not `StructureGraphInvalid` |
| `SlotFeedInvalid` | Partial — may appear in `structureIssues` but step `Regulation` only if aggregate `StructureGraphInvalid` | Invalid slot feed | `lifecycle.disabled.SlotFeedInvalid` | If `StructureGraphInvalid`: suppress; else show band | Often **`StructureGraphInvalid`** instead of this code |
| `SlotFeedMultiple` | Same as above | Conflicting slot feeds | `lifecycle.disabled.SlotFeedMultiple` | Dedup with `StructureGraphInvalid` when aggregate used | Same |
| `CycleDetected` | Partial — included in graph gate → often `StructureGraphInvalid` on wire | Cycle in phase graph | `lifecycle.disabled.CycleDetected` or `errors:Application.StructureCycleDetected` | Suppress if `StructureGraphInvalid` + Regulation KO | Wire may be aggregate |
| `RoutingNondeterminism` | Partial — graph gate | Ambiguous routing | `lifecycle.disabled.RoutingNondeterminism` | Suppress if aggregate graph block | Same |

**Checklist-only gaps (transition may still be `enabled: true`) (VERIFIED + GAP):**

| Checklist code | Stepper step | If unsatisfied but Prepare enabled |
| :------------- | :----------- | :-------------------------------- |
| `Entries` | Teams | Step KO; button may still enable (non-root: N/A) |
| `Places` | Places | Step KO; button may still enable |
| `Draw` | Draw | Step KO; button may still enable |
| `Matches` | Matches | Step KO; button may still enable (championship test) |
| `Exits` | Exits | Step KO; button may still enable if issues empty |
| `Attribution` | *(not in stepper)* | Prepare **disabled** when `AuthoredAwardUnreachable` on non-classifying Cup/KO (`StructurePrepareAttributionGate`) |

---

### Prepare — mutation refusal (POST `/stages/{id}/prepare`)

When `transition.enabled` was true (or stale client). ProblemDetails `code` (VERIFIED in `PrepareStage.cs`, `Stage.Prepare`).

| ProblemDetails `code` | Also on read model? | Stepper | Target copy | Dedup vs band/stepper |
| :-------------------- | :------------------ | :------ | :---------- | :-------------------- |
| `Application.SlotFeedsInvalid` | Sometimes (feeds) | Usually no | `errors:Application.SlotFeedsInvalid` | Show **MutationError** only; optional Structure SoT link (existing `persistentStructureMutationSotHref`) |
| `Application.StructureCycleDetected` | Often as graph / gate | Regulation if `StructureGraphInvalid` | `errors:Application.StructureCycleDetected` | Prefer single surface after refresh |
| `Application.RoutingNondeterminism` | Same | Regulation if aggregate | `errors:Application.RoutingNondeterminism` | Same |
| `Application.OverCapacityEdge` | In `structureIssues`, not stepper | No | `errors:Application.OverCapacityEdge` | MutationError; refresh should set `disabledReasonCode` |
| `Application.OverExtraction` | Same | No | `errors:Application.OverExtraction` | Same |
| `Application.ConfrontationUndecidable` | Exits step | Exits KO | `errors:Application.ConfrontationUndecidable` | Do not duplicate if Exits already KO |
| `Application.Attribution` | `disabledReasonCode` `Attribution` | No | `problems.lifecycle.Attribution` (mapped) | Refresh should match read; fiche keeps RESULT diagnostic |
| `Application.DanglingFeedTarget` | May be missing on read (authoring vs execute) | Exits partial | `errors:Application.DanglingFeedTarget` | MutationError + Structure link |
| `Application.StageNotInCompetition` | Rare | No | `errors:Application.StageNotInCompetition` | MutationError |
| `Stage.NotReady` | Partial (`StageNotReady`) | No | `errors:Stage.NotReady` | MutationError |
| `Stage.InvalidConfiguration` | Partial | Places / Teams partial | `errors:Stage.InvalidConfiguration` | MutationError |
| `Stage.InvalidTransition` | N/A (already Ready) | No | `errors:Stage.InvalidTransition` | MutationError |
| `Application.StageNotFound` | N/A | No | `errors:Application.StageNotFound` | MutationError |
| Unknown / unmapped | — | — | `structure:lifecycle.mutation._unknown` (proposed) | Never show raw code |

---

### Start — anticipated block (`disabledReasonCode`, Ready)

| `disabledReasonCode` | Stepper (Draft only) | Target i18n | Dedup | Today |
| :------------------- | :------------------- | :------------ | :---- | :---- |
| `CompetitionClosed` | N/A | `lifecycle.disabled.CompetitionClosed` | Band | OK |
| `ConstructionFrozen` | N/A | `lifecycle.disabled.ConstructionFrozen` | Band + overview | OK |
| `InitialRoundNotPlayable` | No stepper in Ready | `lifecycle.disabled.InitialRoundNotPlayable` | Fiche paragraph + link (`operational-placement`); **not** aside Matchs | OK |
| `UnmaterializedConfrontations` | No stepper in Ready | `lifecycle.disabled.UnmaterializedConfrontations` | Fiche: tooltip on disabled Start; paragraph **suppressed** (`shouldShowPrimaryBlockMessage`); aside Matchs: **no** lifecycle paragraph — production only | OK |

---

### Start — mutation refusal (POST `/stages/{id}/start`)

| ProblemDetails `code` | Read model analogue | Target i18n | Notes |
| :-------------------- | :------------------ | :---------- | :---- |
| `Stage.NotReady` | `InitialRoundNotPlayable` (similar intent) | `errors:Stage.NotReady` | Positional KO — slots not playable (`Stage.Start`) |
| `Stage.InvalidTransition` | — | `errors:Stage.InvalidTransition` | Wrong status |
| `Application.CompetitionClosed` | `CompetitionClosed` | `errors:Application.CompetitionClosed` | If host enforces |

---

### Complete — anticipated block (`disabledReasonCode`, Running / Suspended)

| `disabledReasonCode` | Match stats | Target i18n | Dedup | Today |
| :------------------- | :---------- | :------------ | :---- | :---- |
| `OpenMatches` | Yes — `open` > 0 | `lifecycle.disabled.OpenMatches` | **Suppress band** (stats + disabled button) | **VERIFIED** |
| `CompetitionClosed` | N/A | `lifecycle.disabled.CompetitionClosed` | Band | OK |

---

### Complete — mutation refusal (POST `/stages/{id}/complete`)

| ProblemDetails `code` | `reasons` | Target i18n | Dedup |
| :-------------------- | :-------- | :---------- | :---- |
| `Application.StageCompletionBlocked` | `OpenMatches` (when present) | If `reasons` contains `OpenMatches` → same copy as anticipated `OpenMatches`; else dedicated message — **do not** dedup from stats on proximity alone | Dedup with stats **only** for open-match gate |
| `Stage.InvalidTransition` | — | `errors:Stage.InvalidTransition` | MutationError — not dedup with stats |

**GAP (VERIFIED):** `Application.StageCompletionBlocked` has **no** entry in `errors.json` today → English detail in mutation alert.

---

## Coherence addendum (arbitration — 2026-10-11)

### `StageNotReady`

The Host exposes a **single** `disabledReasonCode` (`StageNotReady`) when `DomainAllowsPrepare` fails (Swiss without settings, groups without matchday/entry, championship without matchday, etc.). The lifecycle DTO does **not** include structured sub-reasons.

| Tier | UX | When |
| :--- | :--- | :--- |
| **A — Honest generic band** | “La préparation est bloquée — complétez la structure de la phase” (no false precision) + remediation `href` when present | Default until 2a |
| **B — Existing `StageNotReady` copy** | Slightly more specific but still aggregate | Only if product accepts it as tier A |
| **C — 2a read model** | New checklist row or facts | If tier A is insufficient |

**Rejected:** suppress band while stepper stays all-green.

### Dedup reference

| Pair | Dedup justified? |
| :--- | :--------------- |
| `StructureGraphInvalid` ↔ `Regulation` step KO | **Yes** — same aggregate gate |
| `ConfrontationUndecidable` ↔ Exits KO | **Yes** |
| `OpenMatches` ↔ match stats + disabled Complete (anticipated) | **Yes** |
| Stats ↔ all POST complete errors | **No** |
| `StageCompletionBlocked` + `reasons: ["OpenMatches"]` | **Yes** with open-match copy |
| OverCapacity / SlotFeed* ↔ Exits or Regulation | **No** |

### 2c — compositionCapacity vs destination meter (ALIGNED 2026-10-13)

**Problem:** Hub `compositionCapacity` for Championship/Swiss = competition Active (`ResolvePlaces`). On Qual/Prog **destination** tiles, that roster is not « Places N of the destination phase » — misleading X/Y meter.

**Decision:** Keep hub `compositionCapacity` for the **phase fiche** (Places N = Active on root Championship per décision Places N). For **destination draft meters only**, SPA uses `resolveDestinationMeterCapacity` → `null` when `formatKind` is Championship/Swiss and `isRootComposition === false` (no meter; prefer honest silence over false 0/N).

**Code:** `structurePlaces.ts` · Qual/Prog intent editors + over-capacity warnings in dialogs · tests `structurePlaces.test.ts`, `StructurePlacesContractTests`.

### 2c (legacy) — First step label (N/A — stepper removed)

Step id `Regulation` only mattered for the removed Prepare stepper. Matchs column lifecycle does not use step labels.

### 2a — Conditional read-model extension

If, after 2b, organizers still hit **false green** steppers or unexplained `enabled: false`, add Host rows (checklist or step inputs) for: prepare gates not mapped to steps, `Attribution`, and execute-only outbound path failures — without recomputing lifecycle status from match facts.

---

## Band messaging — current implementation (VERIFIED)

`shouldShowPrimaryBlockMessage` suppresses the band paragraph when:

- Draft + `StageNotReady` or `StructureGraphInvalid`.
- Running or Suspended + `OpenMatches`.

All other disabled codes call `lifecycle.disabled.{code}` or emit the **raw code**. Mutation failures use `MutationError` → `apiErrorLabel` / English detail.

---

## Edge cases (validation checklist)

| Case | Expected status | UI expectation |
| :--- | :-------------- | :------------- |
| Ready, 0 matches | Ready | Start allowed (if round playable); stats N/A |
| Running, 0 matches played | Running | Complete allowed; “no matches” meta if total 0 |
| Draft, matches materialized | Draft | Matches step may be OK; Prepare still required |
| Dematerialize after materialize | Draft/Ready unchanged | Matches step may flip to KO |
| Competition Running, orphan Draft/Ready | Draft/Ready | `ConstructionFrozen` — this phase only, no peer in play |
| Competition Running, downstream Draft | Draft | Ready operational authoring; Prepare follows the usual gates |
| Checklist all satisfied, Prepare disabled | Draft | Must explain gate C / `StageNotReady` (GAP today) |
| Completed | Completed | **No band** (VERIFIED) |

---

## Mockups and PR gate (DECIDED)

Do **not** treat Structure lifecycle mockups as final until:

1. Lifecycle contract (§ above) is validated in Notion.  
2. This **2b matrix** is reviewed (dedup rows + generic fallbacks + checklist-only gaps).  
3. **2c** first-step label is recorded in Notion.  

Then implement copy / stepper / fallback in one focused PR (no unrelated band polish). **Order:** arbitrate 2c + 2b in Notion → PR → mockups.

---

## V2 contract — code gap audit (2026-10-12)

**Scope:** Compare Notion **Contrat cycle de phase V2** (2026-10-12) to current repository behaviour. **No implementation plan** — input for test matrix and incremental work.

**Legend:** **ALIGNED** = matches V2 today · **GAP** = change needed · **PARTIAL** = subset aligned · **N/A** = not applicable yet.

### Cross-cutting

| V2 rule | Current behaviour | Status | Primary locations |
| :------ | :---------------- | :----- | :---------------- |
| Structure mutable **Draft only** | **Incrément 1 (2026-10-12):** `EnsureStructureMutable` allows **Draft only**; `DemoteToDraftIfReady` removed. Application `StageStructureEditGuard` on structure use cases. Match **production** spine (materialize/dematerialize) uses `Stage.AddMatchday` / `AddFixture` / `AttachMatch` / `DetachMatch` in **Draft/Ready**. | **ALIGNED** | `Stage.cs`, `StageStructureEditGuard.cs` |
| Materialize **Ready only** (not Draft) | **Incrément 2 (2026-10-12):** `StageMaterializeGuard` + read assembler mirror **Ready** only. | **ALIGNED** | `StageMaterializeGuard.cs`, `MaterializeMatches.cs`, `StructureMaterializeAssembler.cs` |
| Faits sportifs **Running/Suspended only** | `StagePhaseExploitationGuard` via `RequireMatchForOperationAsync` (all match commands incl. Start/Finish). Overview match actions still match-centric (UI follow-up). | **ALIGNED** (executor) | `StagePhaseExploitationGuard.cs`, `UseCaseExecutor.Helpers.cs`, `UseCaseExecutor.Matches.cs` |
| Planification in **Ready** | **Incrément 2:** `EnsureScheduleExploitation` on `GenerateScheduleAsync` / `ApplyScheduleAsync`. | **ALIGNED** | `UseCaseExecutor.Stages.cs` |
| **Completed** strict (no planif/sportif) | **Incrément 2:** `StageExploitationClosed` on sportive + schedule guards when stage Completed. | **PARTIAL** (executor; Overview unchanged) | `StagePhaseExploitationGuard.cs` |
| `RevertToDraft` / `RevertToReady` | **Incrément 2:** domain transitions, use cases, HTTP `revert-to-draft` / `revert-to-ready`, lifecycle `RevertTransition` projection. | **ALIGNED** | `RevertToDraft.cs`, `RevertToReady.cs`, `StructureStageLifecycleAssembler.cs` |
| `RevertToReady` ≠ dematerialize | Revert preflight uses `TryMatchLifecycleReason` (same engagement as dematerialize); does not remove planned matches. | **ALIGNED** (2026-10-12 remediation) | `DematerializationCapability.cs`, `RevertToReady.cs`, `StructureStageLifecycleAssembler.ResolveCancelStartTransition` |

### Transitions

| Transition | V2 | Current | Status | Locations |
| :--------- | :--- | :------ | :----- | :-------- |
| Prepare | Draft → Ready, existing gates | Same | **ALIGNED** | `PrepareStage.cs`, `Stage.Prepare` |
| Start readiness | Per-format initial scope (Ch/G: no eligible unmaterialized; Cup: first playable round materialized; Swiss: progressive, 0 match OK) | `StageStartReadinessGuard` + `StageConfrontationMaterializationState` before `Stage.Start`; read via `TryGetDisabledReasonCode`. Cup positional still enforced in Domain. | **ALIGNED** | `StageStartReadinessGuard.cs`, `UseCaseExecutor.Stages.cs`, `StructureStageLifecycleAssembler.ResolveStartTransition` |
| Complete | All matches Finished/Cancelled | Same (`CompleteStage.Execute`) | **ALIGNED** | `CompleteStage.cs` |
| RevertToDraft | Explicit; no attached matches | **Incrément 2** — `RevertToDraft` + `Application.RevertToDraftBlocked` | **ALIGNED** | `RevertToDraft.cs`, `Stage.RevertToDraft` |
| RevertToReady | Pause; block sportive engagement (Live, Finished, Cancelled+observed Live) | `TryMatchLifecycleReason`; cancel-start projected disabled when blocked; **Suspended** included | **ALIGNED** | `RevertToReady.cs`, `StructureStageLifecycleAssembler` |

### Format exceptions (Swiss — option A)

| V2 | Current | Status | Locations |
| :--- | :------ | :----- | :-------- |
| Materialize progressive in **Running** | `GenerateNextRound` requires `StageStatus.Running` | **ALIGNED** | `GenerateNextRound.cs` |
| Start without full calendar / 0 matches | Start allowed without materialize gate for Swiss | **ALIGNED** (by absence of gate) | `Stage.Start`, `StageLifecycleTests` |
| Materialize in Draft (Ch/G/Cup) | **Read + command:** `StageMaterializeGuard` / `StructureMaterializeAssembler` — **Ready** only; Draft → `CommandEnabled` false | **ALIGNED** (2026-10-13 audit) | `StageMaterializeGuard.cs`, `StructureMaterializeAssemblerTests` |
| Materialize in Draft (legacy / bypass) | Any host path that skips the guard | **Audit** before domain change — no known bypass in product Host | — |

### Read model & SPA

| Surface | V2 direction | Shipped | Status |
| :------ | :----------- | :------ | :----- |
| Lifecycle transitions | Prepare / Start / Complete + Revert* + Suspend / Resume | Prepare, Start, Complete, Revert*, Suspend, Resume on `revertTransition` | **ALIGNED** (Suspend/Resume tests 2026-10-13) |
| UI placement | Matchs section / mise en service; **no** stepper band | `StructurePhaseMatchsLifecycleBlock` in operational Matchs column | **ALIGNED** (2026-10-12) |
| Match progress gauge | Clos / total (finished + cancelled) | `StructureMatchPhaseProgressGauge` + `lifecycle.matchProgress.*` | **ALIGNED** (2026-10-13) |
| Competition Running + phase Draft/Ready (orphan) | ConstructionFrozen on **Prepare** and **Start** | Orphan = no peer Running/Suspended/Completed | **ALIGNED** | `StructureStageLifecycleAssembler.ResolvePrepareTransition`, `IsConstructionFrozenWhileCompetitionRunning` |

### Domain vs Application boundaries (2026-10-12, DECIDED)

| Category | Role | Examples |
| :------- | :--- | :------- |
| **A — Domain invariants** | Must hold for any entry point | Invalid status transitions; structural integrity of aggregates |
| **B — Application use-case policy** | Orchestration, loaded context, cross-phase gates | `RevertToReady` engagement preflight; `CompleteStage` open matches; materialize Ready-only |
| **C — Read / HTTP** | Project actions + disabled reasons; not source of truth | `StructureStageLifecycleAssembler`, ProblemDetails codes |

**Remediation default:** keep **RevertToReady** and **Complete** engagement checks in Application (category B) with integration tests; extend Domain (category A) only when a seed or tool bypass is demonstrated.

### Gardes réutilisables (audit — no new policy type yet)

| Predicate | Already exists? | Reuse candidate for V2 |
| :-------- | :-------------- | :--------------------- |
| Match « engagé sportivement » (blocks dematerialize / RevertToReady) | Yes — `DematerializationCapability.BlocksDematerialization` / `TryMatchLifecycleReason` | **Yes** — shared preflight for `RevertToReady` |
| Stage structure locked | Domain `EnsureStructureMutable` (Running+) vs app `StructureNotMutable` (Running+) | Extend to **Ready** in both layers |
| Materialize allowed | Duplicated in materialize use cases + `StructureMaterializeAssembler` | Tighten to **Ready only** in same places |
| Start initial scope Ch/G | Eligible/determined counts in `StructureMaterializeAssembler` | **Yes** — compose Start gate from existing materialize read inputs |

### Gap prioritization (implementation order)

| Tier | What | Examples from audit | Typical test home |
| :--- | :--- | :------------------ | :---------------- |
| **P0 — Domain invariants** | Aggregate rules; status transitions | Structure locked in **Ready**; remove `DemoteToDraftIfReady`; `RevertToDraft` / `RevertToReady` | `MyClub.PlayUp.Domain.Tests` (`StageLifecycleTests`, format fixtures) |
| **P1 — Application guards** | Use-case preflight before domain | Materialize Ready-only; sportive ops require Running/Suspended; Completed blocks match mutations; Start readiness Ch/G/Cup | `MyClub.PlayUp.Application.Tests` (vertical slices per use case) |
| **P2 — Read model** | Projected transitions and disabled reasons | `RevertToDraft` / `RevertToReady` on Structure lifecycle DTO; new Start disabled codes | `StructureStageLifecycleAssemblerTests` |
| **P3 — UI** | Visibility must match API | Matchs-section CTAs; no stepper reliance; do not hide blocked ops without disabled reason | Vitest band / operational strip (later PR) |

**Incrément 1 scope (P0 + part of P1):** freeze structure in Ready, remove implicit demotion, regression tests for Swiss / Cup / `ConstructionFrozen` **unchanged** unless contract explicitly changes them.

### Still open (2026-10-13 — no domain / product change without arbitration)

| Topic | Status | Next step |
| :---- | :----- | :-------- |
| **Attribution** (`ChecklistAttribution`) | **ALIGNED** — gate on `AuthoredAwardUnreachable` only (R1–R5) ; tests `StructurePrepareAttributionTests` | Décision [Acceptée](https://app.notion.com/p/3f875fb92d108110a0a9d3fb904a3d37) (2026-10-13) |
| **2c** compositionCapacity vs Places N | **ALIGNED** — `resolveDestinationMeterCapacity` (Qual/Prog tiles); hub `compositionCapacity` unchanged on fiche | [Tâche 2c](https://app.notion.com/p/3ed75fb92d10817f9601ca0490b12430) |
| **Completed** strict on Overview lifecycle actions | **ALIGNED** for Prepare/Start (none projected); sportive match ops guarded by executor | `OverviewAssemblerTests.Assemble_completed_stage_does_not_surface_prepare_or_start_actions` |
| **Prepare checklist codes** (`Draw`, `Entries`, `Matches`, `Exits`) | Not emitted on lifecycle DTO today | Only if product reintroduces stepper/checklist surface |
| **Outbound execute-only** (e.g. `DanglingFeedTarget`) | Partially covered when topology emits graph issues; else POST + `errors.json` | Extend read only with proven parity tests |

---

## V2 verification matrix (2026-10-12)

**Purpose:** Turn Notion **Contrat cycle de phase V2** into **checkable expected behaviour** for automated tests. **Target = V2 contract**, not current code († = row known to **fail today** per § gap audit).

**Axes:** `StageStatus` × operation × `StructureFormatKind` (Championship, Groups, Cup, Swiss) where relevant.

**Code columns:**

| Kind | Wire shape | Examples |
| :--- | :--------- | :--------- |
| Domain | `Stage.*` / `Match.*` | `Stage.StructureLocked`, `Stage.InvalidTransition`, `Stage.NotReady` |
| Application | `Application.*` | `Application.StructureNotMutable`, `Application.StageCompletionBlocked` |
| Read (Structure lifecycle) | short reason on DTO | `ConstructionFrozen`, `InitialRoundNotPlayable`, `OpenMatches` |
| **PROPOSED** | not in repo yet — register before implement | See § Proposed error codes |

**Competition context:** unless noted, competition is **Draft** or **Ready** (not Completed/Archived). An **orphan** phase Draft/Ready under competition **Running** uses **`ConstructionFrozen`** on Prepare/Start. A downstream Draft phase is not frozen: operational authoring matches Ready, and heavy structure commands throw `Application.StructureNotMutable`.

---

### A — Lifecycle transitions

| From | Command | To (success) | Preconditions (V2) | Blocked — domain / app code | Read `disabledReasonCode` (anticipate) |
| :--- | :------ | :------------- | :------------------- | :-------------------------- | :------------------------------------- |
| Draft | `PrepareStage` | Ready | Existing Prepare gates pass | `Stage.NotReady`, `Stage.InvalidConfiguration`, Prepare gate `Application.*` | `StageNotReady`, `StructureGraphInvalid`, prepare-gate codes, `CompetitionClosed`, `ConstructionFrozen`† |
| Ready | `RevertToDraft` | Draft | **Zero** stage-attached matches (same attachment notion as dematerialize scope) | **PROPOSED** `Stage.RevertBlockedProductionPresent` or `Application.RevertToDraftBlocked` | **PROPOSED** `ProductionPresent` |
| Ready | `StartStage` | Running | Format Start readiness (§ H — Option A **DECIDED**; Ch/G exploitable predicate **OPEN**) | `Stage.InvalidTransition`, `Stage.NotReady` (cup positional); app `StageStartReadinessGuard` | `UnmaterializedConfrontations`, `DrawObsoleteForConsumption`, `InitialRoundNotPlayable`, `ConstructionFrozen`, `CompetitionClosed` |
| Running | `RevertToReady` | Ready | No match **sportively engaged** (Live, Finished, Cancelled+observed Live); **Scheduled/Postponed kept** | **PROPOSED** `Application.RevertToReadyBlocked` + reason `MatchLifecycleStarted` (reuse dematerialize predicate) | **PROPOSED** `MatchLifecycleStarted` |
| Suspended | `RevertToReady` | Ready | Same as Running → Ready | Same | Same |
| Running | `CompleteStage` | Completed | All matches Finished or Cancelled | `Application.StageCompletionBlocked` (`OpenMatches`) | `OpenMatches` |
| Suspended | `CompleteStage` | Completed | Same | Same | Same |
| Running | `Suspend` | Suspended | — | `Stage.InvalidTransition` | — |
| Suspended | `Resume` | Running | — | `Stage.InvalidTransition` | — |
| Completed | any lifecycle | — | — | `Stage.InvalidTransition` | `transition.code` null |

---

### B — Structure mutations (representative ops)

Applies to: add matchday/round/group, slot assign, replace Qual/Prog/Draw rules, rebuild structure, etc.

| Stage status | Expected V2 | Domain code | Application code (typical) | Notes |
| :----------- | :---------- | :---------- | :------------------------- | :---- |
| Draft | **Allow** (subject to format rules) | — | — | Status stays Draft |
| Ready | **Deny** — no silent demotion | `Stage.StructureLocked` | `Application.StructureNotMutable` | † today: often **allows** + `DemoteToDraftIfReady` |
| Running / Suspended | Deny | `Stage.StructureLocked` | `Application.StructureNotMutable` | ALIGNED |
| Completed | Deny | `Stage.StructureLocked` | `Application.StructureNotMutable` | ALIGNED (app) |

**Regression (incrément 1):** `Rename` same name / cosmetic rename in Ready → **still Ready**, no event († today: ALIGNED in `StageLifecycleTests.Rename_real_change_keeps_Ready`).

**Regression:** competition **Running**, orphan phase **Draft** — Prepare/Start read **`ConstructionFrozen`**. Heavy structure edits on any Draft phase under Running throw `Application.StructureNotMutable`. Operational authoring (Ready mirror) stays allowed on a downstream Draft phase.

---

### C — Materialize / dematerialize

| Stage | Operation | Ch / Groups | Cup | Swiss | Expected V2 | Code |
| :---- | :-------- | :---------- | :-- | :---- | :---------- | :--- |
| Draft | Materialize (batch) | Deny | Deny | Deny (no Swiss batch path) | No production in Draft | `Application.StructureNotMutable` |
| Ready | Materialize | Allow if eligible>0 | Allow if eligible | N/A — use Running | Success | — |
| Running | Materialize Ch/G/Cup | Deny | Deny | — | — | `Application.StructureNotMutable` |
| Running | `GenerateNextRound` | N/A | N/A | **Allow** (option A) | Success | — |
| Ready | Dematerialize full phase | Allow if gates pass | Allow if gates pass | N/A | Success / disabled | `Application.DematerializationBlocked`, `DematerializeDisabledReasons.*` |
| Running | Dematerialize full phase Ch/G/Cup | Deny | Deny | — | — | `StageLifecycleNotSupported` → `Application.StructureNotMutable` |
| Running | Dematerialize last Swiss round | N/A | N/A | Allow if gates pass | ALIGNED | Same dematerialize codes |

---

### D — Planification (schedule apply)

| Stage | `ApplySchedule` / placements | Expected V2 |
| :---- | :--------------------------- | :---------- |
| Draft | No matches to place | N/A or no-op scope |
| Ready | **Allow** on materialized Scheduled/Postponed targets | Success |
| Running / Suspended | **Allow** | Success (ALIGNED) |
| Completed | **Deny** | **PROPOSED** `Application.StageExploitationClosed` or `Application.StructureNotMutable` |

---

### E — Sportive match operations (application guard required)

Parent stage must be loaded (or match carries stage id) for guard. **V2:** sportive = start live, finish, running score mutations, sheet changes that imply exploitation (align with existing `MatchErrorCodes` where domain already enforces match state).

| Stage | Operation | Expected V2 | Code |
| :---- | :---------- | :---------- | :--- |
| Draft | `StartMatch` | Deny | **PROPOSED** `Application.StageExploitationNotOpen` |
| Ready | `StartMatch` | **Deny** | `Application.StageExploitationNotOpen` |
| Ready | `FinishMatch` / running score edit | Deny | Same |
| Running / Suspended | `StartMatch` (Scheduled) | Allow | — |
| Completed | **Any** sportive or planif mutation | **Deny** | **PROPOSED** `Application.StageExploitationClosed` |

Domain may still throw `Match.InvalidTransition` if invoked without app guard — tests should assert **application** rejects first for Completed/Ready.

---

### F — Read model (Structure `lifecycle.transition`)

| Stage | Projected primary `code` | `enabled: true` when |
| :---- | :----------------------- | :------------------- |
| Draft | `PrepareStage` | Prepare gates pass; not `ConstructionFrozen` / `CompetitionClosed` |
| Ready | `StartStage` | Start readiness + not frozen/closed |
| Ready | **PROPOSED** `RevertToDraftStage` | No attached matches |
| Running / Suspended | `CompleteStage` | `open == 0` |
| Running / Suspended | **PROPOSED** `RevertToReadyStage` | Revert preflight pass |
| Completed | null | — |

Secondary transitions (reverts) must not hide primary without explicit product layout (Matchs section — later P3).

---

### G — Reference scenarios (must-have tests)

#### G1 — `RevertToReady` with planned matches only

| Step | State | Action | Expected |
| :--- | :---- | :----- | :------- |
| 1 | Ready, Ch, all eligible materialized, matches **Scheduled** | `StartStage` | Running |
| 2 | Running, only Scheduled/Postponed | `RevertToReady` | **Ready**, matches **unchanged**, placements preserved |
| 3 | Ready, same matches Scheduled | `StartMatch` | **Reject** `Application.StageExploitationNotOpen` |
| 4 | Ready | `ApplySchedule` (valid targets) | **Allow** |
| 5 | Ready | `StartStage` | Running |
| 6 | Running | `StartMatch` | Live allowed |

#### G2 — `RevertToReady` blocked after engagement

| Step | State | Action | Expected |
| :--- | :---- | :----- | :------- |
| 1 | Running, one match **Live** or **Finished** | `RevertToReady` | Reject — **PROPOSED** `Application.RevertToReadyBlocked` (reason aligns with `DematerializeDisabledReasons.MatchLifecycleStarted`) |
| 2 | Running, Cancelled **with** observed Live | Same | Reject |

#### G3 — `Completed` — application blocks match mutations

| Step | State | Action | Expected |
| :--- | :---- | :----- | :------- |
| 1 | Completed, match Scheduled | `StartMatch` via executor | **Reject** `Application.StageExploitationClosed` |
| 2 | Completed | `ApplySchedule` | **Reject** same |
| 3 | Completed | `FinishMatch` | **Reject** same |
| 4 | Completed | Structural hub | Only rename (read) — ALIGNED |

#### G4 — Incrément 1 regression bundle

| Case | Assert unchanged |
| :--- | :----------------- |
| Swiss | Prepare without matchdays → Start → `GenerateNextRound` still Running-only |
| Cup | Start blocked when initial positional round not playable (`Stage.NotReady` / `InitialRoundNotPlayable`) |
| Multi-phase | Complete poules while finale Draft — still allowed (Gate B) |
| Competition Running | Orphan Draft/Ready: Prepare/Start disabled with `ConstructionFrozen`. Downstream Draft: operational authoring allowed; heavy structure denied in Application (`StageStructureEditGuard`) |

---

### H — Start readiness by format (V2)

**DECIDED (2026-10-17) — Option A:** production complète sur le périmètre **déterminé et éligible** avant `StartStage` ; matérialisation batch **Ready** only ; Cup conserve en plus `InitialRoundNotPlayable` (jouabilité R0). Poules/Championship : même complétude ; Swiss hors périmètre. **Notion:** [Décision § H — Start et production (Option A)](https://app.notion.com/p/3fc75fb92d10817f99bcc929ee77aba7). Any Start with remaining eligible production or batch materialize in `Running` requires a **separate** product decision (mutability / D2).

**DECIDED (2026-10-18) — exploitable initial situation (Ch/G):** Championship and Groups must **not** start when their format requires initial confrontations but **no exploitable initial situation** is established (second control, distinct from full materialization of eligible determined confrontations). Cup: keep existing specific guards (no global minimum materialized match count). Swiss: zero matches at Start remains allowed. **Predicate (Git, 2026-10-18):** [start-readiness-exploitable-arbitration.md](../design/structure-lifecycle/start-readiness-exploitable-arbitration.md) — read `NoExploitableInitialConfrontations`; sync narrative on Notion § H when convenient.

**Status:** table below records **observed code + read projection** aligned with Option A; row “zero eligible” reflects **product** DECIDED + **predicate** OPEN.

| Format | Start **allowed** when (code today) | Start **blocked** — read `disabledReasonCode` |
| :----- | :---------------------------------- | :-------------------------------------------- |
| **Championship / Groups** | Every **eligible** confrontation materialized (`StageStartReadinessGuard`) | `UnmaterializedConfrontations` — partial production recipes: `32c6186e` (`MaterializeMatches`) |
| **Championship / Groups** | **Zero** eligible confrontations | **DECIDED:** Start **denied** when structural prechecks pass (roster / pools ready) but **zero** round-robin confrontations can be established — read `NoExploitableInitialConfrontations` (`StageStartReadinessGuard`). Seed: Championship Ready, single active participant (`StartStageReadinessTests`). **Not** hub `determinedCount` / `matchCount` alone. Details: [start-readiness-exploitable-arbitration.md](../design/structure-lifecycle/start-readiness-exploitable-arbitration.md). |
| **Cup** | Guard passes: no unmaterialized eligible confrontations, draw not obsolete for consumption, initial round **playable** | `UnmaterializedConfrontations`, `DrawObsoleteForConsumption`, `InitialRoundNotPlayable` — IRR + placement: `10166fbb`; partial cup: `fb14feb7` (`MaterializeFromOccupiedSlots`) |
| **Swiss** | After Prepare; **0 matches OK** | No full-calendar gate; Start then GenerateNextRound in Running |

**Not reachable (document only):** “all determined confrontations materialized” **and** `InitialRoundNotPlayable` on canonical mono-round Cup — see **Piste C** (§ Fiche vs aside recipes).

---

### Proposed error codes (register before P1)

| Code | Layer | Use |
| :--- | :---- | :-- |
| `Application.StageExploitationNotOpen` | Application | Ready/Draft sportive ops |
| `Application.StageExploitationClosed` | Application | Completed planif + sportive |
| `Application.RevertToReadyBlocked` | Application | Revert when match engaged |
| `Application.RevertToDraftBlocked` | Application | Revert when production present |
| `Application.StartBlockedUnmaterialized` | Application | Legacy/alternate naming — prefer read `UnmaterializedConfrontations` + `StageStartReadinessGuard` (verified `32c6186e` / `fb14feb7`) |
| `Stage.RevertBlocked` (or split Ready/Draft) | Domain | Optional if domain owns revert |
| Read: `ProductionPresent`, `MatchLifecycleStarted` (revert) | Structure lifecycle DTO | Anticipated disable on transitions |
| Read: `UnmaterializedConfrontations`, `NoExploitableInitialConfrontations`, `DrawObsoleteForConsumption`, `InitialRoundNotPlayable` | Structure lifecycle DTO | **Shipped** on Start (`StructureStageLifecycleAssembler` + guard) |

Reuse existing **`DematerializeDisabledReasons.MatchLifecycleStarted`** as **reason detail** inside revert preflight where possible — avoid duplicate predicates.

---

### Matrix coverage checklist

- [x] § A — RevertToReady / ConstructionFrozen (Structure remediation 2026-10-12)  
- [ ] § B sample: one op per category (matchday, slot, qual rules) × {Draft, Ready, Running}  
- [ ] § C × four formats where applicable  
- [x] § G1–G2 — RevertToReady scheduled vs engaged (`RevertStageLifecycleTests`, assembler cancel-start)  
- [ ] § G3–G4 full bundle  
- [x] RevertToReady / ConstructionFrozen † rows aligned post-remediation  

---

## Notion sync

| Artifact | Role |
| :------- | :--- |
| **Notion — Lifecycle phase UI Structure** | **SoT** — V2 contract (2026-10-12) + legacy UX sections (some superseded; see page callouts) |
| **Notion — Arbitrage matrice 2b** | Superseded — lifecycle copy on **fiche**; production on aside Matchs; sync Notion Lifecycle UI page |
| **This Git appendix** | Code-verified facts + **V2 gap audit** + 2b matrix draft |

**Implementation (2026-10-13):** Lifecycle V2 — anticipated + mutation copy (`structureProblems/*`), prepare gates on read (`StructureStageLifecycleAssembler` + `StructurePrepareAttributionGate`), Materialize **Ready-only** read mirror, tests (`StructureStageLifecycleAssemblerTests`, `StructurePrepareAttributionTests`, `StructurePage` cross-surface). **2c** Places N label still **blocked** métier.

**Implementation (2026-10-17):** Fiche owns lifecycle chrome; `#operational-matchs` uses `omitLifecycle` — tests `50c4354f`; Start gate recipes `10166fbb`, `32c6186e`, `fb14feb7`; i18n remédiation IRR `4f7328ab`. **§ H product decision (Option A):** Notion [3fc75fb9](https://app.notion.com/p/3fc75fb92d10817f99bcc929ee77aba7) — no code change required.

**Documentation (2026-10-17):** **O-MAT-VIS-1** aside tile visibility (useful content) — product decision in Notion Matrice UI; this appendix § Matchs aside tile. SPA tile alignment shipped (`resolveAsideMatchsStripContent`). Formal Phase 3 browser/DevRunner recette **executed and closed** (2026-10-18) — [phase-3-recette.md](../design/structure-phase-refonte/phase-3-recette.md), [execution sheet](../design/structure-phase-refonte/phase-3-recette-manual-execution.md).

**After formal Notion validation:** add `Notion validation: YYYY-MM-DD` and list any deviations from shipped behaviour.

---

## Post-validation PR scope (Lifecycle V2 — shipped 2026-10-13; fiche/aside 2026-10-17)

- [x] Lifecycle on **fiche** (no stepper); `#operational-matchs` **omitLifecycle**; prepare gates projected on `disabledReasonCode`
- [x] `StageNotReady` honest draft copy; prepare-gate `problems.lifecycle.*`
- [x] `_unknown` keys (`problems.lifecycle` / `problems.mutation`)
- [x] `errors:Application.StageCompletionBlocked`
- [x] Tests: assembler reverts/suspend, materialize Draft, Attribution R1–R5, SPA cross-surface
- [x] **2c** compositionCapacity vs Places N — `resolveDestinationMeterCapacity` (SPA Qual/Prog)
