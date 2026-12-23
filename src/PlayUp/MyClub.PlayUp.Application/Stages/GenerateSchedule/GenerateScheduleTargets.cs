// -----------------------------------------------------------------------
// <copyright file="GenerateScheduleTargets.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Resolves which matches a GenerateSchedule invocation should schedule.
/// </summary>
internal static class GenerateScheduleTargets
{
    /// <summary>
    /// Returns explicit targets or all schedulable attached matches on the stage.
    /// </summary>
    public static MatchId[] Resolve(
        Stage stage,
        IReadOnlyList<Match> loadedMatches,
        IReadOnlyList<Guid>? targetMatchIds)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(loadedMatches);

        if (targetMatchIds is { Count: > 0 })
        {
            MatchId[] requested = [.. targetMatchIds.Select(id => new MatchId(id))];
            string[] refused =
            [
                .. loadedMatches
                    .Where(match => requested.Contains(match.Id) && !ScheduleConflicts.IsSchedulable(match))
                    .Select(match => $"Match '{match.Id}' is {match.Status} and cannot be rescheduled.")
            ];
            return refused.Length > 0
                ? throw new ApplicationFailureException(
                    "GenerateSchedule targets matches that cannot be rescheduled.",
                    ApplicationErrorCodes.ScheduleGenerationFailure,
                    refused)
                : requested;
        }

        var attached = loadedMatches.Where(match => stage.HasMatch(match.Id)).ToArray();
        if (attached.Length == 0)
        {
            throw new ApplicationFailureException(
                "GenerateSchedule requires attached matches (materialize first).",
                ApplicationErrorCodes.ScheduleGenerationFailure);
        }

        MatchId[] schedulable = [.. attached.Where(ScheduleConflicts.IsSchedulable).Select(match => match.Id)];
        return schedulable.Length == 0
            ? throw new ApplicationFailureException(
                "GenerateSchedule has no match left to schedule.",
                ApplicationErrorCodes.ScheduleGenerationFailure)
            : schedulable;
    }
}
