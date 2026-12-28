// -----------------------------------------------------------------------
// <copyright file="CupTreeReplacementProgressionTests.cs" company="Stéphane ANDRE">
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
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CupTreeReplacementProgressionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    public void ReplaceCupShape_is_refused_while_the_stage_has_progressions(int roundCount, bool thirdPlace)
    {
        var (competition, source, destination) = CreateTree(StructureIntent.CupTree(8, 3, false));
        Route(competition, source, [source, destination], Intent(source, 1, 3, ProgressionOutcome.Winner, destination));
        var roundIds = source.Rounds.Select(round => round.Id).ToArray();
        var rules = source.Regulation.ProgressionRules;

        var act = () => ReplaceCupShape.Execute(competition, source, roundCount, thirdPlace, _clock, [source, destination]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CupTreeHasProgressions);
        source.Rounds.Select(round => round.Id).Should().Equal(roundIds);
        source.Regulation.ProgressionRules.Should().Be(rules);
    }

    [Fact]
    public void ReplaceCupShape_with_the_same_shape_leaves_a_tree_with_progressions_untouched()
    {
        var (competition, source, destination) = CreateTree(StructureIntent.CupTree(8, 3, false));
        Route(competition, source, [source, destination], Intent(source, 1, 3, ProgressionOutcome.Winner, destination));
        var roundIds = source.Rounds.Select(round => round.Id).ToArray();

        ReplaceCupShape.Execute(competition, source, 3, false, _clock, [source, destination]);

        source.Rounds.Select(round => round.Id).Should().Equal(roundIds);
    }

    [Fact]
    public void ReplaceCupShape_is_allowed_once_progressions_are_cleared()
    {
        var (competition, source, destination) = CreateTree(StructureIntent.CupTree(8, 3, false));
        Route(competition, source, [source, destination], Intent(source, 1, 3, ProgressionOutcome.Winner, destination));
        Route(competition, source, [source, destination]);

        ReplaceCupShape.Execute(competition, source, 4, false, _clock, [source, destination]);

        source.CupShape!.RoundCount.Should().Be(4);
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(8, 2)]
    public void Rebuild_of_another_tree_is_refused_while_the_stage_has_progressions(int confrontations, int roundCount)
    {
        var (competition, source, destination) = CreateTree(StructureIntent.CupTree(8, 3, false));
        Route(competition, source, [source, destination], Intent(source, 1, 3, ProgressionOutcome.Winner, destination));
        var slotKeys = source.Slots.Select(slot => slot.SlotKey).ToArray();

        var act = () => Rebuild(competition, source, StructureIntent.CupTree(confrontations, roundCount, false), [source, destination]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CupTreeHasProgressions);
        source.Slots.Select(slot => slot.SlotKey).Should().Equal(slotKeys);
    }

    [Fact]
    public void Rebuild_of_the_same_tree_keeps_rounds_and_progressions()
    {
        var (competition, source, destination) = CreateTree(StructureIntent.CupTree(8, 3, false));
        Route(competition, source, [source, destination], Intent(source, 1, 3, ProgressionOutcome.Winner, destination));
        var roundIds = source.Rounds.Select(round => round.Id).ToArray();
        var rules = source.Regulation.ProgressionRules;

        var impact = Rebuild(competition, source, StructureIntent.CupTree(8, 3, false), [source, destination]);

        impact.ClearedRounds.Should().Be(0);
        source.Rounds.Select(round => round.Id).Should().Equal(roundIds);
        source.Regulation.ProgressionRules.Should().Be(rules);
    }

    [Fact]
    public void RemoveCompetitionStage_keeps_the_intents_that_do_not_target_the_removed_stage()
    {
        var (competition, source, kept) = CreateTree(StructureIntent.CupTree(4, 2, false));
        var removed = AddCompetitionStage.Execute(competition, StructureIntent.Cup(8), _clock);
        Stage[] stages = [source, kept, removed];
        Route(
            competition,
            source,
            stages,
            Intent(source, 1, 2, ProgressionOutcome.Winner, kept),
            Intent(source, 2, 1, ProgressionOutcome.Loser, removed));
        var keptIntent = source.Regulation.ProgressionRules!.Intents.Single(i => i.DestinationStageId == kept.Id);

        var result = RemoveCompetitionStage.Execute(competition, removed, stages, _clock);

        result.ScrubbedProgressionPaths.Should().Be(4);
        source.Regulation.ProgressionRules!.Intents.Should().Equal(keptIntent);
        source.Regulation.ProgressionRules.Paths.Should().HaveCount(2);
    }

    [Fact]
    public void Rebuild_of_a_destination_removes_only_the_intents_that_target_its_places()
    {
        var (competition, source, population) = CreateTree(StructureIntent.CupTree(4, 2, false));
        var places = AddCompetitionStage.Execute(competition, StructureIntent.Cup(8), _clock);
        Stage[] stages = [source, population, places];
        Route(
            competition,
            source,
            stages,
            Intent(source, 1, 2, ProgressionOutcome.Winner, places, "S1", "S2"),
            Intent(source, 2, 2, ProgressionOutcome.Loser, population));
        var keptIntent = source.Regulation.ProgressionRules!.Intents.Single(i => i.DestinationStageId == population.Id);

        Rebuild(competition, places, StructureIntent.Cup(16), stages);

        source.Regulation.ProgressionRules!.Intents.Should().Equal(keptIntent);
        source.Regulation.ProgressionRules.Paths.Should().OnlyContain(path => path.Destination.StageId == population.Id);
    }

    [Fact]
    public void Structure_read_shows_every_counted_path_of_intents_that_no_longer_match_the_tree()
    {
        var (competition, source, destination) = CreateTree(StructureIntent.CupTree(8, 3, false));
        CompetitionStructure.Create(competition, [source, destination]).ReplaceProgressionRules(
            source,
            ProgressionRules.FromPersisted(
                [new ProgressionIntent(IntentId.New(), 1, RoundId.New(), ProgressionOutcome.Winner, destination.Id)],
                [
                    new ProgressionPath("T3-P1", ProgressionOutcome.Winner, PathDestination.ForPopulation(destination.Id)),
                    new ProgressionPath("T3-P2", ProgressionOutcome.Winner, PathDestination.ForPopulation(destination.Id))
                ]),
            _clock);
        Stage[] stages = [source, destination];

        var view = StructureViewAssembler.Assemble(
            competition,
            stages,
            stages.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>());

        var shown = view.Stages.Single(stage => stage.StageId == source.Id.Value).ProgressionIntents!;
        shown.Sum(intent => intent.ExpandedPathCount).Should().Be(2);
        view.Stages.Single(stage => stage.StageId == destination.Id.Value).InboundPopulationCount.Should().Be(2);
    }

    [Fact]
    public void Clearing_one_place_removes_the_whole_intent_that_fed_it()
    {
        var (competition, source, population) = CreateTree(StructureIntent.CupTree(4, 2, false));
        var places = AddCompetitionStage.Execute(competition, StructureIntent.Cup(8), _clock);
        Stage[] stages = [source, population, places];
        Route(
            competition,
            source,
            stages,
            Intent(source, 1, 2, ProgressionOutcome.Winner, places, "S1", "S2"),
            Intent(source, 2, 2, ProgressionOutcome.Loser, population));

        CompetitionStructure.Create(competition, stages).ClearInboundProgressionSlotTargets(places, ["S1"], _clock);

        source.Regulation.ProgressionRules!.Intents.Should().ContainSingle()
            .Which.DestinationStageId.Should().Be(population.Id);
        source.Regulation.ProgressionRules.Paths.Should().OnlyContain(path => path.Destination.StageId == population.Id);
    }

    [Fact]
    public void Rebuild_of_a_single_round_cup_with_progressions_only_accepts_the_same_bracket_size()
    {
        var (competition, source, destination) = CreateTree(StructureIntent.Cup(8));
        var round = source.Rounds.Count > 0 ? source.Rounds[0] : source.AddRound("Round", _clock);
        Route(
            competition,
            source,
            [source, destination],
            new ProgressionIntentSpec(null, 1, round.Id, ProgressionOutcome.Winner, destination.Id));

        Rebuild(competition, source, StructureIntent.Cup(8), [source, destination]);
        var act = () => Rebuild(competition, source, StructureIntent.Cup(16), [source, destination]);

        source.Rounds.Should().Contain(candidate => candidate.Id == round.Id);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CupTreeHasProgressions);
    }

    [Fact]
    public void Inconsistent_progressions_are_read_from_their_paths_and_can_be_cleared()
    {
        var (competition, source, destination) = CreateTree(StructureIntent.CupTree(8, 3, false));
        var finalRound = source.Rounds.Single(round => round.CupTreeRoundNumber == 3);
        Stage[] stages = [source, destination];
        CompetitionStructure.Create(competition, stages).ReplaceProgressionRules(
            source,
            ProgressionRules.FromPersisted(
                [new ProgressionIntent(IntentId.New(), 1, finalRound.Id, ProgressionOutcome.Loser, destination.Id)],
                [new ProgressionPath("P1", ProgressionOutcome.Loser, PathDestination.ForPopulation(destination.Id))]),
            _clock);

        var view = StructureViewAssembler.Assemble(
            competition,
            stages,
            stages.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>());
        Route(competition, source, stages);

        view.Stages.Single(stage => stage.StageId == source.Id.Value).ProgressionIntents!
            .Sum(intent => intent.ExpandedPathCount).Should().Be(1);
        source.Regulation.ProgressionRules.Should().BeNull();
    }

    private static ProgressionIntentSpec Intent(
        Stage source,
        int order,
        int cupTreeRoundNumber,
        ProgressionOutcome outcome,
        Stage destination,
        params string[] slotKeys) =>
        new(
            null,
            order,
            source.Rounds.Single(round => round.CupTreeRoundNumber == cupTreeRoundNumber).Id,
            outcome,
            destination.Id,
            slotKeys.Length == 0 ? null : slotKeys);

    private (Competition Competition, Stage Source, Stage Destination) CreateTree(StructureIntent intent)
    {
        var competition = CreateCompetition.Execute("Tree replacement", _clock);
        var source = ConfigureStructure.Execute(competition, null, intent, _clock, [], TestStageDraws.Empty).Stage;
        var destination = AddCompetitionStage.Execute(competition, StructureIntent.Cup(8), _clock);
        return (competition, source, destination);
    }

    private void Route(
        Competition competition,
        Stage source,
        IReadOnlyList<Stage> stages,
        params ProgressionIntentSpec[] intents) =>
        ReplaceStageProgressionRules.Execute(source, intents, _clock, competition, stages, TestStageDraws.Empty);

    private StructureRebuildImpact Rebuild(
        Competition competition,
        Stage stage,
        StructureIntent intent,
        IReadOnlyList<Stage> stages) =>
        StructureSkeleton.Rebuild(competition, stage, new StageDraws(stage.Id), intent, _clock, stages);
}
