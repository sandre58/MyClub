// -----------------------------------------------------------------------
// <copyright file="QualificationGroupCapacityGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Rules;

/// <summary>
/// The last rank a group layout can produce is accepted; the next one is refused.
/// </summary>
public sealed class QualificationGroupCapacityGuardTests
{
    private static readonly GroupId A = GroupId.New();
    private static readonly GroupId B = GroupId.New();
    private static readonly GroupId C = GroupId.New();
    private static readonly (GroupId Id, int Capacity)[] Groups = [(A, 4), (B, 4), (C, 3)];

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void Single_group_intent_stops_at_the_group_capacity(int rank, bool accepted) =>
        AssertEnsure(Intent(QualificationIntentSourceKind.SingleGroup, rank, groupId: A), accepted);

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Each_group_intent_stops_at_the_smallest_group_capacity(int rank, bool accepted) =>
        AssertEnsure(Intent(QualificationIntentSourceKind.EachGroup, rank), accepted);

    [Theory]
    [InlineData(3, 3, true)]
    [InlineData(4, 2, true)]
    [InlineData(4, 3, false)]
    [InlineData(5, 1, false)]
    public void Across_groups_intent_stops_at_the_groups_that_reach_the_position(
        int position,
        int rank,
        bool accepted) =>
        AssertEnsure(Intent(QualificationIntentSourceKind.AcrossGroups, rank, acrossGroupsPosition: position), accepted);

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void Group_path_stops_at_the_group_capacity(int rank, bool accepted)
    {
        var rules = new QualificationRules(
        [
            new QualificationPath(
                1,
                QualificationSource.FromGroup(A),
                new QualificationSelection(SelectionMode.Position, rank),
                PathDestination.ForPopulation(StageId.New()))
        ]);

        AssertEnsure(rules, accepted);
    }

    private static QualificationRules Intent(
        QualificationIntentSourceKind kind,
        int rank,
        GroupId? groupId = null,
        int? acrossGroupsPosition = null) =>
        QualificationRules.FromIntents(
            [new QualificationIntent(IntentId.New(), 1, kind, rank, rank, StageId.New(), groupId, acrossGroupsPosition)],
            [A, B, C]);

    private static void AssertEnsure(QualificationRules rules, bool accepted)
    {
        var act = () => QualificationGroupCapacityGuard.Ensure(Groups, rules);

        if (accepted)
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<DomainException>()
                .Which.Code.Should().Be(RulesErrorCodes.QualificationGroupCapacityInvalid);
        }
    }
}
