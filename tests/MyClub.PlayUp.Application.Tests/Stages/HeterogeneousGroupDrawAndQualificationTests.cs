// -----------------------------------------------------------------------
// <copyright file="HeterogeneousGroupDrawAndQualificationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class HeterogeneousGroupDrawAndQualificationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(new[] { 4, 4, 3 }, 4)]
    [InlineData(new[] { 4, 4, 5 }, 5)]
    [InlineData(new[] { 4, 4, 4 }, 4)]
    public void Draw_pipeline_resolves_heterogeneous_and_uniform_groups(int[] capacities, int pots)
    {
        var (competition, stage, ids) = OpenDrawable(capacities, pots);

        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Group, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group),
            [stage]);
        var generated = GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            groupTargets: [.. stage.Groups.Select(group => group.Id)],
            seed: 17);

        generated.IsResolved.Should().BeTrue();
        AssertDrawRespectsCapacities(stage, stage.GetDraw(draw.Id), capacities);
        ids.Should().HaveCount(capacities.Sum());
        competition.Should().NotBeNull();
    }

    [Fact]
    public void Draw_pipeline_respects_max_same_association_on_four_four_three()
    {
        var (competition, stage, ids) = OpenDrawable([4, 4, 3], 4);
        var shared = AssociationId.New();
        var associationMap = ids.ToDictionary(id => id, _ => AssociationId.New());
        associationMap[ids[0]] = shared;
        associationMap[ids[3]] = shared;
        associationMap[ids[6]] = shared;
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            new DrawRules(
                DrawMode.Random,
                potRules: new PotRules(4),
                constraints: [DrawConstraint.MaxSameAssociationPerGroup(1)]),
            _clock);

        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Group, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group),
            [stage]);
        var generated = GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            groupTargets: [.. stage.Groups.Select(group => group.Id)],
            constraintContext: new DrawConstraintContext(null, null, associationMap),
            seed: 19);

        generated.IsResolved.Should().BeTrue();
        AssertDrawRespectsCapacities(stage, stage.GetDraw(draw.Id), [4, 4, 3]);
        foreach (var group in stage.GetDraw(draw.Id).Resolution.GroupResults.GroupBy(row => row.GroupId))
        {
            group.Select(row => associationMap[row.EntryId]).Should().OnlyHaveUniqueItems();
        }

        stage.GetDraw(draw.Id).Resolution.GroupResults
            .Where(row => associationMap[row.EntryId].Equals(shared))
            .Select(row => row.GroupId)
            .Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Draw_pipeline_returns_no_solution_when_four_teams_share_an_association_on_four_four_three()
    {
        var (competition, stage, ids) = OpenDrawable([4, 4, 3], 4);
        var shared = AssociationId.New();
        var associationMap = ids.ToDictionary(id => id, _ => AssociationId.New());
        associationMap[ids[0]] = shared;
        associationMap[ids[3]] = shared;
        associationMap[ids[6]] = shared;
        associationMap[ids[9]] = shared;
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            new DrawRules(
                DrawMode.Random,
                potRules: new PotRules(4),
                constraints: [DrawConstraint.MaxSameAssociationPerGroup(1)]),
            _clock);

        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Group, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group),
            [stage]);
        var generated = GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            groupTargets: [.. stage.Groups.Select(group => group.Id)],
            constraintContext: new DrawConstraintContext(null, null, associationMap),
            seed: 19);

        generated.IsNoSolution.Should().BeTrue();
        generated.IsResolved.Should().BeFalse();
    }

    [Fact]
    public void Draw_pipeline_returns_no_solution_when_pot_five_collides_on_four_four_five()
    {
        var (competition, stage, ids) = OpenDrawable([4, 4, 5], 5);
        var pots = GroupDrawPots.Compute(ids, [4, 4, 5]);
        var potFive = ids.Single(id => pots[id] == 5);
        var shared = AssociationId.New();
        var associationMap = ids.ToDictionary(id => id, _ => AssociationId.New());
        associationMap[ids[0]] = shared;
        associationMap[potFive] = shared;
        stage.AssignEntryToGroup(stage.Groups[2].Id, ids[0]);
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            new DrawRules(
                DrawMode.Random,
                potRules: new PotRules(5),
                constraints: [DrawConstraint.MaxSameAssociationPerGroup(1)]),
            _clock);

        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Group, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group),
            [stage]);
        var generated = GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            groupTargets: [.. stage.Groups.Select(group => group.Id)],
            constraintContext: new DrawConstraintContext(null, null, associationMap),
            seed: 13);

        generated.IsNoSolution.Should().BeTrue();
        generated.IsResolved.Should().BeFalse();
    }

    [Fact]
    public void Draw_pipeline_keeps_fixed_placements_on_heterogeneous_groups()
    {
        var (_, stage, ids) = OpenDrawable([4, 4, 3], 4);
        stage.AssignEntryToGroup(stage.Groups[0].Id, ids[0]);
        stage.AssignEntryToGroup(stage.Groups[2].Id, ids[1]);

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
            groupTargets: [.. stage.Groups.Select(group => group.Id)],
            seed: 5).IsResolved.Should().BeTrue();

        var resolution = stage.GetDraw(draw.Id).Resolution.GroupResults;
        resolution.Should().Contain(row => row.EntryId.Equals(ids[0]) && row.GroupId.Equals(stage.Groups[0].Id));
        resolution.Should().Contain(row => row.EntryId.Equals(ids[1]) && row.GroupId.Equals(stage.Groups[2].Id));
        AssertDrawRespectsCapacities(stage, stage.GetDraw(draw.Id), [4, 4, 3]);
    }

    [Fact]
    public void Draw_launch_refuses_reserved_inbound_feeds_on_heterogeneous_groups()
    {
        var competition = CreateCompetition.Execute("HetFeed", _clock);
        var ids = Enumerable.Range(0, 11)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var source = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2), _clock);
        var destination = AddCompetitionStage.Execute(competition, StructureIntent.Groups([4, 4, 3]), _clock);
        destination.ReplaceAffectationAuthoring(ids, _clock);
        ReplaceStageDrawRules.Execute(
            destination,
            destination.DrawsOf(),
            competition,
            new DrawRules(DrawMode.Random, potRules: new PotRules(4)),
            _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(source.Groups[0].Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForGroup(destination.Id, destination.Groups[2].Id))
            ]),
            _clock);

        var decision = GroupDrawLaunchRules.Evaluate(destination, [source, destination]);

        decision.IsAllowed.Should().BeFalse();
        decision.Code.Should().Be(ApplicationErrorCodes.DrawGroupSeatsReservedByInboundFeed);
        decision.Reasons.Should().ContainSingle()
            .Which.Should().Be($"group:{destination.Groups[2].Id.Value:D}:reserved:1");
    }

    [Fact]
    public void ReplaceQualificationRules_enforces_heterogeneous_rank_bounds()
    {
        var competition = CreateCompetition.Execute("QualBounds", _clock);
        var source = AddCompetitionStage.Execute(competition, StructureIntent.Groups([5, 3]), _clock);
        var dest = AddCompetitionStage.Execute(competition, StructureIntent.Championship("KO"), _clock);
        var large = source.Groups[0];
        var small = source.Groups[1];

        ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [
                Intent(1, QualificationIntentSourceKind.SingleGroup, 1, 5, dest.Id, large.Id)
            ],
            _clock,
            [source, dest]);
        source.Regulation.QualificationRules.Should().NotBeNull();

        var singleTooHigh = () => ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [Intent(1, QualificationIntentSourceKind.SingleGroup, 1, 4, dest.Id, small.Id)],
            _clock,
            [source, dest]);
        singleTooHigh.Should().Throw<DomainException>().Which.Code.Should()
            .Be(RulesErrorCodes.QualificationGroupCapacityInvalid);

        var eachTooHigh = () => ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [Intent(1, QualificationIntentSourceKind.EachGroup, 1, 4, dest.Id)],
            _clock,
            [source, dest]);
        eachTooHigh.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.QualificationGroupCapacityInvalid);

        ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [Intent(1, QualificationIntentSourceKind.EachGroup, 1, 3, dest.Id)],
            _clock,
            [source, dest]);

        var across = CreateCompetition.Execute("QualAcross", _clock);
        var acrossSource = AddCompetitionStage.Execute(across, StructureIntent.Groups([5, 4, 3]), _clock);
        var acrossDest = AddCompetitionStage.Execute(across, StructureIntent.Championship("KO"), _clock);

        ReplaceStageQualificationRules.Execute(
            acrossSource,
            acrossSource.DrawsOf(),
            [AcrossIntent(1, 4, 1, 2, acrossDest.Id)],
            _clock,
            [acrossSource, acrossDest]);

        var acrossTooFew = () => ReplaceStageQualificationRules.Execute(
            acrossSource,
            acrossSource.DrawsOf(),
            [AcrossIntent(1, 4, 1, 3, acrossDest.Id)],
            _clock,
            [acrossSource, acrossDest]);
        acrossTooFew.Should().Throw<DomainException>().Which.Code.Should()
            .Be(RulesErrorCodes.QualificationGroupCapacityInvalid);

        var acrossTooHigh = () => ReplaceStageQualificationRules.Execute(
            acrossSource,
            acrossSource.DrawsOf(),
            [AcrossIntent(1, 6, 1, 1, acrossDest.Id)],
            _clock,
            [acrossSource, acrossDest]);
        acrossTooHigh.Should().Throw<DomainException>().Which.Code.Should()
            .Be(RulesErrorCodes.QualificationGroupCapacityInvalid);

        var expanderPaths = QualificationPathExpander.Materialize(
            [
                new QualificationIntent(
                    IntentId.New(),
                    1,
                    QualificationIntentSourceKind.EachGroup,
                    1,
                    3,
                    dest.Id)
            ],
            [.. source.Groups.Select(group => group.Id)]);
        expanderPaths.Should().HaveCount(6);
        CompetitionFlowAnalyzer.AnalyzeCapacity([source, dest])
            .Should().NotContain(item => item.Code == CompetitionFlowAnalyzer.OverExtraction);
    }

    [Fact]
    public void AcrossGroups_best_third_on_four_four_five_ranks_raw_cumulative_without_unresolved()
    {
        var scenario = BuildFilledGroups([4, 4, 5]);
        var dest = Stage.Create(
            scenario.Competition.Id,
            new StageName("KO"),
            SampleRegulations.Standard(),
            _clock);
        scenario.Competition.AddStage(dest.Id, _clock);
        scenario.Stage.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.AcrossGroups(3),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(dest.Id)),
                new QualificationPath(
                    2,
                    QualificationSource.AcrossGroups(3),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForPopulation(dest.Id)),
                new QualificationPath(
                    3,
                    QualificationSource.AcrossGroups(3),
                    new QualificationSelection(SelectionMode.Position, 3),
                    PathDestination.ForPopulation(dest.Id))
            ]),
            _clock);

        var derived = CrossGroupStandingAssembler.Build(
            scenario.Stage.Groups,
            scenario.Standings,
            3,
            scenario.Matches,
            scenario.Stage.Regulation.StandingRules.OrThrow(),
            []);
        derived.Rows.Should().HaveCount(3);

        var applied = ApplyQualification.Execute(
            scenario.Stage,
            null,
            scenario.Standings,
            scenario.Matches,
            [scenario.Stage, dest],
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);

        applied.Should().HaveCount(3);
        dest.CompositionEntries.Should().HaveCount(3);
        applied.Select(row => row.EntryId).Should().BeEquivalentTo(derived.Rows.Select(row => row.EntryId));
        StructureViewAssembler.Assemble(scenario.Competition, [scenario.Stage, dest], new[] { scenario.Stage, dest }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>())
            .Stages.Single(item => item.StageId == scenario.Stage.Id.Value)
            .HasHeterogeneousGroupCapacities.Should().BeTrue();
    }

    [Fact]
    public void AcrossGroups_position_four_on_three_and_five_uses_only_the_eligible_group()
    {
        var scenario = BuildFilledGroups([3, 5]);
        var dest = Stage.Create(
            scenario.Competition.Id,
            new StageName("KO"),
            SampleRegulations.Standard(),
            _clock);
        scenario.Competition.AddStage(dest.Id, _clock);
        scenario.Stage.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.AcrossGroups(4),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(dest.Id))
            ]),
            _clock);

        var derived = CrossGroupStandingAssembler.Build(
            scenario.Stage.Groups,
            scenario.Standings,
            4,
            scenario.Matches,
            scenario.Stage.Regulation.StandingRules.OrThrow(),
            []);
        derived.Rows.Should().ContainSingle();
        derived.EntryAt(1).Should().Be(scenario.Standings[scenario.Stage.Groups[1].Id].EntryAt(4));

        var applied = ApplyQualification.Execute(
            scenario.Stage,
            null,
            scenario.Standings,
            scenario.Matches,
            [scenario.Stage, dest],
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);

        applied.Should().ContainSingle()
            .Which.EntryId.Should().Be(derived.EntryAt(1)!.Value);
        dest.CompositionEntries.Should().ContainSingle()
            .Which.EntryId.Should().Be(derived.EntryAt(1)!.Value);
    }

    private static void AssertDrawRespectsCapacities(Stage stage, Draw draw, int[] capacities)
    {
        var pots = draw.Inputs!.PotMembership!.Pots;
        for (var index = 0; index < stage.Groups.Count; index++)
        {
            var group = stage.Groups[index];
            var placed = draw.Resolution.GroupResults.Where(row => row.GroupId.Equals(group.Id)).ToArray();
            placed.Should().HaveCount(capacities[index]);
            placed.Select(row => pots[row.EntryId]).Should().BeEquivalentTo(Enumerable.Range(1, capacities[index]));
        }
    }

    private static QualificationIntentSpec Intent(
        int order,
        QualificationIntentSourceKind kind,
        int from,
        int to,
        StageId destination,
        GroupId? groupId = null) =>
        new(Guid.NewGuid(), order, kind, from, to, destination.Value, groupId?.Value);

    private static QualificationIntentSpec AcrossIntent(
        int order,
        int position,
        int from,
        int to,
        StageId destination) =>
        new(
            Guid.NewGuid(),
            order,
            QualificationIntentSourceKind.AcrossGroups,
            from,
            to,
            destination.Value,
            AcrossGroupsPosition: position);

    private (Competition Competition, Stage Stage, EntryId[] Ids) OpenDrawable(int[] capacities, int pots)
    {
        var competition = CreateCompetition.Execute($"Draw-{string.Join('-', capacities)}-{Guid.NewGuid():N}", _clock);
        var ids = Enumerable.Range(0, capacities.Sum())
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(capacities),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceAffectationAuthoring(ids, _clock);
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            new DrawRules(DrawMode.Random, potRules: new PotRules(pots)),
            _clock);
        return (competition, stage, ids);
    }

    private FilledScenario BuildFilledGroups(int[] capacities)
    {
        var competition = Competition.Create(
            new CompetitionName($"Fill-{string.Join('-', capacities)}"),
            SampleRegulations.Standard(),
            _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(stage.Id, _clock);
        var matches = new List<Match>();
        var standings = new Dictionary<GroupId, Standing>();
        for (var index = 0; index < capacities.Length; index++)
        {
            var group = stage.AddGroup(((char)('A' + index)).ToString(), capacities[index], _clock);
            var entries = Enumerable.Range(0, capacities[index])
                .Select(team => competition.AddEntry(TeamId.New(), $"G{index}T{team}", _clock).Id)
                .ToArray();
            foreach (var entry in entries)
            {
                stage.AssignEntryToGroup(group.Id, entry);
            }

            matches.AddRange(BuildRoundRobin(stage, entries, index));
            standings[group.Id] = CalculateStanding.Execute(
                entries,
                matches,
                stage.Regulation.StandingRules.OrThrow(),
                []);
        }

        return new FilledScenario(competition, stage, standings, matches);
    }

    private List<Match> BuildRoundRobin(Stage stage, EntryId[] entries, int goalOffset)
    {
        var matches = new List<Match>();
        for (var i = 0; i < entries.Length; i++)
        {
            for (var j = i + 1; j < entries.Length; j++)
            {
                var match = Match.Create(stage.CompetitionId, stage.Id, entries[i], entries[j], _clock);
                match.Start(_clock);
                match.Finish(
                    new MatchResult(ResultType.Played, new Score(entries.Length - i + goalOffset, 0)),
                    _clock);
                matches.Add(match);
            }
        }

        return matches;
    }

    private sealed record FilledScenario(
        Competition Competition,
        Stage Stage,
        Dictionary<GroupId, Standing> Standings,
        List<Match> Matches);
}
