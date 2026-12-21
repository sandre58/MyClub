// -----------------------------------------------------------------------
// <copyright file="BootstrapRegulation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application-default <see cref="Regulation"/> for CreateCompetition bootstrap.
/// </summary>
/// <remarks>
/// Domain requires a Regulation at <c>Competition.Create</c>. Create uses this standard football
/// amateur baseline; organizers replace it via <c>ReplaceRegulation</c> when needed.
/// Not a Domain concept and not a product Catalog template.
/// </remarks>
public static class BootstrapRegulation
{
    /// <summary>
    /// Builds the default regulation (2–256 teams, 2×45, 3/1/0 points, classic tie-breakers).
    /// </summary>
    /// <returns>A new <see cref="Regulation"/> instance.</returns>
    public static Regulation Standard() =>
        new(
            new EntryRules(2, EntryRules.DefaultMaximumTeams),
            new MatchRules(
                new MatchDuration(45, 2, 15),
                new AdministrativeResultPolicy(3, 0)),
            new StandingRules(
                new PointsPolicy(3, 1, 0),
                [
                    RankingCriterion.Points,
                    RankingCriterion.GoalDifference,
                    RankingCriterion.GoalsFor,
                    RankingCriterion.HeadToHead
                ]));
}
