// -----------------------------------------------------------------------
// <copyright file="IStageScheduleRepository.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// Persistence port for the <see cref="StageSchedule"/> aggregate.
/// </summary>
public interface IStageScheduleRepository
{
    /// <summary>
    /// Loads the calendar schedule of a stage for update, or <see langword="null"/> when the stage has none.
    /// Returns the tracked instance when it is already tracked by the current unit of work.
    /// </summary>
    /// <param name="stageId">The stage identity.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The tracked schedule, or <see langword="null"/>.</returns>
    Task<StageSchedule?> FindScheduleForUpdateAsync(StageId stageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads tracked calendar schedules keyed by stage identity. Stages without a schedule are absent.
    /// </summary>
    /// <param name="stageIds">Stage identities.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Schedules by stage identity.</returns>
    Task<IReadOnlyDictionary<StageId, StageSchedule>> GetSchedulesForUpdateAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads read-only calendar schedules keyed by stage identity. Stages without a schedule are absent.
    /// </summary>
    /// <param name="stageIds">Stage identities.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Schedules by stage identity.</returns>
    Task<IReadOnlyDictionary<StageId, StageSchedule>> GetSchedulesReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new calendar schedule to the current unit of work.
    /// </summary>
    /// <param name="schedule">The schedule to add.</param>
    void AddSchedule(StageSchedule schedule);
}
