// -----------------------------------------------------------------------
// <copyright file="SampleRegulations.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Infrastructure.Tests.Common;

internal static class SampleRegulations
{
    public static Regulation Standard() =>
        new(
            new EntryRules(minimumTeams: 2, maximumTeams: EntryRules.DefaultMaximumTeams),
            new MatchRules(
                new MatchDuration(durationPerPeriod: 45, numberOfPeriods: 2, halfTimeDuration: 15),
                new AdministrativeResultPolicy(forfeitWinnerGoals: 3, forfeitLoserGoals: 0)),
            new StandingRules(
                new PointsPolicy(winPoints: 3, drawPoints: 1, lossPoints: 0),
                [
                    RankingCriterion.Points,
                    RankingCriterion.GoalDifference,
                    RankingCriterion.GoalsFor,
                    RankingCriterion.HeadToHead
                ]));

    public static Regulation WithExtraTimeAndShootout() =>
        new(
            new EntryRules(minimumTeams: 2, maximumTeams: EntryRules.DefaultMaximumTeams),
            new MatchRules(
                new MatchDuration(durationPerPeriod: 45, numberOfPeriods: 2, halfTimeDuration: 15),
                new AdministrativeResultPolicy(forfeitWinnerGoals: 3, forfeitLoserGoals: 0),
                new ExtraTimePolicy(durationPerPeriod: 15, numberOfPeriods: 2),
                new PenaltyShootoutPolicy(initialKicksPerTeam: 5)),
            new StandingRules(
                new PointsPolicy(winPoints: 3, drawPoints: 1, lossPoints: 0),
                [
                    RankingCriterion.Points,
                    RankingCriterion.GoalDifference,
                    RankingCriterion.GoalsFor,
                    RankingCriterion.HeadToHead
                ]));
}
