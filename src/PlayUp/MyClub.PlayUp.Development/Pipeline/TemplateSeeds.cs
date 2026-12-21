// -----------------------------------------------------------------------
// <copyright file="TemplateSeeds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Multi-phase dataset templates built through product use cases: every phase and its routing is authored
/// while the competition is Draft, then each phase is played, its winners sent on, and the competition
/// completed with its places awarded. They ignore <see cref="ScenarioContext.Progress"/>.
/// </summary>
public static class TemplateSeeds
{
    /// <summary>
    /// Coupe de France: 32 teams drawn onto a single-leg knockout, one phase per round (32es → Finale), each
    /// phase's winners sent into the next one's population and drawn onto its places; places 1–2 awarded;
    /// competition completed.
    /// </summary>
    /// <param name="context">Scenario context.</param>
    /// <param name="recipe">The template recipe (root cup of 32).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is completed.</returns>
    public static async Task BuildCoupeDeFranceAsync(
        ScenarioContext context,
        CompetitionRecipe recipe,
        CancellationToken cancellationToken = default)
    {
        var seed = await CompetitionSeed.CreateFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var roundOf32 = seed.PrimaryStageId!.Value;
        await seed.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        var knockout = await AddKnockoutPhasesAsync(
                seed,
                roundOf32,
                [(16, "16es de finale"), (8, "Quarts de finale"), (4, "Demi-finales"), (2, "Finale")],
                cancellationToken,
                true)
            .ConfigureAwait(false);
        await seed.FocusStage(knockout[^1]).AwardPlacesAsync(1, 2, cancellationToken).ConfigureAwait(false);

        await seed.FocusStage(roundOf32).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.ScheduleKickoffsAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await PlayAndSendOnAsync(seed, cancellationToken).ConfigureAwait(false);
        await PlayKnockoutPhasesAsync(seed, knockout, cancellationToken, drawn: true).ConfigureAwait(false);
    }

