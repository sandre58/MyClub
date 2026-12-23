// -----------------------------------------------------------------------
// <copyright file="CupBracketRoundMappingTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class CupBracketRoundMappingTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 18, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ResolveRoundOwningPair_uses_persisted_cup_tree_round_number_not_fixture_order()
    {
        var shape = CupShape.Create(4, 2, false);
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, shape, _clock, [stage]);

        var entryRound = stage.Rounds.Single(r => r.CupTreeRoundNumber == 1);
        var roundTwo = stage.Rounds.Single(r => r.CupTreeRoundNumber == 2);
        var entryPair = stage.BracketPairs.Single(p => p.PairKey == "P1");

        stage.AddFixture(roundTwo.Id, _clock, entryPair.SlotAKey, entryPair.SlotBKey, entryPair.PairKey);

        var resolvedEntry = CupBracketRoundMapping.ResolveRoundOwningPair(
            stage.Rounds,
            shape,
            stage.BracketPairs,
            entryPair);

        resolvedEntry!.Id.Should().Be(entryRound.Id);
        resolvedEntry.Id.Should().NotBe(roundTwo.Id, "fixture list placement must not override pair metadata");
        resolvedEntry.Id.Should().NotBe(stage.Rounds[0].Id, "list order must not define the round owner");
    }
}
