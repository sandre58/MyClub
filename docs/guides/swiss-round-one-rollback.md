# Swiss round 1 — rollback

This note covers the `swiss_team_count` migration (`AddSwissTeamCount`). It does not change how a round is created. `GenerateNextRound` still creates round 1 the way it does on `main`.

## Order

1. Run the migration **Down** with the binary that contains `AddSwissTeamCount` (this branch, or a later build that still carries that migration).
2. Redeploy `main`.

`main` is not able to read a database that still has this migration applied. Do not point `main` at a migrated database without running Down first.

Local command, from the repository root, with the Host startup project so the connection string resolves:

```bash
dotnet ef database update 20261130181000_SlotsPerRoundEntryUnique \
  --project src/PlayUp/MyClub.PlayUp.Infrastructure \
  --startup-project src/PlayUp/MyClub.PlayUp.Host
```

That is the migration immediately before `AddSwissTeamCount`. Apply it with the binary that contains the Down, then start the `main` Host.

## What Down removes

Down drops `stages.swiss_team_count`, then, for every stage that still has `swiss_round_count`:

- slots
- bracket pairs
- direct assignments
- draws
- the bracket-pair key on that stage's fixtures

Cup and Groups rows are left as they are. Swiss bye history, matches, and matchdays stay.

Draw rows with kind `2` are deleted by Up. Down does not put them back. That kind is not part of `main`; those rows only appear on databases written by an unmerged branch.

## What this branch loses

On this branch alone, Down does not drop anything an organizer typed in. Team count, cases, and pairs are filled again from the phases that already exist (round-1 matches, or the same place count as today when round 1 does not exist yet). Placements and draws created after the later switch to case-based round 1 are not kept. That later switch is not in this branch.

## When the fill runs

The column is added by the migration. The fill runs in the Host process after the application is built and before it listens. If the fill throws, the process exits and does not accept traffic. EF Core design-time commands skip the fill; they only change the schema.

A phase whose team count cannot be stored (no occupying entries, or a count below 2) stays without `swiss_team_count`. Qualification paths are counted in the log and are not written onto cases.

## Read-only inventory

The same pass also counts data it does not rewrite. A non-root Swiss phase that still has no team count stays without cases: the pass does not invent N when it cannot read one. The log field `nonRootWithoutTeamCount` is that remainder.

The pass also reports, without writing:

- `directAssignmentsWithoutOccupant` — a direct assignment whose case has no occupant. That case is empty for start.
- `runningCompositionSlotGaps` — a Swiss phase already in progress whose composition does not match the occupants of its cases (including a composition of N + 1).
- `swissSlotPaths` — qualification or progression paths that already target a Swiss case.
- `orphanCupSlotPaths` — paths that target a Cup case which does not exist.
- `progressionRelations` — progression paths whose destination is a Swiss phase, including paths that do not name a case.

These counts are the inventory to read before a deployment. The pass does not clear assignments, rewrite composition, or move paths. `runningCompositionSlotGaps` includes a root Swiss phase: the count is the data gap, including a phase whose start still allows a composition larger than its cases.

A phase that already stores a team count keeps that count. When the count computed from the phase differs from the stored one, the pass does not install a new count and does not abort. Installing would throw, and the inventory would not be written.
