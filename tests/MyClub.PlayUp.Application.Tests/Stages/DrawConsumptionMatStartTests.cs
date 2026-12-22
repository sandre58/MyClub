// -----------------------------------------------------------------------
// <copyright file="DrawConsumptionMatStartTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Materialize and Start consumption gates, and read parity.
/// </summary>
public sealed class DrawConsumptionMatStartTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 16, 14, 0, 0, TimeSpan.Zero));

    [Fact]
    public void MaterializeMatches_R_Inv_1_denies_when_draw_obsolete_after_allowed_pool_shrink()
    {
        var (competition, stage, drawId, ids) = CreateGroupsWithPublishedDraw();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        stage.ReplaceAffectationAuthoring([ids[0], ids[1], ids[2]], _clock);
        DrawConsumptionConformance.IsObsoleteForConsumption(stage.GetDraw(drawId), stage).Should().BeTrue();

        var act = () => MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void Start_R_Inv_1_denies_when_draw_obsolete_after_materialized()
    {
        var (competition, stage, _, ids) = CreateGroupsWithPublishedDraw();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var summaries = StageStartReadinessGuard.ToSummaryRows(
            MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]).CreatedMatches);

        stage.ReplaceAffectationAuthoring([ids[0], ids[1], ids[2]], _clock);

        var act = () => StageStartReadinessGuard.EnsureReadyToStart(stage, stage.DrawsOf(), competition, summaries, [stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void Read_materialize_disabled_reason_when_draw_obsolete()
    {
        var (competition, stage, drawId, ids) = CreateGroupsWithPublishedDraw();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        stage.ReplaceAffectationAuthoring([ids[0], ids[1], ids[2]], _clock);
        DrawConsumptionConformance.IsObsoleteForConsumption(stage.GetDraw(drawId), stage).Should().BeTrue();

        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var materialize = view.Stages.Single().Materialize;

        materialize.Should().NotBeNull();
        materialize.CommandEnabled.Should().BeFalse();
        materialize.DisabledReason.Should().Be(StructureMaterializeDisabledReasons.DrawObsoleteForConsumption);
    }

    [Fact]
    public void MaterializeCupFromOccupiedSlots_denies_when_draw_obsolete_on_stage()
    {
        var competition = CreateCompetition.Execute("cup-mat-start", _clock);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty).Stage;
        stage.AddSlot("SF1-A");
        stage.AddSlot("SF1-B");
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        var ids = Enumerable.Range(0, 2)
            .Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id)
            .ToArray();
        stage.ReplaceAffectationAuthoring(ids, _clock);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(stage, stage.DrawsOf(), draw.Id, DrawInputs.ForSlot(ids), [stage]);
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(ids[0], "SF1-A"),
                new SlotDrawPlacement(ids[1], "SF1-B")
            ]),
            _clock);
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        stage.SeedEntryRoundBracketPairs();
        stage.ApplyResolvedEntry("SF1-A", ids[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.NonVerifiee());
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        stage.ReplaceAffectationAuthoring([ids[0]], _clock);

        var act = () => MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["P1"], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawObsoleteForConsumption);
    }

    [Fact]
    public void Read_start_disabled_reason_when_draw_obsolete_after_materialized()
    {
        var (competition, stage, _, ids) = CreateGroupsWithPublishedDraw();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var summaries = StageStartReadinessGuard.ToSummaryRows(
            MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]).CreatedMatches);
        stage.ReplaceAffectationAuthoring([ids[0], ids[1], ids[2]], _clock);

        var view = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> { [stage.Id] = summaries });
        var hub = view.Stages.Single();

        hub.Lifecycle!.Transition.Enabled.Should().BeFalse();
        hub.Lifecycle.Transition.DisabledReasonCode.Should()
            .Be(StructureStageLifecycleAssembler.DisabledDrawObsoleteForConsumption);
    }

    private (Competition Competition, Stage Stage, DrawId DrawId, EntryId[] EntryIds) CreateGroupsWithPublishedDraw()
    {
        var competition = CreateCompetition.Execute("mat-start", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        stage.ReplaceAffectationAuthoring(ids, _clock);

        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Group, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group),
            [stage]);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            groupTargets: [.. stage.Groups.Select(g => g.Id)]).IsResolved.Should().BeTrue();
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        return (competition, stage, draw.Id, ids);
    }
}
