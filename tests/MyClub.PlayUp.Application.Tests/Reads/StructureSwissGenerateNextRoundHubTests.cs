// -----------------------------------------------------------------------
// <copyright file="StructureSwissGenerateNextRoundHubTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructureSwissGenerateNextRoundHubTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 26, 15, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Assemble_swiss_hub_includes_generate_next_round_readiness()
    {
        var competition = CreateCompetition.Execute("Swiss Structure", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        AddEntry.Execute(competition, "C", _clock);
        AddEntry.Execute(competition, "D", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3), _clock, []);
        var stage = configured.Stage;
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, stage, [stage], _clock);

        var view = StructureViewAssembler.Assemble(competition, [stage]);
        var hub = view.Stages.Should().ContainSingle().Subject;

        hub.SwissGenerateNextRound.Should().NotBeNull();
        hub.SwissGenerateNextRound!.Ready.Should().BeTrue();
        hub.SwissGenerateNextRound.BlockerCodes.Should().BeEmpty();
        hub.SwissGenerateNextRound.NextRoundIndex.Should().Be(1);
    }

    [Fact]
    public void Assemble_second_swiss_phase_hub_includes_generate_next_round_readiness()
    {
        var competition = CreateCompetition.Execute("Champ+Swiss", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var league = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, []);
        var swiss = AddCompetitionStage.Execute(competition, StructureIntent.Swiss(3, "Swiss"), _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(
            competition,
            swiss,
            [league.Stage, swiss],
            _clock);
        swiss.Prepare(_clock);
        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, swiss, [league.Stage, swiss], _clock);
        swiss.Start(_clock, []);
        competition.Prepare(_clock);
        competition.Start(_clock);

        var view = StructureViewAssembler.Assemble(competition, [league.Stage, swiss]);
        var swissHub = view.Stages.Should().Contain(stage => stage.StageId == swiss.Id.Value).Subject;

        swissHub.SwissGenerateNextRound.Should().NotBeNull();
        swissHub.SwissGenerateNextRound!.Ready.Should().BeTrue();
        swissHub.SwissGenerateNextRound.BlockerCodes.Should().BeEmpty();
        swissHub.SwissGenerateNextRound.NextRoundIndex.Should().Be(1);
    }

    [Fact]
    public void Assemble_championship_hub_omits_generate_next_round_readiness()
    {
        var competition = CreateCompetition.Execute("League", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, []);
        var view = StructureViewAssembler.Assemble(competition, [configured.Stage]);

        view.Stages.Should().ContainSingle().Which.SwissGenerateNextRound.Should().BeNull();
    }
}
