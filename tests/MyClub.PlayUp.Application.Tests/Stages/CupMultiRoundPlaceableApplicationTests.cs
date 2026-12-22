// -----------------------------------------------------------------------
// <copyright file="CupMultiRoundPlaceableApplicationTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CupMultiRoundPlaceableApplicationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 5, 14, 30, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(7, StructureDrawCreateLaunchGate.BlockNotEnoughTeams)]
    [InlineData(8, null)]
    [InlineData(9, StructureDrawCreateLaunchGate.BlockTooManyTeams)]
    public void Draw_create_launch_on_four_two_one_tree_matches_team_count(int teamCount, string? expectedBlock)
    {
        var (competition, stage) = CupTreeWithTeams(teamCount);
        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        if (expectedBlock is null)
        {
            hub.DrawCreateLaunch.Allowed.Should().BeTrue();
            hub.DrawCreateLaunch.BlockReasonCode.Should().BeNull();
        }
        else
        {
            hub.DrawCreateLaunch.Allowed.Should().BeFalse();
            hub.DrawCreateLaunch.BlockReasonCode.Should().Be(expectedBlock);
        }
    }

    [Fact]
    public void Bracket_launch_classifier_and_draw_display_count_eight_placeable_slots()
    {
        var (competition, stage) = CupTreeWithTeams(8);
        var facts = StageDrawBracketLaunchClassifier.ClassifyForDrawKind(
            stage,
            stage.DrawsOf(),
            [stage],
            DrawResolutionKind.Slot);
        facts.EntryPlaceCount.Should().Be(8);

        var overview = StageOverviewAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage]);
        overview.SlotDrawDisplayMetrics!.PlaceCount.Should().Be(8);
        overview.SlotDrawDisplayMetrics.VacantSlotKeyCount.Should().Be(8);
    }

    [Fact]
    public void Generate_and_redo_draw_target_only_entry_round_on_four_two_one_tree()
    {
        var (_, stage) = CupTreeWithTeams(8);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Slot),
            [stage]);
        var generated = GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            stage.PlaceableSlotKeys);
        generated.IsResolved.Should().BeTrue();
        generated.Resolution!.SlotResults.Should().HaveCount(8);
        generated.Resolution.SlotResults.Select(placement => placement.SlotKey)
            .Should().OnlyContain(key => stage.IsPlaceableSlot(key));

        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        var redo = RedoDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock, [stage]);
        redo.IsResolved.Should().BeTrue();
        stage.GetDraw(redo.DrawId).Resolution.SlotResults.Should().HaveCount(8);
    }

    [Fact]
    public void Flow_analyzer_ignores_unfed_T2_and_PF_for_slot_feed_missing_and_capacity()
    {
        var (_, stage) = CupTreeWithTeams(8);
        var feedDiagnostics = CompetitionFlowAnalyzer.AnalyzeExecution([stage]);
        feedDiagnostics.Should().NotContain(d => d.Code == CompetitionFlowAnalyzer.SlotFeedMissing);

        var capacity = CompetitionFlowAnalyzer.AnalyzeCapacity([stage], 8);
        capacity.Should().NotContain(d => d.Code == CompetitionFlowAnalyzer.PopulationShortfall);
    }

    [Fact]
    public void Structure_hub_topology_and_team_counts_use_placeable_slot_count()
    {
        var situation = TestCompetition.Create("Counters", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.CupTree(4, 3, false));
        var stage = situation.RequirePrimaryStage();
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        stage.ReplaceAffectationAuthoring(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);

        var view = StructureViewAssembler.Assemble(situation.Competition, situation.Stages, situation.Stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single(s => s.StageId == stage.Id.Value);
        hub.SlotCount.Should().Be(8);
        hub.TeamCount.Should().Be(8);
        view.Structure.SlotCount.Should().Be(8);

        var placesCapacity = StructurePopulationVolume.ResolvePlacesCapacity(stage);
        placesCapacity.Should().Be(8);
    }

    [Fact]
    public void Occupants_on_T2_and_PF_are_signaled_not_placeable_and_ignored_by_draw_compose()
    {
        var (competition, stage) = CupTreeWithTeams(8, true);
        var entries = stage.CompositionEntries.Select(row => row.EntryId).ToArray();
        stage.ApplyResolvedEntry("T2-S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("PF-S1", entries[1], _clock, ResolutionProvenance.NonVerifiee());

        var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>());
        schematic.Cases.Should().Contain(place =>
            place.FormPosition.SlotKey == "T2-S1"
            && place.Placeable == false
            && place.Entry!.EntryId != Guid.Empty);
        schematic.Cases.Should().Contain(place =>
            place.FormPosition.SlotKey == "PF-S1"
            && place.Placeable == false
            && place.Entry!.EntryId != Guid.Empty);

        var overview = StageOverviewAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage]);
        overview.Slots.Should().Contain(slot =>
            slot.SlotKey == "T2-S1" && slot.Placeable == false && slot.EntryId == entries[0].Value);
        overview.Slots.Should().Contain(slot =>
            slot.SlotKey == "PF-S1" && slot.Placeable == false && slot.EntryId == entries[1].Value);

        var snapshot = SlotFeedSnapshotAssembler.Assemble(stage, stage.DrawsOf(), [stage]);
        var scope = SlotPartialDraw.Compose(stage, snapshot);
        scope.Refusal.Should().Be(SlotPartialDrawRefusal.None);
        scope.VacantSlotKeys.Should().HaveCount(8);
        scope.UnplacedEntries.Should().HaveCount(8);
    }

    private (Competition Competition, Stage Stage) CupTreeWithTeams(int teamCount, bool thirdPlace = false)
    {
        var situation = TestCompetition.Create("4-2-1", _clock)
            .WithTeams(teamCount)
            .WithStructure(StructureIntent.CupTree(4, 3, thirdPlace));
        var stage = situation.RequirePrimaryStage();
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        stage.ReplaceAffectationAuthoring(
            [.. situation.Competition.Entries.Select(entry => entry.Id)],
            _clock);
        return (situation.Competition, stage);
    }
}
