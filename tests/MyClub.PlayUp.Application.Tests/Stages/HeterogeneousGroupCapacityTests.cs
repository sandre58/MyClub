// -----------------------------------------------------------------------
// <copyright file="HeterogeneousGroupCapacityTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class HeterogeneousGroupCapacityTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 19, 14, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(new[] { 4, 4, 3 })]
    [InlineData(new[] { 4, 4, 4, 5 })]
    [InlineData(new[] { 3, 4 })]
    public void ConfigureStructure_persists_per_group_capacities(int[] capacities)
    {
        var competition = CreateCompetition.Execute($"Het-{string.Join('-', capacities)}", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(capacities),
            _clock,
            [],
            TestStageDraws.Empty).Stage;

        stage.Groups.Select(group => group.Capacity).Should().Equal(capacities);
        stage.UniformGroupCapacity.Should().BeNull();
        stage.TotalGroupCapacity.Should().Be(capacities.Sum());

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.GroupCapacities.Should().Equal(capacities);
        hub.HasHeterogeneousGroupCapacities.Should().BeTrue();
        hub.CompositionCapacity.Should().Be(capacities.Sum());
        StructurePopulationVolume.ResolvePlacesCapacity(stage).Should().Be(capacities.Sum());
    }

    [Fact]
    public void ConfigureStructure_uniform_participants_per_group_still_projects_places_per_group()
    {
        var competition = CreateCompetition.Execute("Uniform", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 4),
            _clock,
            [],
            TestStageDraws.Empty).Stage;

        stage.Groups.Should().OnlyContain(group => group.Capacity == 4);
        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.GroupCapacities.Should().Equal(4, 4);
        hub.HasHeterogeneousGroupCapacities.Should().BeFalse();
        hub.CompositionCapacity.Should().Be(8);
    }

    [Fact]
    public void Readiness_treats_three_of_three_as_complete_and_three_of_four_as_blocked()
    {
        var (completeCompetition, completeStage) = FilledGroups([3, 4], [3, 4]);
        var complete = GroupsPlacementReadiness.Evaluate(completeStage);
        complete.BlocksProduction.Should().BeFalse();
        complete.Filled.Should().Be(7);
        complete.Capacity.Should().Be(7);

        var (_, underfilled) = FilledGroups([3, 4], [3, 3]);
        var blocked = GroupsPlacementReadiness.Evaluate(underfilled);
        blocked.BlocksProduction.Should().BeTrue();
        blocked.Filled.Should().Be(6);
        blocked.Capacity.Should().Be(7);

        completeCompetition.Should().NotBeNull();
    }

    [Fact]
    public void Schematic_and_materialize_use_the_sum_of_group_capacities()
    {
        var competition = CreateCompetition.Execute("Schematic", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups([4, 5]),
            _clock,
            [],
            TestStageDraws.Empty).Stage;

        var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>());
        schematic.Cases.Should().HaveCount(9);
        schematic.Cases.Count(item => item.FormPosition.GroupId == stage.Groups[0].Id.Value).Should().Be(4);
        schematic.Cases.Count(item => item.FormPosition.GroupId == stage.Groups[1].Id.Value).Should().Be(5);
        schematic.Cases.Should()
            .OnlyContain(item => item.FormPosition.Capacity == 4 || item.FormPosition.Capacity == 5);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.Materialize!.ProspectiveConfrontationCount.Should().Be(16);
    }

    [Fact]
    public void Manual_seat_rules_use_the_target_group_capacity()
    {
        var (competition, stage, ids) = SeedComposition([3, 4], 4);
        var small = stage.Groups[0];
        AssignEntryToGroup.Execute(stage, stage.DrawsOf(), competition, small.Id, ids[0], [stage]);
        AssignEntryToGroup.Execute(stage, stage.DrawsOf(), competition, small.Id, ids[1], [stage]);
        AssignEntryToGroup.Execute(stage, stage.DrawsOf(), competition, small.Id, ids[2], [stage]);

        var overflow = () => AssignEntryToGroup.Execute(stage, stage.DrawsOf(), competition, small.Id, ids[3], [stage]);
        overflow.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.GroupFull);

        var seats = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>()).Cases
            .Where(item => item.FormPosition.GroupId == small.Id.Value)
            .ToArray();
        seats.Should().HaveCount(3);
        seats.Should().OnlyContain(seat => seat.Excess == false);
    }

    [Fact]
    public void Materialize_refuses_an_underfilled_group_even_when_it_already_has_two_entries()
    {
        var (competition, stage) = FilledGroups([3, 4], [3, 3]);
        stage.Prepare(_clock);

        var act = () => MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.MaterializationFailure);
    }

    [Fact]
    public void Materialize_keeps_round_robin_max_rounds_for_groups_of_four_and_five()
    {
        var (competition, stage) = FilledGroups([4, 5], [4, 5]);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var single = MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]);
        single.CreatedMatches.Should().HaveCount(16);
        stage.Matchdays.Should().HaveCount(5);

        var (doubleCompetition, doubleStage) = FilledGroups(
            [4, 5],
            [4, 5],
            MatchGenerationFormat.DoubleRoundRobin);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            doubleCompetition,
            doubleStage,
            new[] { doubleStage }.DrawsByStage(),
            [doubleStage],
            _clock);
        var doubled = MaterializeMatches.Execute(doubleCompetition, doubleStage, doubleStage.DrawsOf(), [], _clock, [doubleStage]);
        doubled.CreatedMatches.Should().HaveCount(32);
        doubleStage.Matchdays.Should().HaveCount(10);
    }

    [Fact]
    public void AnalyzeCapacity_detects_over_extraction_against_one_group()
    {
        var competition = CreateCompetition.Execute("OverGroup", _clock);
        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        var dest = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(source.Id, _clock);
        competition.AddStage(dest.Id, _clock);
        var large = source.AddGroup("A", 4, _clock);
        var small = source.AddGroup("B", 3, _clock);
        source.AddMatchday(1, _clock);

        large.Capacity.Should().Be(4);
        var act = () => source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(small.Id),
                    new QualificationSelection(SelectionMode.Top, 4),
                    PathDestination.ForPopulation(dest.Id))
            ]),
            _clock);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.QualificationGroupCapacityInvalid);
    }

    [Fact]
    public void AnalyzeCapacity_detects_over_extraction_after_capacity_drops_below_a_saved_rank()
    {
        var competition = CreateCompetition.Execute("OverGroupLater", _clock);
        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        var dest = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(source.Id, _clock);
        competition.AddStage(dest.Id, _clock);
        source.AddGroup("A", 4, _clock);
        var shrinking = source.AddGroup("B", 4, _clock);
        source.AddMatchday(1, _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(shrinking.Id),
                    new QualificationSelection(SelectionMode.Top, 4),
                    PathDestination.ForPopulation(dest.Id))
            ]),
            _clock);
        source.SetGroupCapacity(shrinking.Id, 3, 0);

        var diagnostics = CompetitionFlowAnalyzer.AnalyzeCapacity([source, dest]);
        diagnostics.Should().Contain(item =>
            item.Code == CompetitionFlowAnalyzer.OverExtraction && item.StageId == source.Id.Value);
    }

    [Fact]
    public void Draw_launch_refuses_when_pots_do_not_match_the_largest_capacity()
    {
        var competition = CreateCompetition.Execute("DrawHet", _clock);
        var ids = Enumerable.Range(0, 7)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups([4, 3]),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(ids, _clock);
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            new DrawRules(DrawMode.Random, potRules: new PotRules(3)),
            _clock);

        var decision = GroupDrawLaunchRules.Evaluate(stage, [stage]);

        decision.IsAllowed.Should().BeFalse();
        decision.Code.Should().Be(ApplicationErrorCodes.DrawGroupShapeInvalid);
    }

    [Fact]
    public void Draw_launch_allows_heterogeneous_group_capacities_when_pots_match()
    {
        var competition = CreateCompetition.Execute("DrawHetOk", _clock);
        var ids = Enumerable.Range(0, 7)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups([4, 3]),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(ids, _clock);
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            new DrawRules(DrawMode.Random, potRules: new PotRules(4)),
            _clock);

        var decision = GroupDrawLaunchRules.Evaluate(stage, [stage]);

        decision.IsAllowed.Should().BeTrue();
        decision.Pots.Should().NotBeNull();
        GroupDrawPots.PotSizes([4, 3]).Should().Equal(2, 2, 2, 1);
        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.HasHeterogeneousGroupCapacities.Should().BeTrue();
        hub.DrawCreateLaunch.Allowed.Should().BeTrue();
    }

    [Fact]
    public void Group_capacity_below_two_on_a_running_stage_reports_the_locked_stage_first()
    {
        var competition = CreateCompetition.Execute("CapLocked", _clock);
        var stage = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Groups([3, 4]),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var set = () => SetGroupCapacity.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            stage.Groups[0].Id,
            1,
            [stage]);
        var add = () => AddStageGroup.Execute(stage, competition, "C", _clock, 1);

        set.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        add.Should().Throw<ApplicationFailureException>()
            .Which.Category.Should().Be(ApplicationErrorCategory.Conflict);
    }

    [Theory]
    [InlineData(CompetitionStatus.Running, StageStatus.Draft)]
    [InlineData(CompetitionStatus.Running, StageStatus.Ready)]
    [InlineData(CompetitionStatus.Suspended, StageStatus.Draft)]
    [InlineData(CompetitionStatus.Suspended, StageStatus.Ready)]
    public void SetGroupCapacity_is_frozen_while_the_competition_is_live(
        CompetitionStatus competitionStatus,
        StageStatus stageStatus)
    {
        var (competition, stage) = CompetitionWithGroups(competitionStatus, stageStatus);

        var act = () => SetGroupCapacity.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            stage.Groups[0].Id,
            5,
            [stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        stage.Groups[0].Capacity.Should().Be(4);
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    public void SetGroupCapacity_is_allowed_before_the_competition_starts(StageStatus stageStatus)
    {
        var (competition, stage) = CompetitionWithGroups(CompetitionStatus.Ready, stageStatus);

        SetGroupCapacity.Execute(stage, stage.DrawsOf(), competition, stage.Groups[0].Id, 5, [stage]);

        stage.Groups[0].Capacity.Should().Be(5);
    }

    [Fact]
    public void SetGroupCapacity_refuses_mismatched_competition()
    {
        var owned = CreateCompetition.Execute("Owned", _clock);
        var other = CreateCompetition.Execute("Other", _clock);
        var stage = ConfigureStructure.Execute(
                owned,
                null,
                StructureIntent.Groups([3, 4]),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;

        var act = () => SetGroupCapacity.Execute(
            stage,
            stage.DrawsOf(),
            other,
            stage.Groups[0].Id,
            5,
            [stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StageNotInCompetition);
    }

    [Fact]
    public void SetGroupCapacity_refuses_pending_inbound_feeds()
    {
        var competition = CreateCompetition.Execute("CapFeed", _clock);
        var ids = Enumerable.Range(0, 6)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var source = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2), _clock);
        var destination = AddCompetitionStage.Execute(competition, StructureIntent.Groups([4, 4]), _clock);
        destination.ReplaceManualEntries(ids, _clock);
        destination.AssignEntryToGroup(destination.Groups[0].Id, ids[0]);
        destination.AssignEntryToGroup(destination.Groups[0].Id, ids[1]);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(source.Groups[0].Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForGroup(destination.Id, destination.Groups[0].Id))
            ]),
            _clock);

        var act = () => SetGroupCapacity.Execute(
            destination,
            destination.DrawsOf(),
            competition,
            destination.Groups[0].Id,
            2,
            [source, destination]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.GroupCapacityBelowReservedSeats);
    }

    private (Competition Competition, Stage Stage) FilledGroups(
        int[] capacities,
        int[] fill,
        MatchGenerationFormat format = MatchGenerationFormat.SingleRoundRobin)
    {
        var total = fill.Sum();
        var (competition, stage, ids) = SeedComposition(capacities, total, format);
        var cursor = 0;
        for (var groupIndex = 0; groupIndex < fill.Length; groupIndex++)
        {
            for (var member = 0; member < fill[groupIndex]; member++)
            {
                stage.AssignEntryToGroup(stage.Groups[groupIndex].Id, ids[cursor]);
                cursor++;
            }
        }

        return (competition, stage);
    }

    private (Competition Competition, Stage Stage, EntryId[] Ids) SeedComposition(
        int[] capacities,
        int entryCount,
        MatchGenerationFormat format = MatchGenerationFormat.SingleRoundRobin)
    {
        var competition = CreateCompetition.Execute($"Seed-{entryCount}-{Guid.NewGuid():N}", _clock);
        var ids = Enumerable.Range(0, entryCount)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(capacities, matchGenerationFormat: format),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(ids, _clock);
        return (competition, stage, ids);
    }

    private (Competition Competition, Stage Stage) CompetitionWithGroups(
        CompetitionStatus competitionStatus,
        StageStatus stageStatus)
    {
        var competition = CreateCompetition.Execute("Live capacity", _clock);
        AddEntry.Execute(competition, "T0", _clock);
        AddEntry.Execute(competition, "T1", _clock);
        var stage = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Groups([4, 4]),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        if (stageStatus == StageStatus.Ready)
        {
            stage.Prepare(_clock);
        }

        competition.Prepare(_clock);
        if (competitionStatus is CompetitionStatus.Running or CompetitionStatus.Suspended)
        {
            competition.Start(_clock);
        }

        if (competitionStatus == CompetitionStatus.Suspended)
        {
            competition.Suspend(_clock);
        }

        competition.Status.Should().Be(competitionStatus);
        stage.Status.Should().Be(stageStatus);
        return (competition, stage);
    }
}
