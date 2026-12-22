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
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3, 4), _clock, [], TestStageDraws.Empty);
        var stage = configured.Stage;
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);

        var view = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Should().ContainSingle().Subject;

        hub.SwissGenerateNextRound.Should().NotBeNull();
        hub.SwissGenerateNextRound!.Ready.Should().BeFalse();
        hub.SwissGenerateNextRound.BlockerCodes.Should().Contain(
            SwissGenerateNextRoundBlockers.RoundOneRequiresCaseMaterialization);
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

        var league = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        var swiss = AddCompetitionStage.Execute(competition, StructureIntent.Swiss(3, 4, "Swiss"), _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(
            competition,
            swiss,
            [league.Stage, swiss],
            _clock);
        swiss.Prepare(_clock);
        competition.Prepare(_clock);

        var view = StructureViewAssembler.Assemble(competition, [league.Stage, swiss], new[] { league.Stage, swiss }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var swissHub = view.Stages.Should().Contain(stage => stage.StageId == swiss.Id.Value).Subject;

        swissHub.SwissGenerateNextRound.Should().NotBeNull();
        swissHub.SwissGenerateNextRound!.Ready.Should().BeFalse();
        swissHub.SwissGenerateNextRound.BlockerCodes.Should().Contain(
            SwissGenerateNextRoundBlockers.RoundOneRequiresCaseMaterialization);
        swissHub.SwissGenerateNextRound.NextRoundIndex.Should().Be(1);
    }

    [Fact]
    public void Assemble_championship_hub_omits_generate_next_round_readiness()
    {
        var competition = CreateCompetition.Execute("League", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        var view = StructureViewAssembler.Assemble(competition, [configured.Stage], new[] { configured.Stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        view.Stages.Should().ContainSingle().Which.SwissGenerateNextRound.Should().BeNull();
    }
}
