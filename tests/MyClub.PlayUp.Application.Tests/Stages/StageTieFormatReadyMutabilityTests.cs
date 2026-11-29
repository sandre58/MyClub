// -----------------------------------------------------------------------
// <copyright file="StageTieFormatReadyMutabilityTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.ApplyStageTieFormatEdits;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Stages.Events;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class StageTieFormatReadyMutabilityTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Ready_without_matches_grouped_edit_clears_matching_override_and_stays_Ready()
    {
        var (competition, stage, round) = CreateReadyCupWithOverride();
        var effectiveBefore = Stage.ResolveEffectiveTieFormat(round, stage.Regulation);

        ApplyStageTieFormatEdits.Execute(
            stage,
            competition,
            stage.Regulation.TieFormat,
            replaceDefault: false,
            [new StageTieFormatRoundEdit(round.Id, null)],
            [],
            _clock);

        stage.Status.Should().Be(StageStatus.Ready);
        round.TieFormat.Should().BeNull();
        Stage.ResolveEffectiveTieFormat(round, stage.Regulation).Should().Be(effectiveBefore);
        stage.DomainEvents.OfType<StageRevertedToDraft>().Should().BeEmpty();
    }

    [Fact]
    public void Ready_without_matches_default_route_clears_matching_override_and_stays_Ready()
    {
        var (competition, stage, round) = CreateReadyCupWithOverride();
        var effectiveBefore = Stage.ResolveEffectiveTieFormat(round, stage.Regulation);

        ReplaceRoundTieFormat.Execute(stage, competition, round.Id, null, [], _clock);

        stage.Status.Should().Be(StageStatus.Ready);
        round.TieFormat.Should().BeNull();
        Stage.ResolveEffectiveTieFormat(round, stage.Regulation).Should().Be(effectiveBefore);
    }

    [Fact]
    public void Ready_without_matches_grouped_edit_same_default_stays_Ready()
    {
        var (competition, stage, round) = CreateReadyCup(
            new TieFormat(TieFormat.TwoLegs, aggregateScoring: true),
            roundTie: null);
        var same = new TieFormat(TieFormat.TwoLegs, aggregateScoring: true);

        ApplyStageTieFormatEdits.Execute(
            stage,
            competition,
            same,
            replaceDefault: true,
            [],
            [],
            _clock);

        stage.Status.Should().Be(StageStatus.Ready);
        stage.Regulation.TieFormat.Should().Be(same);
        round.TieFormat.Should().BeNull();
        stage.DomainEvents.OfType<StageRevertedToDraft>().Should().BeEmpty();
    }

    [Fact]
    public void Ready_without_matches_default_route_same_default_stays_Ready()
    {
        var (competition, stage, _) = CreateReadyCup(
            new TieFormat(TieFormat.TwoLegs, aggregateScoring: true),
            roundTie: null);
        var same = new TieFormat(TieFormat.TwoLegs, aggregateScoring: true);

        ReplaceStageDefaultTieFormat.Execute(stage, competition, same, [], _clock);

        stage.Status.Should().Be(StageStatus.Ready);
        stage.Regulation.TieFormat.Should().Be(same);
    }

    [Fact]
    public void Ready_without_matches_real_change_blocked_on_grouped_default_and_round_routes()
    {
        var change = new TieFormat(TieFormat.TwoLegs, aggregateScoring: true);

        var (competitionA, stageA, _) = CreateReadyCup(
            new TieFormat(TieFormat.SingleLeg, aggregateScoring: false),
            roundTie: null);
        var actGrouped = () => ApplyStageTieFormatEdits.Execute(
            stageA,
            competitionA,
            change,
            replaceDefault: true,
            [],
            [],
            _clock);
        actGrouped.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);

        var (competitionB, stageB, _) = CreateReadyCup(
            new TieFormat(TieFormat.SingleLeg, aggregateScoring: false),
            roundTie: null);
        var actDefault = () => ReplaceStageDefaultTieFormat.Execute(stageB, competitionB, change, [], _clock);
        actDefault.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);

        var (competitionC, stageC, roundC) = CreateReadyCup(
            new TieFormat(TieFormat.SingleLeg, aggregateScoring: false),
            roundTie: null);
        var actRound = () => ReplaceRoundTieFormat.Execute(
            stageC,
            competitionC,
            roundC.Id,
            change,
            [],
            _clock);
        actRound.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
    }

    [Fact]
    public void Ready_with_matches_blocked_on_all_routes_for_no_effect_and_real_edit()
    {
        var (competition, stage, round, stageMatches) = CreateReadyCupWithMatches();
        var noEffect = new TieFormat(TieFormat.SingleLeg, aggregateScoring: false);
        var realChange = new TieFormat(TieFormat.TwoLegs, aggregateScoring: true);

        AssertFrozen(
            () => ApplyStageTieFormatEdits.Execute(
                stage,
                competition,
                noEffect,
                replaceDefault: true,
                [],
                stageMatches,
                _clock));

        AssertFrozen(
            () => ReplaceStageDefaultTieFormat.Execute(
                stage,
                competition,
                noEffect,
                stageMatches,
                _clock));

        AssertFrozen(
            () => ReplaceRoundTieFormat.Execute(
                stage,
                competition,
                round.Id,
                null,
                stageMatches,
                _clock));

        AssertFrozen(
            () => ReplaceStageDefaultTieFormat.Execute(
                stage,
                competition,
                realChange,
                stageMatches,
                _clock));
    }

    [Fact]
    public void Draft_clearing_matching_round_override_regression()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var defaultTie = new TieFormat(TieFormat.TwoLegs, aggregateScoring: true);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Cup"),
            new StageRegulation(
                SampleRegulations.Standard().MatchRules,
                standingRules: null,
                defaultTie),
            _clock);
        competition.AddStage(stage.Id, _clock);
        var round = stage.AddRound("QF", new TieFormat(TieFormat.TwoLegs, aggregateScoring: true), _clock);

        ApplyStageTieFormatEdits.Execute(
            stage,
            competition,
            defaultTie,
            replaceDefault: false,
            [new StageTieFormatRoundEdit(round.Id, null)],
            [],
            _clock);

        round.TieFormat.Should().BeNull();
        stage.Status.Should().Be(StageStatus.Draft);
    }

    private static void AssertFrozen(Action act)
    {
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.TieFormatFrozenByMatches);
    }

    private (Competition Competition, Stage Stage, Round Round) CreateReadyCupWithOverride()
    {
        var defaultTie = new TieFormat(TieFormat.TwoLegs, aggregateScoring: true);
        var (competition, stage, round) = CreateReadyCup(defaultTie, defaultTie);
        return (competition, stage, round);
    }

    private (Competition Competition, Stage Stage, Round Round) CreateReadyCup(
        TieFormat defaultTie,
        TieFormat? roundTie)
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Cup"),
            new StageRegulation(
                SampleRegulations.Standard().MatchRules,
                standingRules: null,
                defaultTie),
            _clock);
        competition.AddStage(stage.Id, _clock);
        var round = stage.AddRound("QF", roundTie, _clock);
        stage.Prepare(_clock);
        return (competition, stage, round);
    }

    private (Competition Competition, Stage Stage, Round Round, IReadOnlyList<Match> Matches)
        CreateReadyCupWithMatches()
    {
        var situation = TestCompetition.Create("Cup", _clock)
            .WithTeams("A", "B")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        var entryIds = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entryIds[0], _clock);
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entryIds[1], _clock);
        stage.Prepare(_clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            [],
            [],
            _clock,
            planEntireRound: true);
        var round = stage.Rounds[0];
        return (situation.Competition, stage, round, materialized.CreatedMatches);
    }
}
