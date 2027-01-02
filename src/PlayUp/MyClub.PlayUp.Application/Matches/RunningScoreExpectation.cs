// -----------------------------------------------------------------------
// <copyright file="RunningScoreExpectation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Matches;

/// <summary>
/// Refuses a score-bearing write based on a running score that is no longer the current one.
/// Callers check it under the competition lock.
/// </summary>
internal static class RunningScoreExpectation
{
    public static void Ensure(Match match, RunningScore? expected)
    {
        if (match.RunningScore == expected)
        {
            return;
        }

        throw new ApplicationFailureException(
            "The running score has changed since it was read.",
            ApplicationErrorCodes.RunningScoreChanged);
    }
}
