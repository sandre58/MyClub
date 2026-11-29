// -----------------------------------------------------------------------
// <copyright file="AddStageRoundCupTreeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Competitions;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class AddStageRoundCupTreeTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 20, 5, 0, TimeSpan.Zero));

    [Fact]
    public void AddStageRound_forbids_manual_round_on_cup_tree()
    {
        var competition = CreateCompetition.Execute("Tree", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            primaryStage: null,
            StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false),
            _clock,
            []).Stage;

        var act = () => AddStageRound.Execute(stage, competition, "Extra", null, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CupTreeManualRoundForbidden);
    }

    [Fact]
    public void AddStageRound_unchanged_on_mono_round_cup_without_shape()
    {
        var competition = CreateCompetition.Execute("Mono", _clock);
        var stage = ConfigureStructure.Execute(competition, primaryStage: null, StructureIntent.Cup(4), _clock, []).Stage;

        var round = AddStageRound.Execute(stage, competition, "Tour 2", null, _clock);

        round.Name.Should().Be("Tour 2");
        stage.Rounds.Should().HaveCount(2);
    }
}
