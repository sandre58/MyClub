// -----------------------------------------------------------------------
// <copyright file="ParallelRootChampionshipTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

/// <summary>
/// V1 refuses parallel root championship phases that share competition entries.
/// </summary>
public sealed class ParallelRootChampionshipTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 20, 0, 0, TimeSpan.Zero));

    [Fact]
    public void AddCompetitionStage_rejects_a_second_root_championship_with_clear_reason()
    {
        var competition = CreateCompetition.Execute("Parallel", _clock);
        for (var i = 0; i < 8; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var first = AddCompetitionStage.Execute(competition, StructureIntent.Championship("Pool A"), _clock, []);

        var act = () => AddCompetitionStage.Execute(competition, StructureIntent.Championship("Pool B"), _clock, [first]);

        var failure = act.Should().Throw<ApplicationFailureException>().Which;
        failure.Code.Should().Be(ApplicationErrorCodes.InvalidStructureIntent);
        failure.Message.Should().Be(ParallelRootChampionshipGuard.RefusalMessage);
        competition.StageIds.Should().Equal(first.Id);
    }

    [Fact]
    public void InsertCompetitionStage_rejects_a_second_root_championship_without_attaching()
    {
        var competition = CreateCompetition.Execute("Insert-Parallel", _clock);
        var only = AddCompetitionStage.Execute(competition, StructureIntent.Championship("Only"), _clock, []);

        var act = () => InsertCompetitionStage.Execute(
            competition,
            StructureIntent.Championship("Parallel"),
            only.Id,
            StageInsertPosition.After,
            _clock,
            [only]);

        var failure = act.Should().Throw<ApplicationFailureException>().Which;
        failure.Code.Should().Be(ApplicationErrorCodes.InvalidStructureIntent);
        failure.Message.Should().Contain("parallel root championship");
        competition.StageIds.Should().Equal(only.Id);
    }

    [Fact]
    public void AddCompetitionStage_allows_groups_then_root_championship()
    {
        var competition = CreateCompetition.Execute("Groups-Champ", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        AddEntry.Execute(competition, "C", _clock);
        AddEntry.Execute(competition, "D", _clock);

        var groups = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2), _clock, []);
        var finale = AddCompetitionStage.Execute(competition, StructureIntent.Championship("Finale"), _clock, [groups]);

        finale.Status.Should().Be(StageStatus.Draft);
        competition.StageIds.Should().Equal(groups.Id, finale.Id);
    }

    [Fact]
    public void CompetitionFlowAnalyzer_surfaces_ParallelRootChampionship_on_both_phases()
    {
        var competition = CreateCompetition.Execute("Analyzer", _clock);
        var first = AddCompetitionStage.Execute(competition, StructureIntent.Championship("A"), _clock, []);
        var secondId = StageId.New();
        var second = Stage.Create(
            competition.Id,
            new StageName("B"),
            SampleRegulations.Standard(),
            secondId,
            _clock);
        second.AddMatchday(1, _clock);
        competition.AddStage(second.Id, _clock);
        var stages = new[] { first, second };

        var topology = CompetitionFlowAnalyzer.AnalyzeTopology(stages, stages.DrawsByStage(), first.Id);
        topology.Where(d => d.Code == CompetitionFlowAnalyzer.ParallelRootChampionship).Should().HaveCount(2);
    }
}
