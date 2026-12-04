// -----------------------------------------------------------------------
// <copyright file="CupShapeBoundaryTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class CupShapeBoundaryTests
{
    [Fact]
    public void Create_accepts_max_first_round_confrontations()
    {
        var maxRounds = CupShape.ComputeMaxCompetitiveRoundCount(
            CupShape.MaxFirstRoundConfrontations);

        var shape = CupShape.Create(
            CupShape.MaxFirstRoundConfrontations,
            maxRounds,
            thirdPlaceEnabled: false);

        shape.FirstRoundConfrontations.Should().Be(128);
    }

    [Fact]
    public void Create_rejects_first_round_confrontations_above_max()
    {
        var act = () => CupShape.Create(129, 1, thirdPlaceEnabled: false);

        act.Should().Throw<DomainException>()
            .WithMessage("*128*");
    }
}
