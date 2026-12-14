// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneDrawD1LifecycleTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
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
/// D1 — consumed draw survives start revert and withdrawal without becoming obsolete for consumption.
/// </summary>
public sealed class SwissRoundOneDrawD1LifecycleTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 14, 11, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Consumed_draw_survives_revert_then_withdrawal_stays_conformant_for_start_gate()
    {
        var (competition, stage, matches, withdrawnId) = CreateRunningSwissWithRoundOne();
        var publishedDraw = stage.Draws.Single(draw =>
            draw is { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Published });

        SwissRoundOneDrawConsumption.HasRoundOneMaterialization(stage).Should().BeTrue();
        SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(
            publishedDraw,
            competition,
            stage,
            [stage]).Should().BeTrue();

        RevertToReady.Execute(stage, matches, _clock);
        stage.Status.Should().Be(StageStatus.Ready);
        SwissRoundOneDrawConsumption.HasRoundOneMaterialization(stage).Should().BeTrue();
        SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(
            publishedDraw,
            competition,
            stage,
            [stage]).Should().BeTrue();

        StartStage.ExecuteForLoadedMatches(stage, _clock, matches);
        stage.Status.Should().Be(StageStatus.Running);
        WithdrawEntry.Execute(competition, withdrawnId, [stage], matches, _clock);

        SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(
            publishedDraw,
            competition,
            stage,
            [stage]).Should().BeFalse(
            "withdrawal shrinks the active roster while the draw photograph is unchanged");
        DrawConsumptionConformance.IsObsoleteForConsumption(publishedDraw, stage, competition, [stage])
            .Should().BeFalse("a consumed Swiss round 1 draw is never obsolete for consumption");

        var act = () => StructureDrawConsumptionGate.EnsureNoObsoleteDrawsOnStage(stage, competition, [stage]);
        act.Should().NotThrow();
    }

    private (Competition Competition, Stage Stage, List<Match> Matches, EntryId WithdrawnId) CreateRunningSwissWithRoundOne()
    {
        var competition = CreateCompetition.Execute("Swiss D1", _clock);
        var entries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring(entries, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, stage, [stage], _clock);
        var round1 = GenerateNextRound.Execute(competition, stage, [], _clock, [stage]);
        var matches = round1.CreatedMatches.ToList();
        competition.Prepare(_clock);
        competition.Start(_clock);
        StartStage.ExecuteForLoadedMatches(stage, _clock, matches);
        return (competition, stage, matches, entries[0]);
    }
}
