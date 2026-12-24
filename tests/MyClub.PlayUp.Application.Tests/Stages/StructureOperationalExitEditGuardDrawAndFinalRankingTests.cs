// -----------------------------------------------------------------------
// <copyright file="StructureOperationalExitEditGuardDrawAndFinalRankingTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// D2 guard for draw workflow commands and final ranking rules when production is attached (issue #460).
/// </summary>
public sealed class StructureOperationalExitEditGuardDrawAndFinalRankingTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(IReadOnlyList<Match> matches) =>
        new()
        {
            [matches[0].StageId] =
            [
                .. matches
                    .Select(match => new MatchSummaryRow(
                        match.Id,
                        match.StageId,
                        match.Status,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.Result,
                        match.HasObservedLive))
            ]
        };

    [Fact]
    public void CreateDraw_refuses_when_ready_stage_has_attached_matches()
    {
        var (stage, attached, _) = CreateReadyCupWithAttachedMatches();

        var act = () => CreateDraw.Execute(
            stage,
            stage.DrawsOf(),
            DrawResolutionKind.Slot,
            _clock,
            [stage],
            attached);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void ConfigureDrawInputs_refuses_when_ready_stage_has_attached_matches()
    {
        var (competition, stage) = CreateReadyCupWithoutMatches();
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage], []);
        var attached = MaterializeAttachedMatches(competition, stage);
        var inputs = DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Slot);

        var act = () => ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            inputs,
            [stage],
            stageMatches: attached);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void GenerateDrawResolution_refuses_when_ready_stage_has_attached_matches()
    {
        var (competition, stage) = CreateReadyCupWithoutMatches();
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage], []);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Slot),
            [stage]);
        var attached = MaterializeAttachedMatches(competition, stage);

        var act = () => GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            stage.PlaceableSlotKeys,
            stageMatches: attached);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void PublishDraw_refuses_when_ready_stage_has_attached_matches()
    {
        var (competition, stage) = CreateReadyCupWithoutMatches();
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage], []);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Slot),
            [stage]);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            stage.PlaceableSlotKeys);
        var attached = MaterializeAttachedMatches(competition, stage);

        var act = () => PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock, attached);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void ReplaceFinalRankingRules_refuses_when_ready_stage_has_attached_matches()
    {
        var (stage, attached, pairKey) = CreateReadyCupWithAttachedMatches();

        var act = () => ReplaceStageFinalRankingRules.Execute(
            stage,
            [new FinalRankingPathSpec(pairKey, ProgressionOutcome.Winner, 1)],
            _clock,
            attached);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void CreateDraw_allows_when_canonical_cup_entry_round_incomplete_despite_attached_match()
    {
        var competition = CreateCompetition.Execute("Cup-canonical-draw", _clock);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty).Stage;
        var entries = Enumerable.Range(0, 2)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.Unverified());
        var pair = stage.BracketPairs[0];
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var match = Match.Create(competition.Id, stage.Id, entries[0], entries[1], _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var act = () => CreateDraw.Execute(
            stage,
            stage.DrawsOf(),
            DrawResolutionKind.Slot,
            _clock,
            [stage],
            [match]);

        act.Should().NotThrow();
    }

    [Fact]
    public void Draw_create_launch_gate_blocks_when_attached_matches_on_ready_cup()
    {
        var (competition, stage, attached) = CreateReadyCupWithAttachedMatchesAndCompetition();
        var view = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: Summaries(attached));
        var hub = view.Stages.Should().ContainSingle().Subject;

        hub.DrawCreateLaunch.Allowed.Should().BeFalse();
        hub.DrawCreateLaunch.BlockReasonCode.Should().Be(StructureDrawCreateLaunchGate.BlockOperationalExitEdit);
    }

    private (Stage Stage, IReadOnlyList<Match> Attached, string PairKey) CreateReadyCupWithAttachedMatches()
    {
        var (competition, stage) = CreateReadyCupWithoutMatches();
        var attached = MaterializeAttachedMatches(competition, stage);
        return (stage, attached, stage.BracketPairs[0].PairKey);
    }

    private (Competition Competition, Stage Stage) CreateReadyCupWithoutMatches()
    {
        var competition = CreateCompetition.Execute("G-OPS460-D2", _clock);
        var quarter = Stage.Create(
            competition.Id,
            new StageName("Quarts"),
            SampleRegulations.Standard(),
            _clock);
        competition.AddStage(quarter.Id, _clock);
        var round = quarter.AddRound("QF", null, _clock);
        quarter.AddFixture(round.Id, _clock);
        quarter.AddSlot("KO-A");
        quarter.AddSlot("KO-B");
        quarter.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        quarter.ReplaceManualEntries([a, b], _clock);
        quarter.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(quarter, quarter), _clock);
        quarter.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(quarter, quarter), _clock);
        ReplaceStageDrawRules.Execute(quarter, quarter.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        PrepareStage.Execute(quarter, new[] { quarter }.DrawsByStage(), [quarter], _clock);

        return (competition, quarter);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> Attached)
        CreateReadyCupWithAttachedMatchesAndCompetition()
    {
        var (competition, stage) = CreateReadyCupWithoutMatches();
        var attached = MaterializeAttachedMatches(competition, stage);
        return (competition, stage, attached);
    }

    private List<Match> MaterializeAttachedMatches(Competition competition, Stage stage)
    {
        var materialize = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        var attached = materialize.CreatedMatches.ToList();
        attached.Should().NotBeEmpty();
        return attached;
    }
}
