// -----------------------------------------------------------------------
// <copyright file="ApplyFromDestination850Seeds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// #850 visual recette states for applying qualification and progression from destination structure pages.
/// </summary>
internal static class ApplyFromDestination850Seeds
{
    /// <inheritdoc cref="ApplyFromDestination850RecetteScenario"/>
    public static async Task BuildAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        await BuildQualWaitingOneMatchAsync(context, cancellationToken).ConfigureAwait(false);
        await BuildQualBannerApplicableAsync(context, cancellationToken).ConfigureAwait(false);
        await BuildProgressionDualDestinationAsync(
                context,
                ApplyFromDestination850RecetteNames.ProgressionOverviewEntry,
                cancellationToken)
            .ConfigureAwait(false);
        await BuildProgressionDualDestinationAsync(
                context,
                ApplyFromDestination850RecetteNames.ProgressionDestinationEntry,
                cancellationToken)
            .ConfigureAwait(false);
        await BuildCupInternalAdvanceAsync(context, cancellationToken).ConfigureAwait(false);
        await BuildQualBlockedPrepAsync(context, cancellationToken).ConfigureAwait(false);
        await BuildQualBlockedBannerAsync(context, cancellationToken).ConfigureAwait(false);
        await BuildProgressionMixedBlockedAsync(context, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Groups 2×3 almost finished → Cup 4 · one group match left · qualification button hidden.</summary>
    private static async Task BuildQualWaitingOneMatchAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed
            .CreateAsync(context, ApplyFromDestination850RecetteNames.QualWaitingOneMatch, cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(6, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Groups(2, 3, "Phase de groupes"), cancellationToken)
            .ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        var knockout = await seed.AddStageAsync(StructureIntent.Cup(4, "Phase à élimination"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(knockout).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups).QualifyGroupsToPopulationAsync(knockout, 1, 2, cancellationToken)
            .ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups).PlayAsync(5, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Two-team poule played · semi materialized and started while qualification is still pending → applicable
    /// inbound banner.
    /// </summary>
    private static async Task BuildQualBannerApplicableAsync(ScenarioContext context, CancellationToken cancellationToken) =>
        _ = await PouleToSemiPendingAsync(
                context,
                ApplyFromDestination850RecetteNames.QualBannerApplicable,
                cancellationToken)
            .ConfigureAwait(false);

    /// <summary>QF played · winners → SF and losers → repêchage · progression not applied.</summary>
    private static async Task BuildProgressionDualDestinationAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, name, cancellationToken).ConfigureAwait(false);
        await seed.AddTeamsAsync(8, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Cup(8, "Quarts de finale"), cancellationToken).ConfigureAwait(false);
        var quarter = seed.PrimaryStageId!.Value;
        await seed.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var semi = await seed.AddStageAsync(StructureIntent.Cup(4, "Demi-finales"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(semi).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        var repechage = await seed.AddStageAsync(StructureIntent.Cup(4, "Repêchage"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(repechage).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(quarter)
            .RouteAsync(
                [(ProgressionOutcome.Winner, semi), (ProgressionOutcome.Loser, repechage)],
                cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(quarter).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(quarter).StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(quarter).PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>8-team cup tree · entry round fully played · SF slots still empty · intra-phase advance pending.</summary>
    private static async Task BuildCupInternalAdvanceAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed
            .CreateAsync(context, ApplyFromDestination850RecetteNames.CupInternalAdvance, cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(8, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.CupTree(4, 3, false, "Coupe"), cancellationToken)
            .ConfigureAwait(false);
        await seed.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.MaterializeEntryRoundAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayBracketPairsAsync(["P1", "P2", "P3", "P4"], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Poule winner applied on a draft final slot · source result reversed · qualification blocked in prep.</summary>
    private static async Task BuildQualBlockedPrepAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed
            .CreateAsync(context, ApplyFromDestination850RecetteNames.QualBlockedPrep, cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(2, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Championship("Poule"), cancellationToken).ConfigureAwait(false);
        var poule = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var final = await seed.AddStageAsync(StructureIntent.Cup(2, "Finale"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(final).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).QualifyOverallToPlacesAsync(final, 1, 1, cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(poule).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).PlayScoreAsync(2, 0, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        var winner = await seed.FocusStage(poule).FirstFinishedMatchWinnerAsync(cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(poule).ReverseResultOfAsync(winner, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Qualification applied on a running semi · poule result reversed · blocked inbound banner only.</summary>
    private static async Task BuildQualBlockedBannerAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed
            .CreateAsync(context, ApplyFromDestination850RecetteNames.QualBlockedBanner, cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(4, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Championship("Poule"), cancellationToken).ConfigureAwait(false);
        var poule = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var semi = await seed.AddStageAsync(StructureIntent.Cup(2, "Demi-finale"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(semi).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).QualifyOverallToPlacesAsync(semi, 1, 2, cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(poule).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).StartAsync(cancellationToken).ConfigureAwait(false);
        for (var match = 0; match < 6; match++)
        {
            await seed.FocusStage(poule).PlayScoreAsync(2, 0, cancellationToken).ConfigureAwait(false);
        }
        await seed.FocusStage(poule).ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(semi).PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(semi).MaterializePairsAsync(1, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(semi).StartStageAsync(cancellationToken).ConfigureAwait(false);
        var winner = await seed.FocusStage(poule).FirstFinishedMatchWinnerAsync(cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(poule).ReverseResultOfAsync(winner, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>One QF progression applied then reversed · three other winners still applicable on the semi.</summary>
    private static async Task BuildProgressionMixedBlockedAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed
            .CreateAsync(context, ApplyFromDestination850RecetteNames.ProgressionMixedBlocked, cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(8, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Cup(8, "Quarts de finale"), cancellationToken).ConfigureAwait(false);
        var quarter = seed.PrimaryStageId!.Value;
        await seed.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var semi = await seed.AddStageAsync(StructureIntent.Cup(4, "Demi-finales"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(semi).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(quarter)
            .RouteAsync([(ProgressionOutcome.Winner, semi)], cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(quarter).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(quarter).StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(quarter).PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(quarter).ApplyDecidedProgressionsAsync(2, cancellationToken).ConfigureAwait(false);
        var winner = await seed.FirstFinishedMatchWinnerAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(quarter).ReverseResultOfAsync(winner, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Poule finished once · semi Ready/Running with a planned match · qualification not applied.</summary>
    private static async Task<(CompetitionSeed Seed, StageId Semi)> PouleToSemiPendingAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, name, cancellationToken).ConfigureAwait(false);
        await seed.AddTeamsAsync(2, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Championship("Poule"), cancellationToken).ConfigureAwait(false);
        var poule = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var semi = await seed.AddStageAsync(StructureIntent.Cup(2, "Demi-finale"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(semi).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).QualifyOverallToPopulationAsync(semi, 1, 1, cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(semi).PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(semi).MaterializePairsAsync(1, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poule).PlayScoreAsync(2, 0, cancellationToken).ConfigureAwait(false);
        return (seed, semi);
    }
}
