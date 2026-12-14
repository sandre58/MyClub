// -----------------------------------------------------------------------
// <copyright file="SwissDrawRegenerateTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissDrawRegenerateTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Generate_twice_on_resolved_draft_cancels_prior_line_and_returns_new_draw_id()
    {
        var (competition, stage) = CreateReadySwiss();
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            draw.Id,
            DrawInputsFactory.CreateSwiss(competition, stage),
            [stage]);
        GenerateSwissDrawResolution.Execute(competition, stage, draw.Id, _clock, [stage], seed: 1);
        var firstId = stage.GetDraw(draw.Id).Id;

        GenerateSwissDrawResolution.Execute(competition, stage, draw.Id, _clock, [stage], seed: 2);
        var active = SwissRoundOneDrawSupport.TryGetActiveSwissDraw(stage);
        active.Should().NotBeNull();
        active!.Id.Should().NotBe(firstId);
        stage.Draws.Single(candidate => candidate.Id.Equals(firstId)).Status.Should().Be(DrawStatus.Cancelled);
        active.Resolution.SwissMetadata!.RandomSeed.Should().Be(2);
    }

    private (Competition Competition, Stage Stage) CreateReadySwiss()
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(e => e.Id)], _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        return (competition, stage);
    }
}
