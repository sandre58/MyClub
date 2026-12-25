// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.Swiss.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Pipeline;

public sealed partial class CompetitionSeed
{
    /// <summary>
    /// Every entry on a case → prepare → round 1 from the cases → start (round 1 unplayed).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> StartSwissFromCasesAsync(CancellationToken cancellationToken = default)
    {
        await PlaceOnSwissCasesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        await PrepareAsync(cancellationToken).ConfigureAwait(false);
        await MaterializeSwissRoundOneAsync(cancellationToken).ConfigureAwait(false);
        return await StartAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Places the first <paramref name="count" /> active entries (registration order) on Swiss cases
    /// S1, S2… (<c>AssignEntryToSlot</c>); all of them when <paramref name="count" /> is null.
    /// </summary>
    /// <param name="count">Entries to place.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaceOnSwissCasesAsync(
        int? count = null,
        CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var entryIds = await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false);
        var placed = Math.Min(count ?? entryIds.Length, entryIds.Length);
        Tick(TimeSpan.FromMinutes(5));
        for (var index = 0; index < placed; index++)
        {
            await _useCases.AssignEntryToSlotAsync(
                    stageId,
                    SwissEntryRound.SlotKey(index + 1),
                    entryIds[index],
                    null,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Creates Swiss round 1 matches from occupied cases (<c>MaterializeCupFromOccupiedSlots</c>):
    /// the given pairs only, or the whole round when <paramref name="pairNumbers" /> is empty.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="pairNumbers">1-based pair numbers (P1, P2…).</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> MaterializeSwissRoundOneAsync(
        CancellationToken cancellationToken = default,
        params int[] pairNumbers)
    {
        ArgumentNullException.ThrowIfNull(pairNumbers);
        Tick(TimeSpan.FromMinutes(5));
        var pairKeys = pairNumbers.Length == 0 ? null : pairNumbers.Select(SwissEntryRound.PairKey).ToArray();
        await _useCases.MaterializeCupFromOccupiedSlotsAsync(
                RequireStage(),
                pairKeys,
                pairKeys is null,
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Generates the next Swiss round (<c>GenerateNextRound</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> GenerateNextRoundAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(2));
        await _useCases.GenerateNextRoundAsync(RequireStage(), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Swiss progress on a started stage (round 1 materialized): prepared = round 1 unplayed;
    /// running = round 1 played, round 2 generated and half played; finished = every planned round
    /// generated and played, then completion.
    /// </summary>
    private async Task<CompetitionSeed> ApplySwissProgressAsync(
        SeedProgress progress,
        CancellationToken cancellationToken)
    {
        var rounds = (await RequireStageAsync(cancellationToken).ConfigureAwait(false)).SwissSettings!.RoundCount;
        switch (progress)
        {
            case SeedProgress.Prepared:
                return this;
            case SeedProgress.Running:
                await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
                await GenerateNextRoundAsync(cancellationToken).ConfigureAwait(false);
                var roundTwo = (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false)).Length;
                return await PlayAsync(Math.Max(1, roundTwo / 2), cancellationToken).ConfigureAwait(false);
            case SeedProgress.Finished:
                await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
                for (var round = 2; round <= rounds; round++)
                {
                    await GenerateNextRoundAsync(cancellationToken).ConfigureAwait(false);
                    await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
                }

                return await CompleteAsync(cancellationToken).ConfigureAwait(false);
            default:
                throw new InvalidOperationException($"Unsupported seed progress '{progress}'.");
        }
    }
}
