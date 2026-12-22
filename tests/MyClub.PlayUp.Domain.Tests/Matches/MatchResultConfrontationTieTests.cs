// -----------------------------------------------------------------------
// <copyright file="MatchResultConfrontationTieTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Matches;

/// <summary>
/// <see cref="MatchResult"/> confrontation-tie shape invariants via <see cref="MatchResult.CreateConfrontationTieShootout"/>.
/// Unequal play score with a shootout on the public constructor remains covered by <see cref="MatchResultTests"/>.
/// </summary>
public sealed class MatchResultConfrontationTieTests
{
    [Fact]
    public void CreateConfrontationTieShootout_sets_flag_and_preserves_scores()
    {
        var result = MatchResult.CreateConfrontationTieShootout(
            new Score(2, 1),
            extraTimePlayed: true,
            new PenaltyShootoutScore(5, 4));

        result.Type.Should().Be(ResultType.Played);
        result.Score.Should().Be(new Score(2, 1));
        result.ExtraTimePlayed.Should().BeTrue();
        result.PenaltyShootoutScore.Should().Be(new PenaltyShootoutScore(5, 4));
        result.ConfrontationTiePenaltyShootout.Should().BeTrue();
    }

    [Fact]
    public void CreateConfrontationTieShootout_rejects_equal_play_score()
    {
        var act = () => MatchResult.CreateConfrontationTieShootout(
            new Score(1, 1),
            false,
            new PenaltyShootoutScore(5, 4));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void CreateConfrontationTieShootout_rejects_non_decisive_shootout()
    {
        var act = () => MatchResult.CreateConfrontationTieShootout(
            new Score(2, 1),
            false,
            new PenaltyShootoutScore(3, 3));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }

    [Fact]
    public void Public_constructor_still_rejects_unequal_play_score_with_shootout()
    {
        var act = () => new MatchResult(
            ResultType.Played,
            new Score(2, 1),
            penaltyShootoutScore: new PenaltyShootoutScore(5, 4));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(MatchErrorCodes.InvalidResult);
    }
}
