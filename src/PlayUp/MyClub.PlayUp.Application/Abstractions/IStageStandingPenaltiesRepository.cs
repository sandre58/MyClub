// -----------------------------------------------------------------------
// <copyright file="IStageStandingPenaltiesRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// Persistence port for the <see cref="StageStandingPenalties"/> aggregate.
/// </summary>
public interface IStageStandingPenaltiesRepository
{
    /// <summary>
    /// Loads the standing penalties of a stage for update, or <see langword="null"/> when the stage has none.
    /// Returns the tracked instance when it is already tracked by the current unit of work.
    /// </summary>
    /// <param name="stageId">The stage identity.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The tracked penalties aggregate, or <see langword="null"/>.</returns>
    Task<StageStandingPenalties?> FindStandingPenaltiesForUpdateAsync(
        StageId stageId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads read-only standing penalties keyed by stage identity. Stages without penalties are absent.
    /// </summary>
    /// <param name="stageIds">Stage identities.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Penalties by stage identity.</returns>
    Task<IReadOnlyDictionary<StageId, StageStandingPenalties>> GetStandingPenaltiesReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new standing penalties aggregate to the current unit of work.
    /// </summary>
    /// <param name="penalties">The penalties aggregate to add.</param>
    void AddStandingPenalties(StageStandingPenalties penalties);
}
