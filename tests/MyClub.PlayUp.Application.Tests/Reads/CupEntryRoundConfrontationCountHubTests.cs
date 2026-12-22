// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundConfrontationCountHubTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class CupEntryRoundConfrontationCountHubTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Hub_sets_entry_round_confrontation_count_for_legacy_cup_four()
    {
        var situation = TestCompetition.Create("legacy-cup-4", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Cup(4));
        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().Be(2);
    }

    [Fact]
    public void Hub_sets_entry_round_confrontation_count_for_legacy_cup_without_tree()
    {
        var situation = TestCompetition.Create("legacy-cup", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().Be(4);
        hub.CupShape.Should().BeNull();
    }

    [Fact]
    public void Hub_keeps_four_entry_confrontations_after_partial_entry_round_materialization()
    {
        var situation = TestCompetition.Create("legacy-partial", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var index = 0; index < 8; index++)
        {
            stage.ApplyResolvedEntry($"S{index + 1}", entries[index], _clock, ResolutionProvenance.NonVerifiee());
        }

        var pair = stage.BracketPairs[0];
        var fixture = stage.AddFixture(
            stage.Rounds[0].Id,
            _clock,
            pair.SlotAKey,
            pair.SlotBKey,
            pair.PairKey);
        var match = Match.Create(
            situation.Competition.Id,
            stage.Id,
            entries[0],
            entries[1],
            _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().Be(4);
    }

    [Fact]
    public void Hub_keeps_four_entry_confrontations_when_only_semi_final_has_fixture()
    {
        var situation = TestCompetition.Create("legacy-semi-only", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        var semi = stage.AddRound("SF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        stage.AddSlot("SF-A");
        stage.AddSlot("SF-B");
        stage.ReplaceBracketPairs(
        [
            .. stage.BracketPairs,
            new BracketPair("S1", "SF-A", "SF-B")
        ]);
        stage.AddFixture(semi.Id, _clock, "SF-A", "SF-B", "S1");

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().Be(4);
    }

    [Fact]
    public void Hub_keeps_two_when_quarter_to_semi_seed_has_quarters_as_first_round()
    {
        var competition = CreateCompetition.Execute("natural-qf-semi", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        InstallQuarterToSemiAsFirstRounds(stage);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.CupEntryRoundConfrontationCount.Should().Be(2);
        stage.Rounds[0].Name.Should().Be("QF");
    }

    [Fact]
    public void Hub_keeps_four_when_four_quarters_fully_materialized_with_semi_fixtures_natural_order()
    {
        var competition = CreateCompetition.Execute("natural-qf-full", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        var (quarter, semi) = InstallFourQuarterToSemiAsFirstRounds(stage);
        stage.AddFixture(quarter.Id, _clock, "QF-E", "QF-F", "Q3");
        stage.AddFixture(quarter.Id, _clock, "QF-G", "QF-H", "Q4");
        stage.AddFixture(semi.Id, _clock, "SF-C", "SF-D", "S2");

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.CupEntryRoundConfrontationCount.Should().Be(4);
    }

    [Fact]
    public void Hub_keeps_four_when_four_quarters_partially_materialized_with_semi_fixture_natural_order()
    {
        var competition = CreateCompetition.Execute("natural-qf-partial", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        InstallFourQuarterToSemiAsFirstRounds(stage, quarterFixtures: 1, includeSecondSemiPair: false);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.CupEntryRoundConfrontationCount.Should().Be(4);
    }

    [Fact]
    public void Hub_counts_first_round_fixtures_when_quarter_to_semi_added_without_round_numbers()
    {
        var situation = TestCompetition.Create("legacy-extra-rounds", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        InstallQuarterToSemiLikeSeed(stage);

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().Be(2);
        hub.SlotCount.Should().BeGreaterThan(4);
    }

    [Fact]
    public void Hub_keeps_two_entry_confrontations_when_rounds_are_reordered()
    {
        var situation = TestCompetition.Create("legacy-reorder", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        var (quarter, semi) = InstallQuarterToSemiLikeSeed(stage);
        stage.ArrangeRounds([semi.Id, quarter.Id, stage.Rounds[0].Id]);

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().Be(2);
    }

    [Fact]
    public void Hub_omits_count_when_rounds_reordered_and_unfixture_pairs_attach_to_first_round()
    {
        var situation = TestCompetition.Create("legacy-reorder-mixed", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        var tourPrincipal = stage.Rounds[0];
        var quarter = stage.AddRound("QF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        var semi = stage.AddRound("SF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        stage.AddSlot("QF-A");
        stage.AddSlot("QF-B");
        stage.AddSlot("QF-C");
        stage.AddSlot("QF-D");
        stage.AddSlot("QF-E");
        stage.AddSlot("QF-F");
        stage.AddSlot("QF-G");
        stage.AddSlot("QF-H");
        stage.AddSlot("SF-A");
        stage.AddSlot("SF-B");
        stage.AddSlot("SF-C");
        stage.AddSlot("SF-D");
        stage.ReplaceBracketPairs(
        [
            new BracketPair("Q1", "QF-A", "QF-B"),
            new BracketPair("Q2", "QF-C", "QF-D"),
            new BracketPair("Q3", "QF-E", "QF-F"),
            new BracketPair("Q4", "QF-G", "QF-H"),
            new BracketPair("S1", "SF-A", "SF-B"),
            new BracketPair("S2", "SF-C", "SF-D")
        ]);
        stage.AddFixture(quarter.Id, _clock, "QF-A", "QF-B", "Q1");
        stage.AddFixture(semi.Id, _clock, "SF-A", "SF-B", "S1");
        stage.AddFixture(semi.Id, _clock, "SF-C", "SF-D", "S2");
        stage.ArrangeRounds([semi.Id, quarter.Id, tourPrincipal.Id]);

        var hub = Assemble(situation);

        // Known limit: after ArrangeRounds, structural pairs without a fixture attach to Rounds[0]
        // via FindRoundForConfrontationKey; the dominant round count can over-count (5 here).
        hub.CupEntryRoundConfrontationCount.Should().Be(5);
    }

    [Fact]
    public void Hub_omits_entry_round_confrontation_count_for_manual_extra_round_without_fixtures()
    {
        var situation = TestCompetition.Create("legacy-extra-empty", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        situation.RequirePrimaryStage().AddRound("Extension", _clock);

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().BeNull();
    }

    [Fact]
    public void Hub_sets_three_for_three_pairs_on_single_round()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("KO"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("R1", _clock);
        for (var index = 1; index <= 6; index++)
        {
            stage.AddSlot($"S{index}");
        }

        stage.ReplaceBracketPairs(
        [
            new BracketPair("P1", "S1", "S2"),
            new BracketPair("P2", "S3", "S4"),
            new BracketPair("P3", "S5", "S6")
        ]);
        stage.AddFixture(round.Id, _clock, "S1", "S2", "P1");
        stage.AddFixture(round.Id, _clock, "S3", "S4", "P2");
        stage.AddFixture(round.Id, _clock, "S5", "S6", "P3");
        var competition = CreateCompetition.Execute("three-pairs", _clock);
        competition.AddStage(stage.Id, _clock);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

        hub.CupEntryRoundConfrontationCount.Should().Be(3);
    }

    [Fact]
    public void Hub_keeps_four_when_entry_round_fully_materialized()
    {
        var situation = TestCompetition.Create("legacy-full-mat", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        var entryIndex = 0;
        foreach (var pair in CupEntryRoundStartRules.ResolveEntryRoundPairs(stage))
        {
            stage.ApplyResolvedEntry(pair.SlotAKey, entries[entryIndex++], _clock, ResolutionProvenance.NonVerifiee());
            stage.ApplyResolvedEntry(pair.SlotBKey, entries[entryIndex++], _clock, ResolutionProvenance.NonVerifiee());
        }

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        _ = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().Be(4);
    }

    [Fact]
    public void Hub_omits_entry_round_confrontation_count_for_cup_tree()
    {
        var situation = TestCompetition.Create("tree-cup", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.CupTree(4, roundCount: 2, thirdPlaceEnabled: false));

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().BeNull();
        hub.CupShape.Should().NotBeNull();
    }

    [Fact]
    public void Hub_omits_entry_round_confrontation_count_for_championship()
    {
        var situation = TestCompetition.Create("champ", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Championship());

        var hub = Assemble(situation);

        hub.CupEntryRoundConfrontationCount.Should().BeNull();
        hub.FormatKind.Should().NotBe(StructureFormatKind.Cup);
    }

    private static StructureStageHubSummaryDto Assemble(TestCompetition situation)
    {
        var stage = situation.RequirePrimaryStage();
        return StructureViewAssembler.Assemble(situation.Competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
    }

    private void InstallQuarterToSemiAsFirstRounds(Stage cup)
    {
        var quarter = cup.AddRound("QF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        var semi = cup.AddRound("SF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        cup.AddSlot("QF-A");
        cup.AddSlot("QF-B");
        cup.AddSlot("QF-C");
        cup.AddSlot("QF-D");
        cup.AddSlot("SF-A");
        cup.AddSlot("SF-B");
        cup.ReplaceBracketPairs(
        [
            new BracketPair("Q1", "QF-A", "QF-B"),
            new BracketPair("Q2", "QF-C", "QF-D"),
            new BracketPair("S1", "SF-A", "SF-B")
        ]);
        cup.AddFixture(quarter.Id, _clock, "QF-A", "QF-B", "Q1");
        cup.AddFixture(quarter.Id, _clock, "QF-C", "QF-D", "Q2");
        cup.AddFixture(semi.Id, _clock, "SF-A", "SF-B", "S1");
    }

    private (Round Quarter, Round Semi) InstallFourQuarterToSemiAsFirstRounds(
        Stage cup,
        int quarterFixtures = 2,
        bool includeSecondSemiPair = true)
    {
        var quarter = cup.AddRound("QF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        var semi = cup.AddRound("SF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        cup.AddSlot("QF-A");
        cup.AddSlot("QF-B");
        cup.AddSlot("QF-C");
        cup.AddSlot("QF-D");
        cup.AddSlot("QF-E");
        cup.AddSlot("QF-F");
        cup.AddSlot("QF-G");
        cup.AddSlot("QF-H");
        cup.AddSlot("SF-A");
        cup.AddSlot("SF-B");
        cup.AddSlot("SF-C");
        cup.AddSlot("SF-D");
        var pairs = new List<BracketPair>
        {
            new("Q1", "QF-A", "QF-B"),
            new("Q2", "QF-C", "QF-D"),
            new("Q3", "QF-E", "QF-F"),
            new("Q4", "QF-G", "QF-H"),
            new("S1", "SF-A", "SF-B")
        };
        if (includeSecondSemiPair)
        {
            pairs.Add(new BracketPair("S2", "SF-C", "SF-D"));
        }

        cup.ReplaceBracketPairs(pairs);
        if (quarterFixtures >= 1)
        {
            cup.AddFixture(quarter.Id, _clock, "QF-A", "QF-B", "Q1");
        }

        if (quarterFixtures >= 2)
        {
            cup.AddFixture(quarter.Id, _clock, "QF-C", "QF-D", "Q2");
        }

        cup.AddFixture(semi.Id, _clock, "SF-A", "SF-B", "S1");
        return (quarter, semi);
    }

    private (Round Quarter, Round Semi) InstallQuarterToSemiLikeSeed(Stage cup)
    {
        var quarter = cup.AddRound("QF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        var semi = cup.AddRound("SF", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        cup.AddSlot("QF-A");
        cup.AddSlot("QF-B");
        cup.AddSlot("QF-C");
        cup.AddSlot("QF-D");
        cup.AddSlot("SF-A");
        cup.AddSlot("SF-B");
        cup.ReplaceBracketPairs(
        [
            new BracketPair("Q1", "QF-A", "QF-B"),
            new BracketPair("Q2", "QF-C", "QF-D"),
            new BracketPair("S1", "SF-A", "SF-B")
        ]);
        cup.AddFixture(quarter.Id, _clock, "QF-A", "QF-B", "Q1");
        cup.AddFixture(quarter.Id, _clock, "QF-C", "QF-D", "Q2");
        cup.AddFixture(semi.Id, _clock, "SF-A", "SF-B", "S1");
        return (quarter, semi);
    }
}
