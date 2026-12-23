// -----------------------------------------------------------------------
// <copyright file="ConfrontationMultiRoundScenarioTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class ConfrontationMultiRoundScenarioTests(DevelopmentPostgresFixture fixture)
{
    [Fact]
    public async Task Confrontation_multi_round_materializes_cup_tree_with_feed_linksAsync()
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("confrontation-multi-round")]);

        using var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

        var summary = (await competitions.ListAsync()).Single(c => c.Name.Value == "Démo Confrontation multi-tours");
        var competition = await competitions.GetByIdReadOnlyAsync(summary.Id);
        competition.Should().NotBeNull();
        competition.Status.Should().Be(CompetitionStatus.Draft);

        var loaded = await stages.GetByIdsReadOnlyAsync(
            [.. competition.StageIds],
            StageLoadProfile.Structure);

        var tableau = loaded.Single(stage => stage.Name.Value == "Tableau");
        tableau.Status.Should().Be(StageStatus.Draft);
        tableau.HasCupShape.Should().BeTrue();
        tableau.CupShape!.FirstRoundConfrontations.Should().Be(4);
        tableau.CupShape.RoundCount.Should().Be(3);
        tableau.Regulation.DrawRules.Should().BeNull();
        tableau.BracketPairs.Should().HaveCount(7);
        tableau.BracketPairs.Where(pair => pair.RoundNumber > 1).Should().OnlyContain(pair =>
            pair.SlotAFeed != null && pair.SlotBFeed != null);

        tableau.Rounds
            .OrderBy(round => round.CupTreeRoundNumber)
            .Select(round => round.Name)
            .Should()
            .Equal("Quarts de finale", "Demi-finales", "Finale");

        var drawsByStage = await scope.LoadDrawsAsync(loaded);
        var view = StructureViewAssembler.Assemble(competition, loaded, drawsByStage, new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single(stage => stage.Name == "Tableau");
        hub.Status.Should().Be(StageStatus.Draft);
        hub.HasDrawRules.Should().BeFalse();
        hub.FormatKind.Should().Be(StructureFormatKind.Cup);
        hub.CupShape.Should().NotBeNull();
        hub.CupTreeRounds.Should().NotBeNullOrEmpty();
        hub.CupTreeRounds!.Should().HaveCount(3);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionReplaceDrawRules);

        var schematic = StageSchematicAssembler.Assemble(tableau, drawsByStage.For(tableau.Id), competition, loaded, new Dictionary<StageId, StageStandingPenalties>());
        schematic.FeedWires.Should().NotBeNullOrEmpty();
        schematic.FeedWires!.Should().Contain(wire =>
            wire.SourcePairKey == "P1"
            && wire.TargetSlotKey.StartsWith("T2-", StringComparison.Ordinal)
            && wire.Outcome == ProgressionOutcome.Winner);
    }
}
