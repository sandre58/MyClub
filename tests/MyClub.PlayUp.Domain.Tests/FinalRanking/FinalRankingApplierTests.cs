// -----------------------------------------------------------------------
// <copyright file="FinalRankingApplierTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.FinalRanking;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Placement;

public sealed class FinalRankingApplierTests
{
    private const string SourcePairKey = "P1";
    private readonly EntryId _loser = EntryId.New();
    private readonly EntryId _winner = EntryId.New();

    [Fact]
    public void Apply_winner_maps_winner_entry_and_rank()
    {
        var path = new FinalRankingPath(SourcePairKey, ProgressionOutcome.Winner, 3);
        var outcome = new FixtureOutcome(_winner, _loser);

        var result = FinalRankingApplier.Apply(path, SourcePairKey, outcome);

        result.Rank.Should().Be(3);
        result.EntryId.Should().Be(_winner);
    }

    [Fact]
    public void Apply_loser_maps_loser_entry_and_rank()
    {
        var path = new FinalRankingPath(SourcePairKey, ProgressionOutcome.Loser, 4);
        var outcome = new FixtureOutcome(_winner, _loser);

        var result = FinalRankingApplier.Apply(path, SourcePairKey, outcome);

        result.Rank.Should().Be(4);
        result.EntryId.Should().Be(_loser);
    }

    [Fact]
    public void Apply_rejects_source_pair_key_mismatch()
    {
        var path = new FinalRankingPath(SourcePairKey, ProgressionOutcome.Winner, 1);
        var outcome = new FixtureOutcome(_winner, _loser);

        var act = () => FinalRankingApplier.Apply(path, "P2", outcome);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.FinalRankingApplyFixtureMismatch);
    }

    [Fact]
    public void ApplyForSource_returns_both_ranks_ordered()
    {
        const string otherKey = "P2";
        var rules = new FinalRankingRules(
        [
            new FinalRankingPath(SourcePairKey, ProgressionOutcome.Loser, 4),
            new FinalRankingPath(SourcePairKey, ProgressionOutcome.Winner, 3),
            new FinalRankingPath(otherKey, ProgressionOutcome.Winner, 1)
        ]);
        var outcome = new FixtureOutcome(_winner, _loser);

        var results = FinalRankingApplier.ApplyForSource(rules, SourcePairKey, outcome);

        results.Should().HaveCount(2);
        results[0].Should().Be(new FinalRankingInstruction(3, _winner));
        results[1].Should().Be(new FinalRankingInstruction(4, _loser));
    }

    [Fact]
    public void ApplyForSource_returns_empty_when_no_path_matches()
    {
        var rules = new FinalRankingRules(
        [
            new FinalRankingPath("P2", ProgressionOutcome.Winner, 1)
        ]);
        var outcome = new FixtureOutcome(_winner, _loser);

        FinalRankingApplier.ApplyForSource(rules, SourcePairKey, outcome).Should().BeEmpty();
    }

    [Fact]
    public void Apply_is_deterministic_for_same_inputs()
    {
        var path = new FinalRankingPath(SourcePairKey, ProgressionOutcome.Winner, 1);
        var outcome = new FixtureOutcome(_winner, _loser);

        var first = FinalRankingApplier.Apply(path, SourcePairKey, outcome);
        var second = FinalRankingApplier.Apply(path, SourcePairKey, outcome);

        second.Should().Be(first);
    }
}
