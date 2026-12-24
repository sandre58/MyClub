// -----------------------------------------------------------------------
// <copyright file="IStageDrawsRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// Persistence port for the <see cref="StageDraws"/> aggregate.
/// </summary>
public interface IStageDrawsRepository
{
    /// <summary>
    /// Loads the draws of a stage for update, or <see langword="null"/> when the stage has none.
    /// Returns the tracked instance when the draws are already tracked by the current unit of work.
    /// </summary>
    /// <param name="stageId">The stage identity.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The tracked draws, or <see langword="null"/>.</returns>
    Task<StageDraws?> FindDrawsForUpdateAsync(StageId stageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads tracked draws keyed by stage identity. Stages without draws are absent.
    /// </summary>
    /// <param name="stageIds">Stage identities.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Draws by stage identity.</returns>
    Task<IReadOnlyDictionary<StageId, StageDraws>> GetDrawsForUpdateAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads read-only draws keyed by stage identity. Stages without draws are absent.
    /// </summary>
    /// <param name="stageIds">Stage identities.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Draws by stage identity.</returns>
    Task<IReadOnlyDictionary<StageId, StageDraws>> GetDrawsReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds the draws of a stage to the current unit of work.
    /// </summary>
    /// <param name="draws">The draws to add.</param>
    void AddDraws(StageDraws draws);
}
