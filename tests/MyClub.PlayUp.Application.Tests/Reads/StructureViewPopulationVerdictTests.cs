// -----------------------------------------------------------------------
// <copyright file="StructureViewPopulationVerdictTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructureViewPopulationVerdictTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(3, CompetitionFlowAnalyzer.PopulationShortfall)]
    [InlineData(4, null)]
    public void Assemble_reports_the_root_championship_verdict_against_its_Places_N(int assigned, string? expectedCode)
    {
        var situation = TestCompetition.Create("Champ verdict", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship("League"));
        Assign(situation, assigned);

        var hub = Assemble(situation);

        hub.CompositionCapacity.Should().Be(4);
        hub.ExpectedPopulationCount.Should().Be(assigned);
        hub.InboundPopulationCount.Should().Be(0);
        CapacityCodes(hub).Should().Equal(expectedCode is null ? [] : [expectedCode]);
    }

    [Theory]
    [InlineData(3, CompetitionFlowAnalyzer.PopulationShortfall)]
    [InlineData(5, CompetitionFlowAnalyzer.OverCapacityEdge)]
    public void Assemble_reports_the_root_swiss_verdict_against_its_team_count(int assigned, string expectedCode)
    {
        var situation = TestCompetition.Create("Swiss verdict", _clock)
            .WithTeams("A", "B", "C", "D", "E", "F")
            .WithStructure(StructureIntent.Swiss(3, 4, "Swiss"));
        Assign(situation, assigned);

        var hub = Assemble(situation);

        hub.CompositionCapacity.Should().Be(4);
        CapacityCodes(hub).Should().Equal(expectedCode);
    }

    [Fact]
    public void Assemble_tells_that_only_a_draft_stage_receives_competition_defaults()
    {
        var situation = TestCompetition.Create("Defaults", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship("League"));
        Assign(situation, 4);

        Assemble(situation).ReceivesCompetitionDefaults.Should().BeTrue();

        situation.PreparePrimaryStage();

        Assemble(situation).ReceivesCompetitionDefaults.Should().BeFalse();
    }

    private static StructureStageHubSummaryDto Assemble(TestCompetition situation) =>
        StructureViewAssembler.Assemble(
            situation.Competition,
            situation.Stages,
            situation.Stages.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();

    private static string[] CapacityCodes(StructureStageHubSummaryDto hub) =>
    [
        .. (hub.StructureIssues ?? []).Where(code =>
            code is CompetitionFlowAnalyzer.PopulationShortfall or CompetitionFlowAnalyzer.OverCapacityEdge)
    ];

    private void Assign(TestCompetition situation, int count) =>
        situation.RequirePrimaryStage().ReplaceManualEntries(
            [.. situation.Competition.Entries.Take(count).Select(entry => entry.Id)],
            _clock);
}
