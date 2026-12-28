// -----------------------------------------------------------------------
// <copyright file="CupRoundsChronologicalReadTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

/// <summary>
/// Cup-tree rounds are persisted final-first; product reads must use playing order (issue #856).
/// </summary>
public sealed class CupRoundsChronologicalReadTests
{
    private static string FinalPairKey(Stage stage) =>
        stage.BracketPairs.Single(pair => pair is { RoundNumber: 2, IsThirdPlace: false }).PairKey;

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));
    private readonly List<Match> _matches = [];

    [Fact]
    public void Overview_after_semis_recent_is_semis_and_next_is_final()
    {
        var (competition, stage) = SeedFourTeamCupWithThirdPlace();
        PlayRound(competition, stage, roundNumber: 1);
        MaterializeFinalAndThirdPlace(competition, stage);

        var summaries = CupTreeLot3TestScaffold.Summaries(_matches);
        var view = OverviewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            summaries,
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());

        var rounds = CupTreeReadSupport.RoundsInFormOrder(stage);
        rounds.Should().HaveCount(3);

        view.OperationalFocus.RecentUnit.Should().NotBeNull();
        view.OperationalFocus.RecentUnit!.RoundName.Should().Be(rounds[0].Name);
        view.OperationalFocus.NextUnit.Should().NotBeNull();
        view.OperationalFocus.NextUnit!.RoundName.Should().Be(rounds[1].Name);
    }

    [Fact]
    public void Overview_after_final_recent_is_final_not_semis()
    {
        var (competition, stage) = SeedFourTeamCupWithThirdPlace();
        PlayRound(competition, stage, roundNumber: 1);
        MaterializeFinalAndThirdPlace(competition, stage);
        PlayPair(competition, stage, FinalPairKey(stage));

        var summaries = CupTreeLot3TestScaffold.Summaries(_matches);
        var view = OverviewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            summaries,
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());

        var finalRoundName = CupTreeReadSupport.RoundsInFormOrder(stage)[1].Name;

        view.OperationalFocus.RecentUnit.Should().NotBeNull();
        view.OperationalFocus.RecentUnit!.RoundName.Should().Be(finalRoundName);
        view.OperationalFocus.RecentUnit.RoundName.Should().NotBe(
            CupTreeReadSupport.RoundsInFormOrder(stage)[0].Name);
    }

    [Fact]
    public void Consultation_results_after_final_last_slice_is_final_not_third_place()
    {
        var (competition, stage) = SeedFourTeamCupWithThirdPlace();
        PlayRound(competition, stage, roundNumber: 1);
        MaterializeFinalAndThirdPlace(competition, stage);
        PlayPair(competition, stage, FinalPairKey(stage));

        var consultation = ConsultationAssembler.Assemble(
            competition,
            [stage],
            CupTreeLot3TestScaffold.Summaries(_matches),
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());

        consultation.Results.Should().NotBeEmpty();
        var finalRoundName = CupTreeReadSupport.RoundsInFormOrder(stage)[1].Name;
        var thirdPlaceRoundName = CupTreeReadSupport.RoundsInFormOrder(stage)[2].Name;

        var lastFinished = consultation.Results[^1];
        lastFinished.ContextLabel.Should().Be(finalRoundName);
        lastFinished.ContextLabel.Should().NotBe(thirdPlaceRoundName);
    }

    private (Competition Competition, Stage Stage) SeedFourTeamCupWithThirdPlace()
    {
        _matches.Clear();
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 2, 2, thirdPlace: true);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 2);
        competition.Prepare(_clock);
        competition.Start(_clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                [],
                [],
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true));
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, _matches);
        return (competition, stage);
    }

    private void PlayRound(Competition competition, Stage stage, int roundNumber) =>
        CupTreeLot3TestScaffold.PlayAllPairsInRound(
            competition,
            stage,
            roundNumber,
            _clock,
            _matches,
            [stage]);

    private void MaterializeFinalAndThirdPlace(Competition competition, Stage stage)
    {
        CupTreeLot3TestScaffold.Track(
            _matches,
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                [],
                _matches,
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true));
    }

    private void PlayPair(Competition competition, Stage stage, string pairKey) =>
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition,
            stage,
            pairKey,
            _clock,
            _matches,
            [stage],
            homeGoals: 1,
            awayGoals: 0);
}
