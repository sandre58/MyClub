// -----------------------------------------------------------------------
// <copyright file="ICompetitionRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// Persistence port for the Competition aggregate.
/// </summary>
public interface ICompetitionRepository
{
    /// <summary>
    /// Loads a tracked competition for command paths that mutate the aggregate.
    /// </summary>
    /// <param name="id">The competition identity.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The tracked competition, or <see langword="null" />.</returns>
    Task<Competition?> GetByIdForUpdateAsync(CompetitionId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads a competition without change tracking for read-only queries.
    /// </summary>
    /// <param name="id">The competition identity.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The competition snapshot, or <see langword="null" />.</returns>
    Task<Competition?> GetByIdReadOnlyAsync(CompetitionId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Projects the competition status without loading the aggregate, or <see langword="null"/> when not found.
    /// </summary>
    Task<CompetitionStatus?> GetStatusReadOnlyAsync(CompetitionId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Projects the disciplinary rules without loading entries, or <see langword="null"/> when not found.
    /// </summary>
    Task<DisciplinaryRules?> GetDisciplinaryRulesReadOnlyAsync(
        CompetitionId id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Projects one entry and its declared members, or <see langword="null"/> when the competition has no such entry.
    /// </summary>
    Task<MatchSheetEntry?> GetMatchSheetEntryReadOnlyAsync(
        CompetitionId id,
        EntryId entryId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists every competition with its entries, without stage hydration.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Competitions ordered by name, then identity.</returns>
    Task<IReadOnlyList<Competition>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the rows of the organizer Competition List without loading entries or rosters.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Rows ordered by name, then identity.</returns>
    Task<IReadOnlyList<CompetitionListRow>> ListRowsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts ordered stage rows for a competition without loading the aggregate.
    /// The extra query is on the write path: replacing qualification rules on a
    /// <see cref="StageStatus.Running"/> stage that has no qualification Apply on its own graph.
    /// Structure reads do not call it.
    /// </summary>
    /// <param name="id">The competition identity.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The number of stage references. Zero when the competition has none.</returns>
    Task<int> CountStagesReadOnlyAsync(CompetitionId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new competition to the current unit of work.
    /// </summary>
    /// <param name="competition">The competition to add.</param>
    void Add(Competition competition);

    /// <summary>
    /// Deletes a tracked competition with its stages, matches, draws, schedules and penalties.
    /// Must run inside the competition's exclusive write: rows are removed immediately, in its transaction.
    /// </summary>
    /// <param name="competition">The competition to delete, loaded for update.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A task that completes when the competition is queued for removal and its stored content is gone.</returns>
    Task DeleteAsync(Competition competition, CancellationToken cancellationToken = default);
}
