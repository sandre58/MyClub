// -----------------------------------------------------------------------
// <copyright file="FinalRankingRulesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Rules;

public sealed class FinalRankingRulesTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 29, 10, 0, 0, TimeSpan.Zero));

    private static string PathKey(Fixture fixture) =>
        fixture.BracketPairKey ?? throw new InvalidOperationException("missing BracketPairKey");

    [Fact]
    public void Constructor_accepts_winner_and_loser_ranks_for_same_source()
    {
        const string sourcePairKey = "P1";
        var paths = new[]
        {
            new FinalRankingPath(sourcePairKey, ProgressionOutcome.Winner, 3),
            new FinalRankingPath(sourcePairKey, ProgressionOutcome.Loser, 4)
        };

        var rules = new FinalRankingRules(paths);

        rules.Paths.Should().HaveCount(2);
        rules.Paths.Should().Contain(p => p.Outcome == ProgressionOutcome.Winner && p.Rank == 3);
        rules.Paths.Should().Contain(p => p.Outcome == ProgressionOutcome.Loser && p.Rank == 4);
    }

    [Fact]
    public void Constructor_rejects_empty_paths()
    {
        var act = () => new FinalRankingRules([]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.FinalRankingRulesInvalid);
    }

    [Fact]
    public void Constructor_rejects_duplicate_ranks()
    {
        var paths = new[]
        {
            new FinalRankingPath("P1", ProgressionOutcome.Winner, 1),
            new FinalRankingPath("P1", ProgressionOutcome.Winner, 1)
        };

        var act = () => new FinalRankingRules(paths);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.FinalRankingRulesInvalid);
    }

    [Fact]
    public void Constructor_rejects_duplicate_source_outcome()
    {
        const string sourcePairKey = "P1";
        var paths = new[]
        {
            new FinalRankingPath(sourcePairKey, ProgressionOutcome.Winner, 1),
            new FinalRankingPath(sourcePairKey, ProgressionOutcome.Winner, 2)
        };

        var act = () => new FinalRankingRules(paths);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.FinalRankingRulesInvalid);
    }

    [Fact]
    public void Path_rejects_rank_below_one()
    {
        var act = () => new FinalRankingPath("P1", ProgressionOutcome.Winner, 0);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.FinalRankingRulesInvalid);
    }

    [Fact]
    public void StageRegulation_can_carry_optional_placement_award_rules()
    {
        var awards = new FinalRankingRules(
        [
            new FinalRankingPath("P1", ProgressionOutcome.Winner, 1),
            new FinalRankingPath("P1", ProgressionOutcome.Loser, 2)
        ]);
        var baseReg = StageRegulation.MaterializeFrom(SampleRegulations.Standard());

        var withAwards = baseReg.WithFinalRankingRules(awards);

        withAwards.FinalRankingRules.Should().Be(awards);
        baseReg.FinalRankingRules.Should().BeNull();
        withAwards.ProgressionRules.Should().BeNull();
    }

    [Fact]
    public void ReplaceFinalRankingRules_in_Ready_is_allowed()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var round = stage.AddRound("Final", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        stage.Prepare(_clock);
        stage.Status.Should().Be(StageStatus.Ready);

        var rules = new FinalRankingRules(
        [
            new FinalRankingPath(PathKey(fixture), ProgressionOutcome.Winner, 1),
            new FinalRankingPath(PathKey(fixture), ProgressionOutcome.Loser, 2)
        ]);

        var act = () => stage.ReplaceFinalRankingRules(rules, _clock);

        act.Should().NotThrow();
        stage.Regulation.FinalRankingRules.Should().Be(rules);
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void ReplaceFinalRankingRules_accepts_PairKey_on_BracketPairs_without_fixtures()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("Tour principal", new TieFormat(TieFormat.SingleLeg, false), _clock);
        stage.AddSlot("S1");
        stage.AddSlot("S2");
        stage.AddSlot("S3");
        stage.AddSlot("S4");
        stage.SeedEntryRoundBracketPairs();
        stage.BracketPairs.Should().HaveCount(2);
        stage.Rounds[0].Fixtures.Should().BeEmpty();

        var pairKey = stage.BracketPairs[0].PairKey;
        var rules = new FinalRankingRules(
        [
            new FinalRankingPath(pairKey, ProgressionOutcome.Winner, 1),
            new FinalRankingPath(pairKey, ProgressionOutcome.Loser, 2)
        ]);

        stage.ReplaceFinalRankingRules(rules, _clock);

        stage.Regulation.FinalRankingRules.Should().Be(rules);
        stage.Regulation.FinalRankingRules.Paths.Select(p => p.SourcePairKey).Should().Equal(pairKey, pairKey);
        stage.Rounds[0].Fixtures.Should().BeEmpty();
    }

    [Fact]
    public void ReplaceFinalRankingRules_rejects_unknown_source()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("Final", _clock);

        var rules = new FinalRankingRules(
        [
            new FinalRankingPath("P1", ProgressionOutcome.Winner, 1)
        ]);

        var act = () => stage.ReplaceFinalRankingRules(rules, _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.FinalRankingRulesInvalid);
    }

    [Fact]
    public void ReplaceFinalRankingRules_does_not_require_destination_place_slots()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Bronze"),
            SampleRegulations.Standard(),
            _clock);
        var round = stage.AddRound("3rd place", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");

        var rules = new FinalRankingRules(
        [
            new FinalRankingPath(PathKey(fixture), ProgressionOutcome.Winner, 3),
            new FinalRankingPath(PathKey(fixture), ProgressionOutcome.Loser, 4)
        ]);

        stage.ReplaceFinalRankingRules(rules, _clock);

        stage.Regulation.FinalRankingRules.Should().Be(rules);
        stage.DirectAssignments.Should().BeEmpty();
    }
}
