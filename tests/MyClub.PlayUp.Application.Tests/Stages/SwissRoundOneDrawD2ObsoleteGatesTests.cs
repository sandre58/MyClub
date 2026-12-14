// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneDrawD2ObsoleteGatesTests.cs" company="Stéphane ANDRE">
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
/// D2 — draw entry set vs active roster enforced on each consumption gate.
/// </summary>
public sealed class SwissRoundOneDrawD2ObsoleteGatesTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Preview_gate_reports_DrawObsoleteForConsumption()
    {
        var (competition, stage, _) = CreateRunningWithoutRoundOneThenWithdraw();
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, stage, [], [stage]);
        preview.BlockerCodes.Should().Contain(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void GenerateSwissDrawResolution_gate_reports_DrawObsoleteForConsumption()
    {
        var (competition, stage, ids) = CreateReadySwissPrepared();
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, _clock, [stage]);
        ConfigureDrawInputs.Execute(stage, draw.Id, DrawInputsFactory.CreateSwiss(competition, stage), [stage]);
        ShrinkActiveRoster(stage, ids);
        var act = () => GenerateSwissDrawResolution.Execute(competition, stage, draw.Id, _clock, [stage], seed: 3);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void Publish_gate_reports_DrawObsoleteForConsumption()
    {
        var (competition, stage, ids) = CreateReadySwissPrepared();
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, _clock, [stage]);
        ConfigureDrawInputs.Execute(stage, draw.Id, DrawInputsFactory.CreateSwiss(competition, stage), [stage]);
        GenerateSwissDrawResolution.Execute(competition, stage, draw.Id, _clock, [stage], seed: 4);
        ShrinkActiveRoster(stage, ids);
        var act = () => PublishDraw.Execute(
            stage,
            draw.Id,
            _clock,
            competition: competition,
            competitionStages: [stage]);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void GenerateNextRound_gate_reports_DrawObsoleteForConsumption()
    {
        var (competition, stage, _) = CreateRunningWithoutRoundOneThenWithdraw();
        var act = () => GenerateNextRound.Execute(competition, stage, [], _clock, [stage]);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void Start_gate_consumed_draw_not_obsolete_after_withdraw()
    {
        var (competition, stage, matches, _) = CreateRunningWithRoundOneThenWithdraw();
        matches.Should().NotBeEmpty();
        StructureDrawConsumptionGate.StageHasObsoleteDrawForConsumption(stage, competition, [stage])
            .Should().BeFalse();
        var act = () => StructureDrawConsumptionGate.EnsureNoObsoleteDrawsOnStage(stage, competition, [stage]);
        act.Should().NotThrow();
    }

    [Fact]
    public void Start_gate_reports_DrawObsoleteForConsumption_when_draw_not_consumed()
    {
        var (competition, stage, _) = CreateRunningWithoutRoundOneThenWithdraw();
        var act = () => StructureDrawConsumptionGate.EnsureNoObsoleteDrawsOnStage(stage, competition, [stage]);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void AssignSwissDrawCase_gate_reports_DrawObsoleteForConsumption()
    {
        var (competition, stage, ids) = CreateReadySwissPrepared();
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, _clock, [stage]);
        ConfigureDrawInputs.Execute(stage, draw.Id, DrawInputsFactory.CreateSwiss(competition, stage), [stage]);
        ShrinkActiveRoster(stage, ids);
        var caseKey = SwissDrawCaseKey.EnumerateForEntryCount(4)[0].Value;
        var act = () => AssignSwissDrawCase.Execute(
            competition,
            stage,
            draw.Id,
            caseKey,
            ids[3],
            null,
            [stage],
            _clock);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    private (Competition Competition, Stage Stage, EntryId[] EntryIds) CreateReadySwissPrepared()
    {
        var competition = CreateCompetition.Execute("Swiss D2", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring(ids, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        return (competition, stage, ids);
    }

    private (Competition Competition, Stage Stage, EntryId[] EntryIds) CreateRunningWithoutRoundOneThenWithdraw()
    {
        var competition = CreateCompetition.Execute("Swiss D2 withdraw", _clock);
        var ids = Enumerable.Range(0, 5)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring(ids, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, stage, [stage], _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        StartStage.ExecuteForLoadedMatches(stage, _clock, []);
        WithdrawEntry.Execute(competition, ids[0], [stage], [], _clock);
        return (competition, stage, ids);
    }

    private (Competition Competition, Stage Stage, List<Match> CreatedMatches, EntryId WithdrawnId)
        CreateRunningWithRoundOneThenWithdraw()
    {
        var (competition, stage, ids) = CreateReadySwissPrepared();
        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, stage, [stage], _clock);
        var round1 = GenerateNextRound.Execute(competition, stage, [], _clock, [stage]);
        var matches = round1.CreatedMatches.ToList();
        competition.Prepare(_clock);
        competition.Start(_clock);
        StartStage.ExecuteForLoadedMatches(stage, _clock, matches);
        WithdrawEntry.Execute(competition, ids[0], [stage], matches, _clock);
        return (competition, stage, matches, ids[0]);
    }

    private void ShrinkActiveRoster(Stage stage, EntryId[] ids) =>
        stage.ReplaceAffectationAuthoringOperationally([ids[0], ids[1], ids[2]], _clock);
}
