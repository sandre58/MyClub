# Cup structure forms (Play'Up)

Three persisted shapes coexist for a **Cup** phase. They share the same operational rules (entry-round start gate, creatable round, production gauge, placement and clear on the entry round). Product arbitration: [cup-lifecycle-start-mutability-arbitration.md](../design/structure-lifecycle/cup-lifecycle-start-mutability-arbitration.md).

## The three forms

| Form | Persistence | Typical creation |
| --- | --- | --- |
| **Without tree** | `bracketSize` / `StructureIntent.Cup(N)` — single round, slot places, no `CupShape` | `POST /api/competitions/{id}/structure` with `format: Cup` and `bracketSize` |
| **Single-round tree** | `CupShape` with `roundCount: 1` | Add phase or rebuild with first-round confrontations + one competitive round |
| **Multi-round tree** | `CupShape` with `roundCount > 1` (+ optional third place) | Add phase with confrontation count and round tiles |

**Never flatten:** an existing tree phase must not be converted to the without-tree shape. `bracketSize` stays on the without-tree form; tree phases keep `CupShape` and round/schematic columns.

## Without-tree is first-class

The without-tree form follows the same domain and application rules as a **single-round tree** of the same capacity (`N` places → `N/2` entry confrontations). Automated parity tests cover start, reads, gauges, and manual placement sync across forms (`CupEntryRoundStartParityTests`, `CupUniformReadLot4Tests`, `CupEntryRoundManualSlotMatchSyncTests`, `CupUniformParityLot6Tests`).

## « Edit structure » dialog (web)

For a Cup **without** `cupShape`, opening **Edit structure** prefills the **entry-round confrontation count**, **one round**, and **no third place** (not the default multi-round tree preset).

- When the hub exposes optional **`cupEntryRoundConfrontationCount`**, the web dialog uses that value. For legacy cups, the Host groups entry pairs (third place excluded) by `Stage.FindRoundForConfrontationKey` and takes the dominant round count; ties or an extra empty round with no bracket fixtures → **`null`**. Reordering rounds is only possible through seeds, TestKit (`ArrangeRounds`), or similar test setup — not through the product API; after a reorder, pairs without fixtures still resolve to `Rounds[0]` in the domain, so the count can be **wrong** (the web fallback is used only when the hub sends **`null`**). A durable fix would need a domain signal (for example a persisted entry round per pair).
- When it is absent or null, the web falls back to **`floor(slotCount / 2)`**, minimum **1** (`slotCount` is still **N** place count).
- Phases with extra rounds added manually (seeds / API only) keep **2** entry confrontations while `slotCount` can imply more; the hub field avoids over-counting.
- Tree cups (`cupShape` set) and non-Cup phases do not send this field; prefill behaviour for trees is unchanged.

The dialog does not re-check lifecycle status or match count for prefill.

- Saving unchanged does **not** call rebuild (dirty guard — **only** for this without-tree Cup case).
- Saving after edits issues **rebuild** and produces a **single-round tree** of the chosen size (draft, no matches). That conversion on edit is intentional.
- Phases that already have `cupShape` and no matches use **replace cup shape** instead of full rebuild when only tree parameters change.

## Hidden capability: manual extra rounds on without-tree

`POST /api/stages/{id}/rounds` (`AddStageRound`) can append rounds to a without-tree Cup in seeds and API tests. The product UI does not expose this for shaped trees (rounds come from `CupShape`). No screen calls this for without-tree Cups in normal organizer flows.

## Start read — `InitialRoundNotPlayable`

When earlier Start guards pass, Cup phases use `StageStartReadinessGuard.IsInitialRoundPlayable`: **every canonical entry-round pair** must have two **distinct** occupants on its slots (same rule for without-tree and shaped trees). A single playable fixture is not enough.

The `entryPairs.All(...)` branch is the **Start button read motif** once earlier guards have cleared. Domain `Stage.Start` / `CupEntryRoundStartRules` already enforce placement and materialization; this path is **not reachable** through normal domain Start APIs when entry-round rules apply. Domain `Stage.Start` rules are unchanged; only the lifecycle read motif is aligned.

## Related code

- Start read guard: `StageStartReadinessGuard`
- Creatable round / gauge: `CupCreatableRoundRead`, `StructureMatchProductionCapacity`
- Entry round rules: `CupEntryRoundStartRules` (Domain)
- Web skeleton prefill: `structureSkeletonForm.skeletonFromStage`