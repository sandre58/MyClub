// -----------------------------------------------------------------------
// <copyright file="RecordedGoalsExpectation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Matches;

/// <summary>
/// Refuses a new goal when the match holds one the caller has not seen, which could be the same goal.
/// A goal removed in the meantime is ignored. Callers check it under the competition lock.
/// </summary>
internal static class RecordedGoalsExpectation
{
    public static void Ensure(Match match, IReadOnlyCollection<GoalId> known)
    {
        if (match.RecordedGoals.All(goal => known.Contains(goal.Id)))
        {
            return;
        }

        throw new ApplicationFailureException(
            "A goal has been recorded since the goals were read.",
            ApplicationErrorCodes.RecordedGoalsChanged);
    }
}
