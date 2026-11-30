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
        var shape = CupShape.Create(4, 2, thirdPlaceEnabled: false);
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        stage.MaterializeCupTree(shape, _clock, [stage]);

        stage.Rounds.Should().NotBeEmpty();
        var finaleRound = stage.Rounds.Single(r => r.CupTreeRoundNumber == shape.RoundCount);
        var entryRound = stage.Rounds.Single(r => r.CupTreeRoundNumber == 1);

        var finalePair = stage.BracketPairs.Single(p => p.RoundNumber == shape.RoundCount);
        var entryPair = stage.BracketPairs.Single(p => p.RoundNumber == 1);

        var resolvedFinal = CupBracketRoundMapping.ResolveRoundOwningPair(
            stage.Rounds,
            shape,
            stage.BracketPairs,
            finalePair);
        var resolvedEntry = CupBracketRoundMapping.ResolveRoundOwningPair(
            stage.Rounds,
            shape,
            stage.BracketPairs,
            entryPair);

        resolvedFinal!.Id.Should().Be(finaleRound.Id);
        resolvedEntry!.Id.Should().Be(entryRound.Id);
        resolvedFinal.Id.Should().NotBe(stage.Rounds[0].Id, "list order must not define the round owner");
    }
}
