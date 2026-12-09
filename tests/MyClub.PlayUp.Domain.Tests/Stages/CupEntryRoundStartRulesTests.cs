// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundStartRulesTests.cs" company="Stéphane ANDRE">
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

public sealed class CupEntryRoundStartRulesTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ResolveEntryRoundPairs_allows_start_when_only_round_one_pairs_are_placement_complete()
    {
        var stage = CreateExplicitTwoRoundKnockout();
        FillEntryPair(stage, stage.BracketPairs[0]);
        FillEntryPair(stage, stage.BracketPairs[1]);

        var pairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        pairs.Should().HaveCount(2);
        pairs.Select(pair => pair.PairKey).Should().Equal("Q1", "Q2");
        pairs.Should().OnlyContain(pair => pair.RoundNumber == 1);

        stage.Prepare(_clock);
        var act = () => CupEntryRoundStartRules.EnsureEntryRoundReady(stage, []);
        act.Should().NotThrow();
    }

    [Fact]
    public void ResolveEntryRoundPairs_rejects_start_when_round_one_placement_incomplete()
    {
        var stage = CreateExplicitTwoRoundKnockout();
        FillEntryPair(stage, stage.BracketPairs[0]);
        stage.Prepare(_clock);

        var pairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        pairs.Should().HaveCount(2);

        var act = () => CupEntryRoundStartRules.EnsureEntryRoundReady(stage, []);
        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    [Fact]
    public void ResolveEntryRoundPairs_rejects_start_when_no_round_one_pairs_exist()
    {
        var stage = CreateBracketOnlyRoundTwoTopology();
        stage.Prepare(_clock);

        CupEntryRoundStartRules.ResolveEntryRoundPairs(stage).Should().BeEmpty();
        CupEntryRoundStartRules.HasIncompletePlacement(stage).Should().BeTrue();

        var act = () => CupEntryRoundStartRules.EnsureEntryRoundReady(stage, []);
        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    private void FillEntryPair(Stage stage, BracketPair pair)
    {
        stage.ApplyResolvedEntry(pair.SlotAKey, EntryId.New(), _clock);
        stage.ApplyResolvedEntry(pair.SlotBKey, EntryId.New(), _clock);
    }

    private Stage CreateExplicitTwoRoundKnockout()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("KO"), SampleRegulations.Standard(), _clock);
        var quarter = stage.AddRound("QF", tieFormat: null, _clock);
        var semi = stage.AddRound("SF", tieFormat: null, _clock);
        stage.AddSlot("QF-A");
        stage.AddSlot("QF-B");
        stage.AddSlot("QF-C");
        stage.AddSlot("QF-D");
        stage.AddSlot("SF-A");
        stage.AddSlot("SF-B");
        stage.ReplaceBracketPairs(
        [
            new BracketPair("Q1", "QF-A", "QF-B", roundNumber: 1),
            new BracketPair("Q2", "QF-C", "QF-D", roundNumber: 1),
            new BracketPair("S1", "SF-A", "SF-B", roundNumber: 2)
        ]);
        stage.AddFixture(quarter.Id, _clock, "QF-A", "QF-B", "Q1");
        stage.AddFixture(quarter.Id, _clock, "QF-C", "QF-D", "Q2");
        stage.AddFixture(semi.Id, _clock, "SF-A", "SF-B", "S1");
        return stage;
    }

    private Stage CreateBracketOnlyRoundTwoTopology()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("KO"), SampleRegulations.Standard(), _clock);
        stage.AddRound("SF", tieFormat: null, _clock);
        stage.AddSlot("SF-A");
        stage.AddSlot("SF-B");
        stage.ReplaceBracketPairs([new BracketPair("S1", "SF-A", "SF-B", roundNumber: 2)]);
        return stage;
    }
}
