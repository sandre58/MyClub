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

## Phases without a team count

The column is added by the migration and is not backfilled. A Swiss phase that has a round count and no team count, whether it predates the column or went through Down then Up, has no cases. A structure rebuild sets the team count, but it is refused when the competition is Running, Suspended, Completed or Archived, or when the phase has attached matches. Such a phase has no in-product remedy.

Read-only check for such phases:

```sql
select id from stages where swiss_round_count is not null and swiss_team_count is null;
```
