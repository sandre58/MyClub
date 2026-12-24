// -----------------------------------------------------------------------
// <copyright file="AddStageMatchday.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: add one matchday (locale Championship / Groups skeleton growth).
/// </summary>
public static class AddStageMatchday
{
    /// <summary>
    /// Adds a matchday with the next available 1-based number when <paramref name="number" /> is null.
    /// </summary>
    public static Matchday Execute(Stage stage, Competition competition, int? number, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(clock);

        StageStructureEditGuard.EnsureEditable(stage, competition);

        var resolved = number ?? (stage.Matchdays.Count == 0
            ? 1
            : stage.Matchdays.Max(matchday => matchday.Number) + 1);
        return RequestedRuleValue.Build(
            () => stage.AddMatchday(resolved, clock),
            StageErrorCodes.MatchdayInvalid);
    }
}
