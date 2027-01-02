// -----------------------------------------------------------------------
// <copyright file="ContentVersionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;

using MyClub.PlayUp.Domain.Rules;

using Xunit;

namespace MyClub.PlayUp.Application.Tests;

public sealed class ContentVersionTests
{
    [Fact]
    public void Equal_regulations_have_the_same_version() =>
        ContentVersion.Of(Regulation(allowedTypes: [DisciplinaryType.Yellow, DisciplinaryType.Red]))
            .Should().Be(ContentVersion.Of(Regulation(allowedTypes: [DisciplinaryType.Red, DisciplinaryType.Yellow])));

    [Fact]
    public void Every_part_of_the_regulation_changes_the_version()
    {
        Regulation[] regulations =
        [
            Regulation(),
            Regulation(minimumTeams: 3),
            Regulation(maximumTeams: 17),
            Regulation(durationPerPeriod: 40),
            Regulation(forfeitWinnerGoals: 5),
            Regulation(extraTime: new ExtraTimePolicy(15, 2)),
            Regulation(shootout: new PenaltyShootoutPolicy(5)),
            Regulation(winPoints: 4),
            Regulation(criteria: [RankingCriterion.Points]),
            Regulation(headToHead: HeadToHeadMode.Recursive),
            Regulation(allowedTypes: [DisciplinaryType.Yellow])
        ];

        regulations.Select(ContentVersion.Of).Should().OnlyHaveUniqueItems();
    }

    private static Regulation Regulation(
        int minimumTeams = 2,
        int maximumTeams = 16,
        int durationPerPeriod = 45,
        int forfeitWinnerGoals = 3,
        ExtraTimePolicy? extraTime = null,
        PenaltyShootoutPolicy? shootout = null,
        int winPoints = 3,
        RankingCriterion[]? criteria = null,
        HeadToHeadMode headToHead = HeadToHeadMode.SinglePass,
        DisciplinaryType[]? allowedTypes = null) =>
        new(
            new EntryRules(minimumTeams, maximumTeams),
            new MatchRules(
                new MatchDuration(durationPerPeriod, 2, 15),
                new AdministrativeResultPolicy(forfeitWinnerGoals, 0),
                extraTime,
                shootout),
            new StandingRules(
                new PointsPolicy(winPoints, 1, 0),
                criteria ?? [RankingCriterion.Points, RankingCriterion.GoalDifference],
                headToHead),
            new DisciplinaryRules(allowedTypes ?? []));
}
