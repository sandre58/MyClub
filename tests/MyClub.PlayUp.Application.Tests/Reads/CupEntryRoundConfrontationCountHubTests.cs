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
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class CupEntryRoundConfrontationCountHubTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Hub_sets_entry_round_confrontation_count_for_legacy_cup_without_tree()
    {
        var situation = TestCompetition.Create("legacy-cup", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();

        var hub = Assemble(situation.Competition, stage);

        hub.CupEntryRoundConfrontationCount.Should().Be(4);
        hub.CupShape.Should().BeNull();
    }

    [Fact]
    public void Hub_sets_entry_round_confrontation_count_when_extra_rounds_added_manually()
    {
        var situation = TestCompetition.Create("legacy-extra-rounds", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        InstallQuarterToSemi(stage);

        var hub = Assemble(situation.Competition, stage);

        hub.CupEntryRoundConfrontationCount.Should().Be(2);
        hub.SlotCount.Should().BeGreaterThan(4);
    }

    [Fact]
    public void Hub_omits_entry_round_confrontation_count_for_cup_tree()
    {
        var situation = TestCompetition.Create("tree-cup", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.CupTree(4, roundCount: 2, thirdPlaceEnabled: false));
        var stage = situation.RequirePrimaryStage();

        var hub = Assemble(situation.Competition, stage);

        hub.CupEntryRoundConfrontationCount.Should().BeNull();
        hub.CupShape.Should().NotBeNull();
    }

    [Fact]
    public void Hub_omits_entry_round_confrontation_count_for_championship()
    {
        var situation = TestCompetition.Create("champ", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();

        var hub = Assemble(situation.Competition, stage);

        hub.CupEntryRoundConfrontationCount.Should().BeNull();
        hub.FormatKind.Should().NotBe(StructureFormatKind.Cup);
    }

    private static StructureStageHubSummaryDto Assemble(Competition competition, Stage stage) =>
        StructureViewAssembler.Assemble(competition, [stage]).Stages.Single();

    private void InstallQuarterToSemi(Stage cup)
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
            new BracketPair("Q1", "QF-A", "QF-B", roundNumber: 1),
            new BracketPair("Q2", "QF-C", "QF-D", roundNumber: 1),
            new BracketPair("S1", "SF-A", "SF-B", roundNumber: 2)
        ]);
        cup.AddFixture(quarter.Id, _clock, "QF-A", "QF-B", "Q1");
        cup.AddFixture(quarter.Id, _clock, "QF-C", "QF-D", "Q2");
        cup.AddFixture(semi.Id, _clock, "SF-A", "SF-B", "S1");
    }
}
