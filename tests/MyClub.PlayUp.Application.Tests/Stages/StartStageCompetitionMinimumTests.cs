// -----------------------------------------------------------------------
// <copyright file="StartStageCompetitionMinimumTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class StartStageCompetitionMinimumTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 9, 0, 0, TimeSpan.Zero));

    private static void ConfigureFormat(TestCompetition situation, string format, int teamCount)
    {
        var intent = format switch
        {
            "Championship" => StructureIntent.Championship(),
            "Groups" => StructureIntent.Groups(2, 2),
            "Cup" => StructureIntent.Cup(Math.Max(2, teamCount)),
            "Swiss" => StructureIntent.Swiss(3, Math.Max(2, teamCount)),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown format.")
        };
        situation.WithStructure(intent);
    }

    [Theory]
    [InlineData("Championship")]
    [InlineData("Groups")]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Start_blocked_when_competition_is_Draft_and_below_minimum(string format)
    {
        var situation = CreateReadyStageBelowMinimum(format);
        var stage = situation.RequirePrimaryStage();

        situation.Competition.Status.Should().Be(CompetitionStatus.Draft);
        stage.Status.Should().Be(StageStatus.Ready);

        StageStartReadinessGuard.TryGetDisabledReasonCode(
                stage,
                stage.DrawsOf(),
                situation.Competition,
                [],
                situation.Stages,
                new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .Be(StageStartReadinessGuard.DisabledCompetitionBelowMinimumTeams);

        var act = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            situation.Competition,
            [],
            situation.Stages,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedCompetitionBelowMinimumTeams);

        var view = StructureViewAssembler.Assemble(
            situation.Competition,
            situation.Stages,
            situation.DrawsByStage,
            new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single();
        hub.Lifecycle!.Transition.Enabled.Should().BeFalse();
        hub.Lifecycle.Transition.DisabledReasonCode.Should()
            .Be(StructureStageLifecycleAssembler.DisabledCompetitionBelowMinimumTeams);
        hub.Lifecycle.Transition.Remediation.Should().NotBeNull();
        hub.Lifecycle.Transition.Remediation!.Href.Should().Contain("focus=rail-entries");

        var overview = OverviewAssembler.Assemble(
            situation.Competition,
            situation.Stages,
            situation.DrawsByStage,
            new Dictionary<StageId, IReadOnlyList<Match>>(),
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());
        overview.AvailableActions.Should().NotContain(action => action.Code == OverviewAssembler.ActionStartStage);
    }

    [Theory]
    [InlineData("Championship")]
    [InlineData("Groups")]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Start_unchanged_when_competition_meets_minimum(string format)
    {
        var situation = CreateStartableStageAtMinimum(format);
        var stage = situation.RequirePrimaryStage();
        var summaries = StageStartReadinessGuard.ToSummaryRows(
            situation.Matches.Where(match => match.StageId.Equals(stage.Id)).ToArray());

        var act = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            situation.Competition,
            summaries,
            situation.Stages,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().NotThrow();
        StageStartReadinessGuard.TryGetDisabledReasonCode(
                stage,
                stage.DrawsOf(),
                situation.Competition,
                summaries,
                situation.Stages,
                new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .BeNull();
    }

    [Fact]
    public void Start_accepted_when_competition_is_Running_after_withdrawals_below_minimum()
    {
        var situation = TestCompetition.Create("Running below min", _clock)
            .WithTeams("A", "B")
            .WithStructure(StructureIntent.Championship())
            .PreparePrimaryStage();
        var stage = situation.RequirePrimaryStage();
        var materialized = MaterializeMatches.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            _clock,
            situation.Stages);
        foreach (var match in materialized.CreatedMatches)
        {
            situation.TrackMatch(match);
        }

        situation.PrepareCompetition().StartCompetition();
        WithdrawEntry.Execute(
            situation.Competition,
            situation.Competition.Entries[0].Id,
            situation.Stages,
            situation.Matches,
            _clock);

        situation.Competition.Status.Should().Be(CompetitionStatus.Running);
        situation.Competition.Entries.Count(entry => entry.Status == EntryStatus.Active).Should().Be(1);

        var summaries = StageStartReadinessGuard.ToSummaryRows(materialized.CreatedMatches);
        var act = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            situation.Competition,
            summaries,
            situation.Stages,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().NotThrow();
        StageStartReadinessGuard.TryGetDisabledReasonCode(
                stage,
                stage.DrawsOf(),
                situation.Competition,
                summaries,
                situation.Stages,
                new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .BeNull();
    }

    private TestCompetition CreateReadyStageBelowMinimum(string format)
    {
        var situation = TestCompetition.Create($"Below min {format}", _clock).WithTeams("A");
        ConfigureFormat(situation, format, teamCount: 1);
        situation.PreparePrimaryStage();
        return situation;
    }

    private TestCompetition CreateStartableStageAtMinimum(string format)
    {
        var teamCount = format is "Groups" or "Swiss" ? 4 : 2;
        var situation = TestCompetition.Create($"At min {format}", _clock).WithTeams(teamCount);
        ConfigureFormat(situation, format, teamCount);
        var stage = situation.RequirePrimaryStage();
        if (format == "Groups")
        {
            var entries = situation.Competition.Entries.OrderBy(entry => entry.Id.Value).ToArray();
            stage.AssignEntryToGroup(stage.Groups[0].Id, entries[0].Id);
            stage.AssignEntryToGroup(stage.Groups[0].Id, entries[1].Id);
            stage.AssignEntryToGroup(stage.Groups[1].Id, entries[2].Id);
            stage.AssignEntryToGroup(stage.Groups[1].Id, entries[3].Id);
        }

        if (format == "Cup")
        {
            var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
            stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Unverified());
            stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.Unverified());
        }

        situation.PreparePrimaryStage();
        MaterializeForStart(situation, format);
        return situation;
    }

    private void MaterializeForStart(TestCompetition situation, string format)
    {
        var stage = situation.RequirePrimaryStage();
        if (format == "Championship" || format == "Groups")
        {
            var materialized = MaterializeMatches.Execute(
                situation.Competition,
                stage,
                stage.DrawsOf(),
                [],
                _clock,
                situation.Stages);
            foreach (var match in materialized.CreatedMatches)
            {
                situation.TrackMatch(match);
            }

            return;
        }

        if (format == "Cup")
        {
            var materialized = MaterializeCupFromOccupiedSlots.Execute(
                situation.Competition,
                stage,
                stage.DrawsOf(),
                [],
                [],
                _clock,
                situation.Stages,
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true);
            foreach (var match in materialized.CreatedMatches)
            {
                situation.TrackMatch(match);
            }

            return;
        }

        SwissCaseRoundOne.PlaceComposition(stage, situation.Stages, _clock);
        var swiss = SwissCaseRoundOne.Materialize(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            _clock,
            situation.Stages);
        foreach (var match in swiss)
        {
            situation.TrackMatch(match);
        }
    }
}
