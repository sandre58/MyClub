// -----------------------------------------------------------------------
// <copyright file="GroupCapacityTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class GroupCapacityTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
    private readonly CompetitionId _competitionId = CompetitionId.New();

    [Fact]
    public void AddGroup_with_explicit_capacity_stores_that_capacity()
    {
        var stage = Stage.Create(_competitionId, new StageName("Poules"), SampleRegulations.Standard(), _clock);

        var group = stage.AddGroup("A", 3, _clock);

        group.Capacity.Should().Be(3);
        stage.UniformGroupCapacity.Should().Be(3);
        stage.TotalGroupCapacity.Should().Be(3);
    }

    [Fact]
    public void AddGroup_without_capacity_reuses_the_uniform_capacity()
    {
        var stage = Stage.Create(_competitionId, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        stage.AddGroup("A", 5, _clock);

        var second = stage.AddGroup("B", _clock);

        second.Capacity.Should().Be(5);
        stage.UniformGroupCapacity.Should().Be(5);
    }

    [Fact]
    public void AddGroup_without_capacity_throws_when_capacities_already_differ()
    {
        var stage = Stage.Create(_competitionId, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        stage.AddGroup("A", 4, _clock);
        stage.AddGroup("B", 3, _clock);

        var act = () => stage.AddGroup("C", _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.GroupCapacityRequired);
        stage.UniformGroupCapacity.Should().BeNull();
        stage.TotalGroupCapacity.Should().Be(7);
    }

    [Fact]
    public void AssignEntryToGroup_uses_each_group_capacity()
    {
        var stage = HeterogeneousStage();
        var small = stage.Groups[1];
        stage.AssignEntryToGroup(small.Id, EntryId.New());
        stage.AssignEntryToGroup(small.Id, EntryId.New());
        stage.AssignEntryToGroup(small.Id, EntryId.New());

        var act = () => stage.AssignEntryToGroup(small.Id, EntryId.New());

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.GroupFull);
        stage.Groups[0].Capacity.Should().Be(4);
        small.EntryIds.Should().HaveCount(3);
    }

    [Fact]
    public void SetGroupCapacity_rejects_below_minimum()
    {
        var stage = HeterogeneousStage();

        var act = () => stage.SetGroupCapacity(stage.Groups[0].Id, 1, pendingInboundFeeds: 0);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.InvalidConfiguration);
    }

    [Fact]
    public void SetGroupCapacity_rejects_below_occupied_seats()
    {
        var stage = HeterogeneousStage();
        var group = stage.Groups[0];
        stage.AssignEntryToGroup(group.Id, EntryId.New());
        stage.AssignEntryToGroup(group.Id, EntryId.New());
        stage.AssignEntryToGroup(group.Id, EntryId.New());

        var act = () => stage.SetGroupCapacity(group.Id, 2, pendingInboundFeeds: 0);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.GroupCapacityBelowAssignedEntries);
        group.Capacity.Should().Be(4);
    }

    [Fact]
    public void SetGroupCapacity_rejects_below_occupied_plus_pending_feeds()
    {
        var stage = HeterogeneousStage();
        var group = stage.Groups[0];
        stage.AssignEntryToGroup(group.Id, EntryId.New());
        stage.AssignEntryToGroup(group.Id, EntryId.New());

        var act = () => stage.SetGroupCapacity(group.Id, 3, pendingInboundFeeds: 2);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.GroupCapacityBelowReservedSeats);
    }

    [Fact]
    public void SetGroupCapacity_rejects_when_the_group_already_has_a_match()
    {
        var (stage, groupId, snapshots) = StageWithAttachedGroupMatch();

        var act = () => stage.SetGroupCapacity(groupId, 5, pendingInboundFeeds: 0, snapshots);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.GroupCapacityLockedByGroupMatches);
    }

    [Fact]
    public void SetGroupCapacity_rejects_when_an_applied_draw_exists()
    {
        var stage = HeterogeneousStage();

        var act = () => stage.SetGroupCapacity(
            stage.Groups[0].Id,
            5,
            pendingInboundFeeds: 0,
            appliedDrawExists: true);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.GroupCapacityLockedByAppliedDraw);
    }

    [Fact]
    public void SetGroupCapacity_succeeds_in_ready_before_matches()
    {
        var stage = HeterogeneousStage();
        stage.AddMatchday(1, _clock);
        stage.Prepare(_clock);

        stage.SetGroupCapacity(stage.Groups[1].Id, 5, pendingInboundFeeds: 0);

        stage.Status.Should().Be(StageStatus.Ready);
        stage.Groups[1].Capacity.Should().Be(5);
        stage.TotalGroupCapacity.Should().Be(9);
    }

    private Stage HeterogeneousStage()
    {
        var stage = Stage.Create(_competitionId, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        stage.AddGroup("A", 4, _clock);
        stage.AddGroup("B", 3, _clock);
        return stage;
    }

    private (Stage Stage, GroupId GroupId, IReadOnlyList<MatchParticipantSnapshot> Snapshots)
        StageWithAttachedGroupMatch()
    {
        var stage = Stage.Create(_competitionId, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        var group = stage.AddGroup("A", 2, _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var home = EntryId.New();
        var away = EntryId.New();
        stage.AssignEntryToGroup(group.Id, home);
        stage.AssignEntryToGroup(group.Id, away);
        var fixture = stage.AddFixture(matchday.Id, _clock);
        var match = Match.Create(_competitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        return (stage, group.Id, [new MatchParticipantSnapshot(match.Id, home, away)]);
    }
}
