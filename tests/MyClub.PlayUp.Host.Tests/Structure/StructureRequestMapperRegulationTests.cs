// -----------------------------------------------------------------------
// <copyright file="StructureRequestMapperRegulationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Mapping;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class StructureRequestMapperRegulationTests
{
    [Fact]
    public void ToRegulation_omitted_AllowedTypes_preserves_existing_disciplinary_rules()
    {
        var existing = new DisciplinaryRules([DisciplinaryType.Yellow, DisciplinaryType.White]);
        var existingStanding = StandingRules.Default;
        var request = new ReplaceRegulationRequest(
            MinimumTeams: 2,
            MaximumTeams: 64,
            DurationPerPeriod: 45,
            NumberOfPeriods: 2,
            HalfTimeDuration: 15,
            WinPoints: 3,
            DrawPoints: 1,
            LossPoints: 0,
            ExpectedVersion: "v");

        var regulation = StructureRequestMapper.ToRegulation(request, existing, existingStanding);

        regulation.DisciplinaryRules.AllowedTypes.Should().BeEquivalentTo(
            [DisciplinaryType.Yellow, DisciplinaryType.White]);
    }

    [Fact]
    public void ToRegulation_empty_AllowedTypes_sets_None()
    {
        var existing = new DisciplinaryRules([DisciplinaryType.Red]);
        var existingStanding = StandingRules.Default;
        var request = new ReplaceRegulationRequest(
            MinimumTeams: 2,
            MaximumTeams: 64,
            DurationPerPeriod: 45,
            NumberOfPeriods: 2,
            HalfTimeDuration: 15,
            WinPoints: 3,
            DrawPoints: 1,
            LossPoints: 0,
            ExpectedVersion: "v",
            AllowedTypes: []);

        var regulation = StructureRequestMapper.ToRegulation(request, existing, existingStanding);

        regulation.DisciplinaryRules.Should().Be(DisciplinaryRules.None);
    }

    [Fact]
    public void ToRegulation_explicit_AllowedTypes_replaces_catalogue()
    {
        var existing = DisciplinaryRules.None;
        var existingStanding = StandingRules.Default;
        var request = new ReplaceRegulationRequest(
            MinimumTeams: 2,
            MaximumTeams: 64,
            DurationPerPeriod: 45,
            NumberOfPeriods: 2,
            HalfTimeDuration: 15,
            WinPoints: 3,
            DrawPoints: 1,
            LossPoints: 0,
            ExpectedVersion: "v",
            AllowedTypes: [DisciplinaryType.Yellow, DisciplinaryType.Red]);

        var regulation = StructureRequestMapper.ToRegulation(request, existing, existingStanding);

        regulation.DisciplinaryRules.AllowedTypes.Should().BeEquivalentTo(
            [DisciplinaryType.Yellow, DisciplinaryType.Red]);
    }

    [Fact]
    public void ToRegulation_omitted_HeadToHeadMode_preserves_existing_mode()
    {
        var existingStanding = new StandingRules(
            new PointsPolicy(3, 1, 0),
            [RankingCriterion.Points, RankingCriterion.HeadToHead],
            HeadToHeadMode.Recursive);
        var request = new ReplaceRegulationRequest(
            MinimumTeams: 2,
            MaximumTeams: 64,
            DurationPerPeriod: 45,
            NumberOfPeriods: 2,
            HalfTimeDuration: 15,
            WinPoints: 3,
            DrawPoints: 1,
            LossPoints: 0,
            ExpectedVersion: "v");

        var regulation = StructureRequestMapper.ToRegulation(
            request,
            DisciplinaryRules.None,
            existingStanding);

        regulation.StandingRules.HeadToHeadMode.Should().Be(HeadToHeadMode.Recursive);
    }

    [Fact]
    public void ToStageStandingRules_omitted_HeadToHeadMode_preserves_existing_mode()
    {
        var existing = new StandingRules(
            new PointsPolicy(3, 1, 0),
            [RankingCriterion.Points, RankingCriterion.HeadToHead],
            HeadToHeadMode.Recursive);
        var request = new ReplaceStageStandingRulesRequest(
            WinPoints: 2,
            DrawPoints: 1,
            LossPoints: 0,
            RankingCriteria: [RankingCriterion.Points, RankingCriterion.Wins]);

        var standingRules = StructureRequestMapper.ToStageStandingRules(request, existing);

        standingRules.Points.WinPoints.Should().Be(2);
        standingRules.RankingCriteria.Should().Equal(RankingCriterion.Points, RankingCriterion.Wins);
        standingRules.HeadToHeadMode.Should().Be(HeadToHeadMode.Recursive);
    }

    [Fact]
    public void ToStageStandingRules_explicit_HeadToHeadMode_replaces_existing_mode()
    {
        var existing = new StandingRules(
            new PointsPolicy(3, 1, 0),
            [RankingCriterion.Points, RankingCriterion.HeadToHead],
            HeadToHeadMode.Recursive);
        var request = new ReplaceStageStandingRulesRequest(
            WinPoints: 3,
            DrawPoints: 1,
            LossPoints: 0,
            RankingCriteria: [RankingCriterion.Points, RankingCriterion.HeadToHead],
            HeadToHeadMode: HeadToHeadMode.SinglePass);

        var standingRules = StructureRequestMapper.ToStageStandingRules(request, existing);

        standingRules.HeadToHeadMode.Should().Be(HeadToHeadMode.SinglePass);
    }
}
