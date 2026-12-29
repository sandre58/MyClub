// -----------------------------------------------------------------------
// <copyright file="MatchResultEntry.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Matches;

/// <summary>
/// Proposed match result as entered on finish/correct routes (HTTP body shape, without a confrontation tie flag).
/// </summary>
public sealed record MatchResultEntry(
    ResultType Type,
    int HomeGoals,
    int AwayGoals,
    bool ExtraTimePlayed = false,
    int? PenaltyShootoutHomeGoals = null,
    int? PenaltyShootoutAwayGoals = null)
{
    /// <summary>
    /// Refuses, as an invalid request, an entry that no match could accept: unknown type, negative goals, a
    /// penalty shootout with one side only, or a forfeit or walk-over with an equal score.
    /// </summary>
    /// <returns>This entry.</returns>
    public MatchResultEntry EnsureWellFormed()
    {
        RequestedRuleValue.Build(() => MatchResultFromEntry.ValidateShape(this));
        return this;
    }
}
