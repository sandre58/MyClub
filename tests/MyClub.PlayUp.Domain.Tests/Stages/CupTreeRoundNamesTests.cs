// -----------------------------------------------------------------------
// <copyright file="CupTreeRoundNamesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class CupTreeRoundNamesTests
{
    [Theory]
    [InlineData(3, 1, "Quarts de finale")]
    [InlineData(3, 2, "Demi-finales")]
    [InlineData(3, 3, "Finale")]
    [InlineData(4, 1, "Huitièmes de finale")]
    [InlineData(8, 1, "Tour 1")]
    [InlineData(8, 2, "64es de finale")]
    public void DefaultFrenchName_maps_distance_to_final_for_competitive_rounds(
        int competitiveRoundCount,
        int cupTreeRoundNumber,
        string expected)
    {
        CupTreeRoundNames.DefaultFrenchName(cupTreeRoundNumber, competitiveRoundCount)
            .Should()
            .Be(expected);
    }

    [Fact]
    public void DefaultFrenchName_third_place_is_unchanged()
    {
        CupTreeRoundNames.DefaultFrenchName(CupShape.ThirdPlaceRoundNumber, 3)
            .Should()
            .Be("Petite finale");
    }
}
