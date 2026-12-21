// -----------------------------------------------------------------------
// <copyright file="CompetitionTeamLimitsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Competitions;

public sealed class CompetitionTeamLimitsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 6, 10, 0, 0, TimeSpan.Zero));

    private static Regulation CreateRegulation(int minimumTeams, int maximumTeams) =>
        new(
            new EntryRules(minimumTeams, maximumTeams),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);

    [Fact]
    public void AddEntry_allows_entries_up_to_maximum_teams()
    {
        var competition = CreateCompetition(maximumTeams: 2);

        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        competition.Entries.Should().HaveCount(2);
    }

    [Fact]
    public void AddEntry_refuses_entry_beyond_maximum_teams()
    {
        var competition = CreateCompetition(maximumTeams: 2);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var act = () => competition.AddEntry(TeamId.New(), "C", _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(CompetitionErrorCodes.EntryCapacityExceeded);
        competition.Entries.Should().HaveCount(2);
    }

    [Fact]
    public void AddEntry_when_Running_and_at_capacity_refuses_with_InvalidTransition()
    {
        var competition = CreateCompetition(maximumTeams: 2);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);
        competition.AddStage(StageId.New(), _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);

        var act = () => competition.AddEntry(TeamId.New(), "C", _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(CompetitionErrorCodes.InvalidTransition);
        competition.Entries.Should().HaveCount(2);
    }

    [Fact]
    public void AddEntry_refuses_entry_beyond_maximum_teams_with_explicit_entry_id()
    {
        var competition = CreateCompetition(maximumTeams: 1);
        competition.AddEntry(TeamId.New(), "A", _clock);

        var act = () => competition.AddEntry(TeamId.New(), "B", EntryId.New(), _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(CompetitionErrorCodes.EntryCapacityExceeded);
        competition.Entries.Should().HaveCount(1);
    }

    [Fact]
    public void ReplaceRegulation_allows_maximum_equal_to_occupying_entries()
    {
        var competition = CreateCompetition(maximumTeams: EntryRules.DefaultMaximumTeams);
        AddEntries(competition, 3);

        competition.ReplaceRegulation(CreateRegulation(2, 3), _clock);

        competition.Regulation.EntryRules.MaximumTeams.Should().Be(3);
    }

    [Fact]
    public void ReplaceRegulation_refuses_maximum_below_occupying_entries()
    {
        var competition = CreateCompetition(maximumTeams: EntryRules.DefaultMaximumTeams);
        AddEntries(competition, 3);

        var act = () => competition.ReplaceRegulation(CreateRegulation(2, 2), _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(CompetitionErrorCodes.EntryMaxBelowOccupying);
        competition.Regulation.EntryRules.MaximumTeams.Should().Be(EntryRules.DefaultMaximumTeams);
    }

    private Competition CreateCompetition(int maximumTeams) =>
        Competition.Create(
            new CompetitionName("League"),
            CreateRegulation(1, maximumTeams),
            _clock);

    [Fact]
    public void Prepare_refuses_fewer_active_entries_than_minimum_teams()
    {
        var competition = Competition.Create(new CompetitionName("League"), CreateRegulation(4, 16), _clock);
        AddEntries(competition, 1);
        competition.AddStage(StageId.New(), _clock);

        var act = () => competition.Prepare(_clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(CompetitionErrorCodes.EntryMinimumNotReached);
        competition.Status.Should().Be(CompetitionStatus.Draft);
    }

    [Fact]
    public void Prepare_accepts_exactly_minimum_teams()
    {
        var competition = Competition.Create(new CompetitionName("League"), CreateRegulation(4, 16), _clock);
        AddEntries(competition, 4);
        competition.AddStage(StageId.New(), _clock);

        competition.Prepare(_clock);

        competition.Status.Should().Be(CompetitionStatus.Ready);
    }

    private void AddEntries(Competition competition, int count)
    {
        for (var i = 0; i < count; i++)
        {
            competition.AddEntry(TeamId.New(), $"Team {i}", _clock);
        }
    }
}
