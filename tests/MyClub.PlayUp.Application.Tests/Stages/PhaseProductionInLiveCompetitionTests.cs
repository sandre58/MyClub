// -----------------------------------------------------------------------
// <copyright file="PhaseProductionInLiveCompetitionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Championship and Groups matches of a Ready phase while the competition is Running or Suspended.
/// </summary>
public sealed class PhaseProductionInLiveCompetitionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero));

    private static OverviewViewDto Overview(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match>? matches = null) =>
        OverviewAssembler.Assemble(
            competition,
            stages,
            stages.DrawsByStage(),
            stages.ToDictionary(
                stage => stage.Id,
                stage => StageStartReadinessGuard.ToSummaryRows(
                    [.. (matches ?? []).Where(match => match.StageId.Equals(stage.Id))])),
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());

    private static string? DisabledStartReason(Competition competition, Stage stage, IReadOnlyList<Match> matches) =>
        StageStartReadinessGuard.TryGetDisabledReasonCode(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(matches),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

    private static void EnsureReadyToStart(Competition competition, Stage stage, IReadOnlyList<Match> matches) =>
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(matches),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

    [Theory]
    [InlineData(StructureFormatKind.Championship)]
    [InlineData(StructureFormatKind.Groups)]
    public void Running_competition_refuses_start_until_the_matches_are_generated(StructureFormatKind format)
    {
        var (competition, stage) = CreateReadyPhase(format);
        GoLive(competition, CompetitionStatus.Running);

        DisabledStartReason(competition, stage, [])
            .Should().Be(StageStartReadinessGuard.DisabledUnmaterializedConfrontations);
        var start = () => EnsureReadyToStart(competition, stage, []);
        start.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedUnmaterialized);

        var created = Materialize(competition, stage).CreatedMatches;

        created.Should().NotBeEmpty();
        DisabledStartReason(competition, stage, created).Should().BeNull();
    }

    [Theory]
    [InlineData(StructureFormatKind.Championship)]
    [InlineData(StructureFormatKind.Groups)]
    public void Suspended_competition_refuses_generation_and_start_of_an_empty_phase(StructureFormatKind format)
    {
        var (competition, stage) = CreateReadyPhase(format);
        GoLive(competition, CompetitionStatus.Suspended);

        var generate = () => Materialize(competition, stage);

        generate.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        DisabledStartReason(competition, stage, [])
            .Should().Be(StageStartReadinessGuard.DisabledUnmaterializedConfrontations);
    }

    [Theory]
    [InlineData(StructureFormatKind.Championship)]
    [InlineData(StructureFormatKind.Groups)]
    public void Running_competition_allows_removing_unplayed_matches(StructureFormatKind format)
    {
        var (competition, stage) = CreateReadyPhase(format);
        GoLive(competition, CompetitionStatus.Running);
        var created = Materialize(competition, stage).CreatedMatches;
        var gates = created
            .Select(match => new DematerializationMatchGate(match.Id, match.Status, match.HasObservedLive))
            .ToArray();

        DematerializationCapability.Evaluate(competition, stage, gates).Enabled.Should().BeTrue();
    }

    [Theory]
    [InlineData(StructureFormatKind.Championship)]
    [InlineData(StructureFormatKind.Groups)]
    public void Suspended_competition_refuses_removing_matches(StructureFormatKind format)
    {
        var (competition, stage) = CreateReadyPhase(format);
        GoLive(competition, CompetitionStatus.Running);
        var created = Materialize(competition, stage).CreatedMatches;
        competition.Suspend(_clock);
        var gates = created
            .Select(match => new DematerializationMatchGate(match.Id, match.Status, match.HasObservedLive))
            .ToArray();

        var capability = DematerializationCapability.Evaluate(competition, stage, gates);

        capability.DisabledReason.Should().Be(DematerializeDisabledReasons.StageLifecycleNotSupported);
    }

    [Theory]
    [InlineData(CompetitionStatus.Running, true)]
    [InlineData(CompetitionStatus.Suspended, false)]
    public void Structure_and_overview_announce_generation_exactly_when_the_command_accepts(
        CompetitionStatus status,
        bool accepted)
    {
        var (competition, stage) = CreateReadyPhase(StructureFormatKind.Championship);
        GoLive(competition, status);

        var structure = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>());
        var overview = Overview(competition, [stage]);

        structure.Stages.Single().Materialize!.CommandEnabled.Should().Be(accepted);
        overview.AvailableActions.Any(action => action.Code == OverviewAssembler.ActionMaterializeMatches)
            .Should().Be(accepted);
    }

    [Fact]
    public void Overview_offers_generation_for_a_later_phase_and_suggests_it_as_next_step()
    {
        var (competition, first) = CreateReadyPhase(StructureFormatKind.Championship);
        var later = AddCompetitionStage.Execute(competition, StructureIntent.Championship(), _clock);
        later.ReplaceManualEntries([.. competition.Entries.Select(entry => entry.Id)], _clock);
        later.Prepare(_clock);
        GoLive(competition, CompetitionStatus.Running);
        var created = Materialize(competition, first).CreatedMatches;
        first.Start(_clock, []);

        var overview = Overview(competition, [first, later], created);

        overview.AvailableActions
            .Where(action => action.Code == OverviewAssembler.ActionMaterializeMatches)
            .Should().ContainSingle().Which.StageId.Should().Be(later.Id.Value);
        overview.NaturalProgression!.Code.Should().Be(OverviewAssembler.ActionMaterializeMatches);

        var laterMatches = Materialize(competition, later).CreatedMatches;
        Overview(competition, [first, later], [.. created, .. laterMatches])
            .AvailableActions.Should().NotContain(action => action.Code == OverviewAssembler.ActionMaterializeMatches);
    }

    private (Competition Competition, Stage Stage) CreateReadyPhase(StructureFormatKind format)
    {
        var competition = CreateCompetition.Execute("Live", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var intent = format == StructureFormatKind.Groups
            ? StructureIntent.Groups(2, 2)
            : StructureIntent.Championship();
        var stage = ConfigureStructure.Execute(competition, null, intent, _clock, [], TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(ids, _clock);
        for (var index = 0; index < stage.Groups.Count * 2; index++)
        {
            stage.AssignEntryToGroup(stage.Groups[index / 2].Id, ids[index]);
        }

        stage.Prepare(_clock);
        return (competition, stage);
    }

    private void GoLive(Competition competition, CompetitionStatus status)
    {
        competition.Prepare(_clock);
        competition.Start(_clock);
        if (status == CompetitionStatus.Suspended)
        {
            competition.Suspend(_clock);
        }
    }

    private MaterializeMatchesResult Materialize(Competition competition, Stage stage) =>
        MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]);
}