    /// <summary>
    /// Euro: groups 6×4 → top two of each group and the four best thirds → round of 16 population, drawn onto
    /// its places → quarters → semis → final; places 1–2 awarded; competition completed.
    /// </summary>
    /// <param name="context">Scenario context.</param>
    /// <param name="recipe">The template recipe (groups 6×4).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is completed.</returns>
    public static async Task BuildEuroAsync(
        ScenarioContext context,
        CompetitionRecipe recipe,
        CancellationToken cancellationToken = default)
    {
        var seed = await CompetitionSeed.CreateFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        var roundOf16 = await AddDrawnRoundOf16Async(seed, cancellationToken).ConfigureAwait(false);
        var knockout = await AddKnockoutPhasesAsync(
                seed,
                roundOf16,
                [(8, "Quarts de finale"), (4, "Demi-finales"), (2, "Finale")],
                cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(knockout[^1]).AwardPlacesAsync(1, 2, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups)
            .QualifyGroupsAndBestRankedToPopulationAsync(roundOf16, 2, 3, 4, cancellationToken)
            .ConfigureAwait(false);

        await PlayGroupsThenRoundOf16Async(seed, groups, roundOf16, cancellationToken).ConfigureAwait(false);
        await PlayKnockoutPhasesAsync(seed, knockout, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// World Cup: groups 8×4 → top two of each group → round of 16 population, drawn onto its places →
    /// quarters → semis, whose winners play the final and losers the third-place match; places 1–4 awarded;
    /// competition completed.
    /// </summary>
    /// <param name="context">Scenario context.</param>
    /// <param name="recipe">The template recipe (groups 8×4).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is completed.</returns>
    public static async Task BuildWorldCupAsync(
        ScenarioContext context,
        CompetitionRecipe recipe,
        CancellationToken cancellationToken = default)
    {
        var seed = await CompetitionSeed.CreateFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        var roundOf16 = await AddDrawnRoundOf16Async(seed, cancellationToken).ConfigureAwait(false);
        var knockout = await AddKnockoutPhasesAsync(
                seed,
                roundOf16,
                [(8, "Quarts de finale"), (4, "Demi-finales")],
                cancellationToken)
            .ConfigureAwait(false);
        var semi = knockout[^1];
        var final = await AddKnockoutPhaseAsync(seed, 2, "Finale", cancellationToken).ConfigureAwait(false);
        var bronze = await AddKnockoutPhaseAsync(seed, 2, "Match pour la 3e place", cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(semi)
            .RouteAsync([(ProgressionOutcome.Winner, final), (ProgressionOutcome.Loser, bronze)], cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(final).AwardPlacesAsync(1, 2, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(bronze).AwardPlacesAsync(3, 4, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups).QualifyGroupsToPopulationAsync(roundOf16, 1, 2, cancellationToken)
            .ConfigureAwait(false);

        await PlayGroupsThenRoundOf16Async(seed, groups, roundOf16, cancellationToken).ConfigureAwait(false);
        await PlayKnockoutPhasesAsync(seed, knockout, cancellationToken, false).ConfigureAwait(false);
        await PlayPhaseAsync(seed.FocusStage(bronze), cancellationToken).ConfigureAwait(false);
        await seed.CompleteStageAsync(cancellationToken).ConfigureAwait(false);
        await PlayPhaseAsync(seed.FocusStage(final), cancellationToken).ConfigureAwait(false);
        await seed.CompleteAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Round of 16 knockout phase whose places are filled by a random draw.</summary>
    private static async Task<StageId> AddDrawnRoundOf16Async(CompetitionSeed seed, CancellationToken cancellationToken)
    {
        var groups = seed.PrimaryStageId!.Value;
        var roundOf16 = await AddKnockoutPhaseAsync(seed, 16, "Huitièmes de finale", cancellationToken)
            .ConfigureAwait(false);

        // Draw rules are a structure edit: only possible while the competition is Draft.
        await seed.FocusStage(roundOf16).UseRandomDrawRulesAsync(cancellationToken).ConfigureAwait(false);
        seed.FocusStage(groups);
        return roundOf16;
    }

    /// <summary>
    /// Adds one single-leg knockout phase per <paramref name="phases" /> entry, each fed by the previous phase's
    /// winners, the first by <paramref name="source" />: on its places (Prog Auto Place), or into its population
    /// for a draw when <paramref name="drawn" />.
    /// </summary>
    private static async Task<IReadOnlyList<StageId>> AddKnockoutPhasesAsync(
        CompetitionSeed seed,
        StageId source,
        IReadOnlyList<(int Teams, string Name)> phases,
        CancellationToken cancellationToken,
        bool drawn = false)
    {
        var added = new List<StageId>(phases.Count);
        var previous = source;
        foreach (var (teams, name) in phases)
        {
            var phase = await AddKnockoutPhaseAsync(seed, teams, name, cancellationToken).ConfigureAwait(false);
            if (drawn)
            {
                // Draw rules are a structure edit: only possible while the competition is Draft.
                await seed.FocusStage(phase).UseRandomDrawRulesAsync(cancellationToken).ConfigureAwait(false);
                await seed.FocusStage(previous).SendWinnersToPopulationAsync(phase, cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                await seed.FocusStage(previous).SendWinnersToAsync(phase, cancellationToken).ConfigureAwait(false);
            }

            added.Add(phase);
            previous = phase;
        }

        return added;
    }

    private static async Task<StageId> AddKnockoutPhaseAsync(
        CompetitionSeed seed,
        int teams,
        string name,
        CancellationToken cancellationToken)
    {
        var phase = await seed.AddStageAsync(StructureIntent.Cup(teams, name), cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(phase).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        return phase;
    }

    /// <summary>
    /// Prepares and starts the competition, plays the groups and applies their qualification, then draws the
    /// round of 16 and plays it.
    /// </summary>
    private static async Task PlayGroupsThenRoundOf16Async(
        CompetitionSeed seed,
        StageId groups,
        StageId roundOf16,
        CancellationToken cancellationToken)
    {
        await seed.FocusStage(groups).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.ScheduleKickoffsAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
        await seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        await seed.CompleteStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(roundOf16).DrawPlacesAsync(cancellationToken).ConfigureAwait(false);
        await PlayPhaseAsync(seed, cancellationToken).ConfigureAwait(false);
        await PlayAndSendOnAsync(seed, cancellationToken, false).ConfigureAwait(false);
    }

    /// <summary>
    /// Plays each knockout phase in turn, drawing its places first when <paramref name="drawn" />, and sends its
    /// winners on; the last one completes the competition unless <paramref name="last" /> is false.
    /// </summary>
    private static async Task PlayKnockoutPhasesAsync(
        CompetitionSeed seed,
        IReadOnlyList<StageId> phases,
        CancellationToken cancellationToken,
        bool last = true,
        bool drawn = false)
    {
        if (drawn)
        {
            foreach (var phase in phases)
            {
                await DrawThenPlayAsync(seed.FocusStage(phase), phase == phases[^1], cancellationToken)
                    .ConfigureAwait(false);
            }

            return;
        }

        var played = last ? phases.Count - 1 : phases.Count;
        for (var index = 0; index < played; index++)
        {
            await PlayPhaseAsync(seed.FocusStage(phases[index]), cancellationToken).ConfigureAwait(false);
            await PlayAndSendOnAsync(seed, cancellationToken, false).ConfigureAwait(false);
        }

        if (last)
        {
            await PlayPhaseAsync(seed.FocusStage(phases[^1]), cancellationToken).ConfigureAwait(false);
            await seed.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Draws the current phase's places, plays it, then completes the competition (last) or sends its winners on.</summary>
    private static async Task DrawThenPlayAsync(CompetitionSeed seed, bool last, CancellationToken cancellationToken)
    {
        await seed.DrawPlacesAsync(cancellationToken).ConfigureAwait(false);
        await PlayPhaseAsync(seed, cancellationToken).ConfigureAwait(false);
        if (last)
        {
            await seed.CompleteAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        await PlayAndSendOnAsync(seed, cancellationToken, false).ConfigureAwait(false);
    }

    /// <summary>Prepares the current phase, schedules its kickoffs, starts it and plays it to the end.</summary>
    private static async Task PlayPhaseAsync(CompetitionSeed seed, CancellationToken cancellationToken)
    {
        await seed.PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.ScheduleKickoffsAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Plays the current (started) phase when <paramref name="play" />, applies its progressions and completes it.</summary>
    private static async Task PlayAndSendOnAsync(
        CompetitionSeed seed,
        CancellationToken cancellationToken,
        bool play = true)
    {
        if (play)
        {
            await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
        }

        await seed.ApplyProgressionsAsync(cancellationToken).ConfigureAwait(false);
        await seed.CompleteStageAsync(cancellationToken).ConfigureAwait(false);
    }
}
