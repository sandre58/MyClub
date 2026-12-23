// -----------------------------------------------------------------------
// <copyright file="StagePenaltyTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Stages.Events;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class StagePenaltyTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 12, 12, 0, 0, TimeSpan.Zero));
    private readonly CompetitionId _competitionId = CompetitionId.New();

    [Fact]
    public void AddPenalty_appends_to_collection_and_raises_rich_event()
    {
        var stage = CreateStage();
        var penalties = new StageStandingPenalties(stage.Id);
        var entry = EntryId.New();
        penalties.ClearDomainEvents();

        var penalty = penalties.AddPenalty(stage.Capabilities, entry, 3, _clock, "  Misconduct  ");

        penalty.EntryId.Should().Be(entry);
        penalty.PointsDeducted.Should().Be(3);
        penalty.Reason.Should().Be("Misconduct");
        penalties.Penalties.Should().ContainSingle().Which.Should().BeSameAs(penalty);
        var added = penalties.DomainEvents.Should().ContainSingle(e => e is StagePenaltyAdded)
            .Which.Should().BeOfType<StagePenaltyAdded>().Subject;
        added.StageId.Should().Be(stage.Id);
        added.PenaltyId.Should().Be(penalty.Id);
        added.EntryId.Should().Be(entry);
        added.PointsDeducted.Should().Be(3);
        added.Reason.Should().Be("Misconduct");
    }

    [Fact]
    public void AddPenalty_trims_empty_reason_to_null()
    {
        var stage = CreateStage();
        var penalties = new StageStandingPenalties(stage.Id);

        var penalty = penalties.AddPenalty(stage.Capabilities, EntryId.New(), 1, _clock, "   ");

        penalty.Reason.Should().BeNull();
    }

    [Fact]
    public void AddPenalty_rejects_non_positive_points()
    {
        var stage = CreateStage();
        var penalties = new StageStandingPenalties(stage.Id);

        var act = () => penalties.AddPenalty(stage.Capabilities, EntryId.New(), 0, _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.PenaltyInvalid);
        penalties.Penalties.Should().BeEmpty();
    }

    [Fact]
    public void RemovePenalty_deletes_from_collection_and_raises_rich_event()
    {
        var stage = CreateStage();
        var penalties = new StageStandingPenalties(stage.Id);
        var entry = EntryId.New();
        var penalty = penalties.AddPenalty(stage.Capabilities, entry, 2, _clock, "X");
        penalties.ClearDomainEvents();

        penalties.RemovePenalty(stage.Capabilities, penalty.Id, _clock);

        penalties.Penalties.Should().BeEmpty();
        penalties.FindPenalty(penalty.Id).Should().BeNull();
        var removed = penalties.DomainEvents.Should().ContainSingle(e => e is StagePenaltyRemoved)
            .Which.Should().BeOfType<StagePenaltyRemoved>().Subject;
        removed.StageId.Should().Be(stage.Id);
        removed.PenaltyId.Should().Be(penalty.Id);
        removed.EntryId.Should().Be(entry);
        removed.PointsDeducted.Should().Be(2);
    }

    [Fact]
    public void RemovePenalty_rejects_unknown_id()
    {
        var stage = CreateStage();
        var penalties = new StageStandingPenalties(stage.Id);

        var act = () => penalties.RemovePenalty(stage.Capabilities, PenaltyId.New(), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.PenaltyNotFound);
    }

    [Fact]
    public void AddPenalty_allowed_while_running_or_suspended()
    {
        var stage = CreateStage();
        var penalties = new StageStandingPenalties(stage.Id);
        stage.AddRound("R1", _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var running = penalties.AddPenalty(stage.Capabilities, EntryId.New(), 1, _clock);
        penalties.Penalties.Should().Contain(running);

        stage.Suspend(_clock);
        var suspended = penalties.AddPenalty(stage.Capabilities, EntryId.New(), 2, _clock);
        penalties.Penalties.Should().Contain(suspended);
    }

    [Fact]
    public void AddPenalty_and_RemovePenalty_reject_when_completed()
    {
        var stage = CreateStage();
        var penalties = new StageStandingPenalties(stage.Id);
        stage.AddRound("R1", _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        var penalty = penalties.AddPenalty(stage.Capabilities, EntryId.New(), 1, _clock);
        stage.Complete(_clock);

        var add = () => penalties.AddPenalty(stage.Capabilities, EntryId.New(), 1, _clock);
        var remove = () => penalties.RemovePenalty(stage.Capabilities, penalty.Id, _clock);

        add.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.PenaltiesLocked);
        remove.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.PenaltiesLocked);
        penalties.Penalties.Should().ContainSingle();
    }

    private Stage CreateStage() =>
        Stage.Create(_competitionId, new StageName("League"), SampleRegulations.Standard(), _clock);
}
