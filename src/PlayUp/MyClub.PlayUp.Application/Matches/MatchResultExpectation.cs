// -----------------------------------------------------------------------
// <copyright file="MatchResultExpectation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Matches;

/// <summary>
/// The result and teams a correction is based on. Values are only compared, never turned into a
/// <see cref="MatchResult"/>, so that any stored result can be named.
/// </summary>
/// <param name="Type">How the result was obtained.</param>
/// <param name="HomeGoals">Play goals for home.</param>
/// <param name="AwayGoals">Play goals for away.</param>
/// <param name="ExtraTimePlayed">Whether extra time was played.</param>
/// <param name="ShootoutHomeGoals">Shootout home kicks, when there was a shootout.</param>
/// <param name="ShootoutAwayGoals">Shootout away kicks, when there was a shootout.</param>
/// <param name="HomeEntryId">Home team entry.</param>
/// <param name="AwayEntryId">Away team entry.</param>
public sealed record MatchResultExpectation(
    ResultType Type,
    int HomeGoals,
    int AwayGoals,
    bool ExtraTimePlayed,
    int? ShootoutHomeGoals,
    int? ShootoutAwayGoals,
    Guid HomeEntryId,
    Guid AwayEntryId)
{
    /// <summary>
    /// Refuses a correction of a finished match that no longer is what the caller saw.
    /// Callers check it under the competition lock.
    /// </summary>
    internal void Ensure(Match match)
    {
        // A match without a result keeps the Domain refusal.
        if (match.Status != MatchStatus.Finished || match.Result is not { } result)
        {
            return;
        }

        if (result.Type == Type
            && result.Score.HomeGoals == HomeGoals
            && result.Score.AwayGoals == AwayGoals
            && result.ExtraTimePlayed == ExtraTimePlayed
            && result.PenaltyShootoutScore?.HomeGoals == ShootoutHomeGoals
            && result.PenaltyShootoutScore?.AwayGoals == ShootoutAwayGoals
            && match.HomeEntryId?.Value == HomeEntryId
            && match.AwayEntryId?.Value == AwayEntryId)
        {
            return;
        }

        throw new ApplicationFailureException(
            "The match result has changed since it was read.",
            ApplicationErrorCodes.MatchResultChanged);
    }
}
