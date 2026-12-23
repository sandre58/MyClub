// -----------------------------------------------------------------------
// <copyright file="OutboxScoreV1.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Infrastructure.Persistence.Outbox;

internal sealed record OutboxScoreV1(int HomeGoals, int AwayGoals)
{
    internal static OutboxScoreV1 From(Score score) => new(score.HomeGoals, score.AwayGoals);

    internal static OutboxScoreV1 From(RunningScore score) => new(score.HomeGoals, score.AwayGoals);
}

internal sealed record OutboxMatchResultV1(
    string Type,
    OutboxScoreV1 Score,
    bool ExtraTimePlayed,
    OutboxScoreV1? PenaltyShootoutScore,
    bool ConfrontationTiePenaltyShootout)
{
    internal static OutboxMatchResultV1 From(MatchResult result)
    {
        var shootout = result.PenaltyShootoutScore is { } score
            ? new OutboxScoreV1(score.HomeGoals, score.AwayGoals)
            : null;
        return new OutboxMatchResultV1(
            result.Type.ToString(),
            OutboxScoreV1.From(result.Score),
            result.ExtraTimePlayed,
            shootout,
            result.ConfrontationTiePenaltyShootout);
    }
}
