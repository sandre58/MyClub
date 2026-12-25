// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.Lifecycle.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Development.Pipeline;

public sealed partial class CompetitionSeed
{
    /// <summary>
    /// Prepare stage → materialize matches → prepare competition (Structure “Prêt”).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareAsync(CancellationToken cancellationToken = default)
    {
        await PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        await _useCases.PrepareCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Prepares the current stage and materializes its matches (cup: from occupied slots).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareStageAsync(CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        Tick(TimeSpan.FromHours(1));
        await _useCases.PrepareStageAsync(stageId, cancellationToken).ConfigureAwait(false);
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        if (stage.IsSwiss)
        {
            // Swiss round 1 comes from the cases (MaterializeSwissRoundOneAsync), later rounds from GenerateNextRound.
            return this;
        }

        if (IsCup(stage))
        {
            await _useCases.MaterializeCupFromOccupiedSlotsAsync(stageId, null, true, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            await _useCases.MaterializeMatchesAsync(stageId, cancellationToken).ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Starts the current stage then the competition.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> StartAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(1));
        await _useCases.StartStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        await _useCases.StartCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Starts the current stage only (later stage of a Running competition).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> StartStageAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(1));
        await _useCases.StartStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Completes the current stage only (the competition keeps running).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> CompleteStageAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.CompleteStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Completes the primary stage then the competition (normal completion).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> CompleteAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.CompleteStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        await _useCases.CompleteCompetitionAsync(Id, CompletionMode.Normal, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Suspends the current stage only; the competition keeps running.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> SuspendStageAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.SuspendStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Suspends the primary stage then the competition.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> SuspendAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.SuspendStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        await _useCases.SuspendCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Archives a completed competition.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ArchiveAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(1));
        await _useCases.ArchiveCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Applies <see cref="SeedProgress"/> to a started competition: prepared = 0 %, running = 50 %,
    /// finished = 100 % + completion.
    /// </summary>
    /// <param name="progress">Requested progress.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ApplyProgressAsync(
        SeedProgress progress,
        CancellationToken cancellationToken = default) =>
        (await RequireStageAsync(cancellationToken).ConfigureAwait(false)).IsSwiss
            ? await ApplySwissProgressAsync(progress, cancellationToken).ConfigureAwait(false)
            : progress switch
            {
                SeedProgress.Prepared => this,
                SeedProgress.Running => await PlayPercentAsync(50, cancellationToken).ConfigureAwait(false),
                SeedProgress.Finished => await (await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false))
                    .CompleteAsync(cancellationToken).ConfigureAwait(false),
                _ => throw new InvalidOperationException($"Unsupported seed progress '{progress}'.")
            };

    /// <summary>Prepares the current stage only (<c>PrepareStage</c>), without materializing matches.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareStageWithoutMatchesAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.PrepareStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Prepares the competition (<c>PrepareCompetition</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareCompetitionAsync(CancellationToken cancellationToken = default)
    {
        await _useCases.PrepareCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }
}
