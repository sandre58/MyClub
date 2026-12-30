// -----------------------------------------------------------------------
// <copyright file="CompetitionDeletionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Competitions.Events;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Competitions;

public sealed class CompetitionDeletionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Delete_in_Draft_raises_CompetitionDeleted()
    {
        var competition = Create();
        competition.ClearDomainEvents();

        competition.Delete([StageStatus.Draft, StageStatus.Ready], _clock);

        competition.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CompetitionDeleted>();
    }

    [Theory]
    [InlineData(StageStatus.Running)]
    [InlineData(StageStatus.Suspended)]
    [InlineData(StageStatus.Completed)]
    public void Delete_with_a_started_stage_is_rejected(StageStatus started)
    {
        var competition = Create();
        competition.ClearDomainEvents();

        var act = () => competition.Delete([StageStatus.Draft, started], _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(CompetitionErrorCodes.DeletionNotAllowed);
        competition.DomainEvents.Should().BeEmpty();
    }

    [Theory]
    [InlineData(CompetitionStatus.Draft, true)]
    [InlineData(CompetitionStatus.Ready, true)]
    [InlineData(CompetitionStatus.Running, false)]
    [InlineData(CompetitionStatus.Suspended, false)]
    [InlineData(CompetitionStatus.Completed, false)]
    [InlineData(CompetitionStatus.Archived, false)]
    public void CanBeDeleted_follows_the_competition_status(CompetitionStatus status, bool expected) =>
        CreateIn(status).CanBeDeleted([]).Should().Be(expected);

    private Competition Create() =>
        Competition.Create(new CompetitionName("League"), SampleRegulations.Standard(), _clock);

    private Competition CreateIn(CompetitionStatus status)
    {
        var competition = Create();
        if (status == CompetitionStatus.Draft)
        {
            return competition;
        }

        competition.AddStage(StageId.New(), _clock);
        for (var index = 0; index < competition.Regulation.EntryRules.MinimumTeams; index++)
        {
            competition.AddEntry(TeamId.New(), $"Team {index}", _clock);
        }

        competition.Prepare(_clock);
        if (status == CompetitionStatus.Ready)
        {
            return competition;
        }

        competition.Start(_clock);
        if (status == CompetitionStatus.Suspended)
        {
            competition.Suspend(_clock);
        }

        if (status is CompetitionStatus.Completed or CompetitionStatus.Archived)
        {
            competition.Complete(CompletionMode.Normal, _clock);
        }

        if (status == CompetitionStatus.Archived)
        {
            competition.Archive(_clock);
        }

        return competition;
    }
}
