// -----------------------------------------------------------------------
// <copyright file="CupShapedMultiTreeGaugeAssertions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Tests.Reads;

internal static class CupShapedMultiTreeGaugeAssertions
{
    internal static void AssertFullTreePrimaryAndCreatableRemaining(
        Competition competition,
        Stage stage,
        StructureStageHubSummaryDto hub,
        int? expectedPrimaryCurrent = null,
        int? expectedCreatableRoundRemaining = null)
    {
        var presentation = hub.MatchProductionPresentation!;
        var materialize = hub.Materialize!;
        hub.CupShape.Should().NotBeNull();
        hub.CupShape!.RoundCount.Should().BeGreaterThan(1);

        const int shapedEightTeamFullTreeCapacity = 8;
        presentation.PrimaryGauge.Capacity.Should().Be(shapedEightTeamFullTreeCapacity);
        presentation.PrimaryGauge.Capacity.Should()
            .Be(StructureMatchProductionCapacity.ResolveShapedCupFormProductionCapacityMatchSlots(stage));
        presentation.PrimaryGauge.Current.Should()
            .Be(CupCreatableRoundRead.CountFullTreeMaterializedMatchSlots(stage));
        if (expectedPrimaryCurrent is int primaryCurrent)
        {
            presentation.PrimaryGauge.Current.Should().Be(primaryCurrent);
        }

        if (expectedCreatableRoundRemaining is int creatableRoundRemaining)
        {
            materialize.CreatableRoundRemainingMatchSlots.Should().Be(creatableRoundRemaining);
        }

        var gaugeScope = CupCreatableRoundRead.TryResolveGaugeScope(stage);
        gaugeScope.Should().NotBeNull();
        var scope = gaugeScope!.Value;
        var scopeCapacity = CupCreatableRoundRead.CountCapacityMatchSlots(stage, scope);
        var scopeMaterialized = CupCreatableRoundRead.CountMaterializedMatchSlots(stage, scope);
        (scopeCapacity - scopeMaterialized).Should().Be(materialize.CreatableRoundRemainingMatchSlots);
        (presentation.PrimaryGauge.Capacity - presentation.PrimaryGauge.Current)
            .Should()
            .BeGreaterThanOrEqualTo(materialize.CreatableRoundRemainingMatchSlots);

        CupCreatableRoundRead.CountRemainingMatchSlotsOnCreatableRound(
                stage,
                competition,
                [stage],
                phaseMutable: stage.Status is not StageStatus.Completed,
                pairContext: null)
            .Should()
            .Be(materialize.CreatableRoundRemainingMatchSlots);
    }
}
