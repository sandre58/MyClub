// -----------------------------------------------------------------------
// <copyright file="StructureRequestMapperCupTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Mapping;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class StructureRequestMapperCupTests
{
    [Fact]
    public void ToStructureIntent_rejects_cup_tree_when_first_round_exceeds_competition_maximum_teams()
    {
        var request = new AddCompetitionStageRequest(
            Format: StructureFormatKind.Cup,
            Name: "Coupe",
            GroupCount: null,
            ParticipantsPerGroup: null,
            BracketSize: null,
            FirstRoundConfrontations: 32,
            RoundCount: 5,
            ThirdPlace: false,
            MatchGenerationFormat: null,
            SwissRoundCount: null);

        var act = () => StructureRequestMapper.ToStructureIntent(request, competitionMaximumTeams: 32);

        var ex = act.Should().Throw<ApplicationFailureException>().Which;
        ex.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [Fact]
    public void ToStructureIntent_rejects_legacy_bracket_when_size_exceeds_competition_maximum_teams()
    {
        var request = new ConfigureStructureRequest(
            Format: StructureFormatKind.Cup,
            StageName: "Coupe",
            GroupCount: null,
            ParticipantsPerGroup: null,
            BracketSize: 64,
            FirstRoundConfrontations: null,
            RoundCount: null,
            ThirdPlace: null,
            MatchGenerationFormat: null,
            SwissRoundCount: null);

        var act = () => StructureRequestMapper.ToStructureIntent(request, competitionMaximumTeams: 32);

        var ex = act.Should().Throw<ApplicationFailureException>().Which;
        ex.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }
}
