// -----------------------------------------------------------------------
// <copyright file="GenerateSchedule.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: build a <see cref="SchedulingRequest"/> from Stage placements + Host inputs
/// and call <see cref="ScheduleGenerator.Generate"/>. Does not mutate Stage, Match, or placements.
/// </summary>
public static class GenerateSchedule
{
    /// <summary>
    /// Generates a schedule proposal for the given targets.
    /// </summary>
    /// <param name="input">Scheduling inputs and optional constraints.</param>
    /// <param name="cancellationToken">Stops the search with <see cref="OperationCanceledException"/>.</param>
    /// <returns>Domain <see cref="SchedulingResult"/> (Success / NoSolution / InvalidRequest / SearchLimitReached).</returns>
    public static SchedulingResult Execute(
        GenerateScheduleInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(input.Stage);
        ArgumentNullException.ThrowIfNull(input.TargetMatchIds);
        ArgumentNullException.ThrowIfNull(input.Horizon);
        ArgumentNullException.ThrowIfNull(input.TimeGranularity);
        ArgumentNullException.ThrowIfNull(input.Matches);
        ArgumentNullException.ThrowIfNull(input.Resources);

        EnsureTargetsAttached(input.Stage, input.TargetMatchIds);

        var existing = BuildExistingSchedule(input);

        var request = new SchedulingRequest(
            input.Horizon,
            input.TimeGranularity,
            input.Matches,
            input.Resources,
            existing,
            input.TargetMatchIds,
            input.MinimumGapBetweenMatches,
            input.Precedences,
            input.SameStarts,
            input.MinimumSeparations,
            input.SearchBudget);

        return ScheduleGenerator.Generate(request, cancellationToken);
    }

    private static void EnsureTargetsAttached(Stage stage, IReadOnlyList<MatchId> targetMatchIds)
    {
        foreach (var targetId in targetMatchIds)
        {
            if (!stage.HasMatch(targetId))
            {
                throw new ApplicationFailureException(
                    $"Target match '{targetId}' is not attached to stage '{stage.Id}'.",
                    ApplicationErrorCodes.ScheduleGenerationFailure);
            }
        }
    }

    private static Schedule BuildExistingSchedule(GenerateScheduleInput input) =>
        new(
            input.ExistingAssignments ??
            [
                .. input.ExistingPlacements.Select(p => new ScheduleAssignment(p.MatchId, p.ResourceId, p.Start))
            ]);
}
