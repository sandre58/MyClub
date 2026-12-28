// -----------------------------------------------------------------------
// <copyright file="CompetitionFlowAnalyzerTests.cs" company="Stéphane ANDRE">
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

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class CompetitionFlowAnalyzerTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void AnalyzeTopology_detects_parallel_root_championships()
    {
        var competition = CreateCompetition.Execute("Parallel-Root", _clock);
        var first = AddCompetitionStage.Execute(competition, StructureIntent.Championship("A"), _clock, []);
        var second = Stage.Create(
            competition.Id,
            new StageName("B"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            StageId.New(),
            _clock);
        second.AddMatchday(1, _clock);
        competition.AddStage(second.Id, _clock);
        var stages = new[] { first, second };

        var topology = CompetitionFlowAnalyzer.AnalyzeTopology(stages, stages.DrawsByStage(), first.Id);

        topology.Where(d => d.Code == CompetitionFlowAnalyzer.ParallelRootChampionship).Should().HaveCount(2);
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.ParallelRootChampionship).Should().BeTrue();
        CompetitionFlowAnalyzer.IsStructureGraphGateIssue(CompetitionFlowAnalyzer.ParallelRootChampionship).Should().BeTrue();
    }

    [Fact]
    public void AnalyzeTopology_detects_cycle_between_stages()
    {
        var competition = CreateCompetition.Execute("Cycle", _clock);
        var a = Stage.Create(
            competition.Id,
            new StageName("A"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        var b = Stage.Create(
            competition.Id,
            new StageName("B"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(a.Id, _clock);
        competition.AddStage(b.Id, _clock);
        a.AddGroup("A", _clock);
        a.AddMatchday(1, _clock);
        b.AddGroup("B", _clock);
        b.AddMatchday(1, _clock);
        a.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(b.Id))
            ]),
            _clock);
        b.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(a.Id))
            ]),
            _clock);

        var topology = CompetitionFlowAnalyzer.AnalyzeTopology([a, b], new[] { a, b }.DrawsByStage(), a.Id);

        topology.Should().Contain(d => d.Code == CompetitionFlowAnalyzer.CycleDetected);
        var act = () => PrepareStage.Execute(a, new[] { a, b }.DrawsByStage(), [a, b], _clock);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureCycleDetected);
    }

    [Fact]
    public void AnalyzeTopology_cycle_detected_only_on_stages_in_the_cycle_not_upstream_feeder()
    {
        var competition = CreateCompetition.Execute("Feeder cycle", _clock);
        var a = CreateLinkedStage(competition, "A");
        var b = CreateLinkedStage(competition, "B");
        var c = CreateLinkedStage(competition, "C");
        WirePopulationQualification(a, b, 1);
        WirePopulationQualification(b, c, 1);
        WirePopulationQualification(c, b, 1);

        var stages = new[] { a, b, c };
        var draws = stages.DrawsByStage();
        var topology = CompetitionFlowAnalyzer.AnalyzeTopology(stages, draws, a.Id);

        var cycleStages = topology
            .Where(d => d is { Code: CompetitionFlowAnalyzer.CycleDetected, StageId: not null })
            .Select(d => d.StageId!.Value)
            .ToHashSet();
        cycleStages.Should().BeEquivalentTo([b.Id.Value, c.Id.Value]);
        cycleStages.Should().NotContain(a.Id.Value);

        var prepareFeeder = () => PrepareStage.Execute(a, draws, stages, _clock);
        prepareFeeder.Should().NotThrow();
    }

    [Fact]
    public void AnalyzeTopology_emits_NonRootUnfed_as_signal_only()
    {
        var competition = CreateCompetition.Execute("Unfed", _clock);
        var root = Stage.Create(
            competition.Id,
            new StageName("Root"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        var leaf = Stage.Create(
            competition.Id,
            new StageName("Leaf"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(root.Id, _clock);
        competition.AddStage(leaf.Id, _clock);
        root.AddGroup("A", _clock);
        root.AddMatchday(1, _clock);
        leaf.AddRound("F", _clock);

        var topology = CompetitionFlowAnalyzer.AnalyzeTopology([root, leaf], new[] { root, leaf }.DrawsByStage(), root.Id);

        topology.Should().ContainSingle(d =>
            d.Code == CompetitionFlowAnalyzer.NonRootUnfed && d.StageId == leaf.Id.Value);
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.NonRootUnfed).Should().BeFalse();
        CompetitionFlowAnalyzer.IsStructureGraphGateIssue(CompetitionFlowAnalyzer.NonRootUnfed).Should().BeFalse();
    }

    [Fact]
    public void AnalyzeTopology_emits_RoutingNondeterminism_for_duplicate_qual_sources()
    {
        var competition = CreateCompetition.Execute("Routing", _clock);
        var source = Stage.Create(
            competition.Id,
            new StageName("Groups"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        var destA = Stage.Create(
            competition.Id,
            new StageName("DestA"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        var destB = Stage.Create(
            competition.Id,
            new StageName("DestB"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(source.Id, _clock);
        competition.AddStage(destA.Id, _clock);
        competition.AddStage(destB.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);
        source.SetPlacesPerGroup(4);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(destA.Id)),
                new QualificationPath(
                    2,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(destB.Id))
            ]),
            _clock);

        var topology = CompetitionFlowAnalyzer.AnalyzeTopology([source, destA, destB], new[] { source, destA, destB }.DrawsByStage(), source.Id);

        topology.Should().Contain(d => d.Code == CompetitionFlowAnalyzer.RoutingNondeterminism);
    }

    [Fact]
    public void AnalyzeCapacity_distinguishes_over_capacity_and_shortfall()
    {
        var competition = CreateCompetition.Execute("Capacity", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);
        competition.AddEntry(TeamId.New(), "C", _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("QF", _clock);
        stage.AddSlot("S1");
        stage.AddSlot("S2");
        var a = competition.Entries[0].Id;
        var b = competition.Entries[1].Id;
        var c = competition.Entries[2].Id;
        stage.ReplaceManualEntries([a, b, c], _clock);

        var over = CompetitionFlowAnalyzer.AnalyzeCapacity([stage]);
        over.Should().Contain(d => d.Code == CompetitionFlowAnalyzer.OverCapacityEdge);
        over.Should().NotContain(d => d.Code == CompetitionFlowAnalyzer.PopulationShortfall);

        stage.ReplaceManualEntries([a], _clock);
        var shortfall = CompetitionFlowAnalyzer.AnalyzeCapacity([stage]);
        shortfall.Should().Contain(d => d.Code == CompetitionFlowAnalyzer.PopulationShortfall);
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.PopulationShortfall).Should().BeFalse();
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.OverCapacityEdge).Should().BeFalse();
    }

    [Fact]
    public void AnalyzeCapacity_detects_over_extraction()
    {
        var competition = CreateCompetition.Execute("Extract", _clock);
        var source = Stage.Create(
            competition.Id,
            new StageName("Groups"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        var dest = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(source.Id, _clock);
        competition.AddStage(dest.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);
        source.SetPlacesPerGroup(2);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Top, 4),
                    PathDestination.ForPopulation(dest.Id))
            ]),
            _clock);

        var capacity = CompetitionFlowAnalyzer.AnalyzeCapacity([source, dest]);

        capacity.Should().Contain(d =>
            d.Code == CompetitionFlowAnalyzer.OverExtraction && d.StageId == source.Id.Value);
    }

    [Fact]
    public void AnalyzeCapacity_detects_per_group_over_extraction_when_paths_cumulate_on_one_group()
    {
        var competition = CreateCompetition.Execute("CumulativeGroupExtract", _clock);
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
        var target = source.AddGroup("B", 3, _clock);
        source.AddGroup("A", 4, _clock);
        source.AddMatchday(1, _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(target.Id),
                    new QualificationSelection(SelectionMode.Top, 2),
                    PathDestination.ForPopulation(dest.Id)),
                new QualificationPath(
                    2,
                    QualificationSource.FromGroup(target.Id),
                    new QualificationSelection(SelectionMode.Bottom, 2),
                    PathDestination.ForPopulation(dest.Id))
            ]),
            _clock);

        var capacity = CompetitionFlowAnalyzer.AnalyzeCapacity([source, dest]);

        capacity.Should().Contain(d =>
            d.Code == CompetitionFlowAnalyzer.OverExtraction && d.StageId == source.Id.Value);
    }

    [Fact]
    public void AnalyzeCapacity_detects_across_groups_over_extraction_when_too_few_groups_hold_position()
    {
        var competition = CreateCompetition.Execute("AcrossHet", _clock);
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
        source.AddGroup("A", 5, _clock);
        source.AddGroup("B", 4, _clock);
        source.AddGroup("C", 3, _clock);
        source.AddMatchday(1, _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.AcrossGroups(4),
                    new QualificationSelection(SelectionMode.Top, 2),
                    PathDestination.ForPopulation(dest.Id))
            ]),
            _clock);
        source.SetGroupCapacity(source.Groups[1].Id, 3, 0);

        var capacity = CompetitionFlowAnalyzer.AnalyzeCapacity([source, dest]);

        capacity.Should().Contain(d =>
            d.Code == CompetitionFlowAnalyzer.OverExtraction && d.StageId == source.Id.Value);
    }

    [Fact]
    public void AnalyzeCapacity_emits_SourcePopulationShortfall_when_outbound_exceeds_available_not_places()
    {
        var competition = CreateCompetition.Execute("SourceShortfall", _clock);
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
        source.AddGroup("A", _clock);
        source.AddGroup("B", _clock);
        source.AddGroup("C", _clock);
        source.AddGroup("D", _clock);
        source.SetPlacesPerGroup(2);
        source.AddMatchday(1, _clock);
        var e1 = competition.AddEntry(TeamId.New(), "E1", _clock).Id;
        var e2 = competition.AddEntry(TeamId.New(), "E2", _clock).Id;
        source.ReplaceManualEntries([e1, e2], _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Top, 4),
                    PathDestination.ForPopulation(dest.Id))
            ]),
            _clock);

        var capacity = CompetitionFlowAnalyzer.AnalyzeCapacity([source, dest], 2);

        capacity.Should().Contain(d =>
            d.Code == CompetitionFlowAnalyzer.SourcePopulationShortfall && d.StageId == source.Id.Value);
        capacity.Should().NotContain(d =>
            d.Code == CompetitionFlowAnalyzer.OverExtraction && d.StageId == source.Id.Value);
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.SourcePopulationShortfall).Should()
            .BeFalse();
    }

    [Fact]
    public void AnalyzeResult_emits_authored_award_unreachable_when_source_pair_missing()
    {
        var competition = CreateCompetition.Execute("Result", _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Final"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("F", _clock);
        stage.AddSlot("F-A");
        stage.AddSlot("F-B");
        stage.ReplaceBracketPairs([new BracketPair("FINAL", "F-A", "F-B")]);
        stage.ReplaceFinalRankingRules(
            new FinalRankingRules(
            [
                new FinalRankingPath("FINAL", ProgressionOutcome.Winner, 1)
            ]),
            _clock);

        // Form can later drop the confrontation while award paths remain authored.
        stage.ClearBracketPairs();

        var result = CompetitionFlowAnalyzer.AnalyzeResult([stage]);

        result.Should().Contain(d => d.Code == CompetitionFlowAnalyzer.AuthoredAwardUnreachable);
        result.Should().Contain(d => d.Code == CompetitionFlowAnalyzer.ExpectedRankUnreachable);
        CompetitionFlowAnalyzer.AnalyzeExecution([stage]).Should().BeEmpty();
        CompetitionFlowAnalyzer.IsPrepareGateIssue(CompetitionFlowAnalyzer.AuthoredAwardUnreachable)
            .Should().BeFalse();
        CompetitionFlowAnalyzer.IsStructureGraphGateIssue(CompetitionFlowAnalyzer.AuthoredAwardUnreachable)
            .Should().BeFalse();
    }

    [Fact]
    public void AnalyzeResult_does_not_flag_competition_ranks_above_local_places_n()
    {
        var competition = CreateCompetition.Execute("Bronze", _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Petite finale"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("B", _clock);
        stage.AddSlot("B-A");
        stage.AddSlot("B-B");
        stage.ReplaceBracketPairs([new BracketPair("BRONZE", "B-A", "B-B")]);
        stage.ReplaceFinalRankingRules(
            new FinalRankingRules(
            [
                new FinalRankingPath("BRONZE", ProgressionOutcome.Winner, 3),
                new FinalRankingPath("BRONZE", ProgressionOutcome.Loser, 4)
            ]),
            _clock);

        var result = CompetitionFlowAnalyzer.AnalyzeResult([stage]);

        result.Should().BeEmpty();
    }

    [Fact]
    public void AnalyzeResult_treats_bracket_pair_as_sufficient_without_fixture()
    {
        var competition = CreateCompetition.Execute("Pair only", _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Finale"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("F", _clock);
        stage.AddSlot("F-A");
        stage.AddSlot("F-B");
        stage.ReplaceBracketPairs([new BracketPair("FINAL", "F-A", "F-B")]);
        stage.ReplaceFinalRankingRules(
            new FinalRankingRules(
            [
                new FinalRankingPath("FINAL", ProgressionOutcome.Winner, 1),
                new FinalRankingPath("FINAL", ProgressionOutcome.Loser, 2)
            ]),
            _clock);

        stage.Rounds[0].Fixtures.Should().BeEmpty();
        CompetitionFlowAnalyzer.AnalyzeResult([stage]).Should().BeEmpty();
    }

    [Fact]
    public void Assemble_projects_capacity_gates_without_StructureGraphInvalid()
    {
        var competition = CreateCompetition.Execute("Cap ready", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);
        competition.AddEntry(TeamId.New(), "C", _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("QF", _clock);
        stage.AddSlot("S1");
        stage.AddSlot("S2");
        stage.ReplaceManualEntries(
            [competition.Entries[0].Id, competition.Entries[1].Id, competition.Entries[2].Id],
            _clock);
        stage.AssignEntryToSlot("S1", competition.Entries[0].Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("S2", competition.Entries[1].Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        view.Stages.Single().StructureIssues.Should().Contain(StructureViewAssembler.IssueOverCapacityEdge);
        view.Readiness.Blockers.Should().Contain(StructureViewAssembler.BlockerOverCapacityEdge);
        view.Readiness.Blockers.Should().NotContain(StructureViewAssembler.BlockerStructureGraphInvalid);
    }

    private Stage CreateLinkedStage(Competition competition, string name)
    {
        var stage = Stage.Create(
            competition.Id,
            new StageName(name),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddGroup(name, _clock);
        stage.AddMatchday(1, _clock);
        return stage;
    }

    private void WirePopulationQualification(Stage source, Stage destination, int position) =>
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, position),
                    PathDestination.ForPopulation(destination.Id))
            ]),
            _clock);
}
