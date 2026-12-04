// -----------------------------------------------------------------------
// <copyright file="ReplaceCupShapeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ReplaceCupShapeTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 21, 30, 0, TimeSpan.Zero));

    [Fact]
    public void Execute_replaces_round_count_and_third_place()
    {
        var competition = CreateCompetition.Execute("Tree", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            primaryStage: null,
            StructureIntent.CupTree(8, 3, thirdPlaceEnabled: false),
            _clock,
            []).Stage;

        ReplaceCupShape.Execute(competition, stage, roundCount: 4, thirdPlaceEnabled: true, _clock, [stage]);

        stage.CupShape!.RoundCount.Should().Be(4);
        stage.CupShape.ThirdPlaceEnabled.Should().BeTrue();
        stage.Rounds.Should().HaveCount(5);
    }
}
