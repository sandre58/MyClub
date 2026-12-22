// -----------------------------------------------------------------------
// <copyright file="CupShapeRegulationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class CupShapeRegulationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 21, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ReplaceProgressionRules_rejects_winner_exit_from_third_place_confrontation()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        var shape = CupShape.Create(8, 4, true);
        CompetitionStructureFixture.MaterializeCupTree(stage, shape, _clock, [stage]);
        var act = () => CompetitionStructureFixture.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("PF-P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(StageId.New()))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionThirdPlaceExitForbidden);
    }

    [Fact]
    public void RemoveFixture_rejects_when_cup_tree_running()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(4, 2, false), _clock, [stage]);
        foreach (var slot in stage.Slots)
        {
            stage.ApplyResolvedEntry(slot.SlotKey, EntryId.New(), _clock, ResolutionProvenance.NonVerifiee());
        }

        var round = stage.Rounds.Single(round => round.CupTreeRoundNumber == 1);
        var pair = stage.BracketPairs.First(pair => pair.RoundNumber == 1);
        var fixture = stage.AddFixture(round.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var act = () => stage.RemoveFixture(fixture.Id, _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
    }

    [Fact]
    public void MaterializeCupTree_rejects_when_matches_attached()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "A", "B", "P1");
        stage.AttachMatch(fixture.Id, MatchId.New(), 1, _clock);

        var act = () => CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(4, 2, false), _clock, [stage]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_loser_exit_from_third_place_confrontation()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        var shape = CupShape.Create(8, 4, true);
        CompetitionStructureFixture.MaterializeCupTree(stage, shape, _clock, [stage]);
        var act = () => CompetitionStructureFixture.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("PF-P1",
                    ProgressionOutcome.Loser,
                    PathDestination.ForPopulation(StageId.New()))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionThirdPlaceExitForbidden);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_winner_exit_from_intermediate_round_two_pair_on_four_by_three_tree()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(4, 3, false), _clock, [stage]);
        var peer = StageId.New();

        var act = () => CompetitionStructureFixture.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("T2-P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(peer))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionRulesInvalid);
    }

    [Fact]
    public void ReplaceProgressionRules_accepts_winner_exit_from_terminal_round_two_pair_on_four_by_two_tree()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(4, 2, false), _clock, [stage]);
        var peer = StageId.New();

        var act = () => CompetitionStructureFixture.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("T2-P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(peer))
            ]),
            _clock,
            [stage]);

        act.Should().NotThrow();
    }

    [Fact]
    public void ReplaceProgressionRules_accepts_winner_exit_from_terminal_round_three_pair_on_four_by_three_tree()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(4, 3, false), _clock, [stage]);
        var peer = StageId.New();
        var terminalPair = stage.BracketPairs.First(p => p is { IsThirdPlace: false, RoundNumber: 3 });

        var act = () => CompetitionStructureFixture.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath(
                    terminalPair.PairKey,
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(peer))
            ]),
            _clock,
            [stage]);

        act.Should().NotThrow();
    }

    [Fact]
    public void AssignEntryToSlot_rejects_non_entry_round_on_cup_tree()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(4, 2, false), _clock, [stage]);
        var entry = EntryId.New();
        stage.ReplaceAffectationAuthoring([entry], _clock);

        var act = () => stage.AssignEntryToSlot("T2-S1", entry, CompetitionStructureFixture.For(stage, [stage]), _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }
}
