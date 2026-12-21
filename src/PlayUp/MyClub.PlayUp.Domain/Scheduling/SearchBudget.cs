// -----------------------------------------------------------------------
// <copyright file="SearchBudget.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Scheduling;

/// <summary>
/// Deterministic work limit for the schedule search, counted in search steps. One step is one candidate
/// placement examined, either as a search choice or while counting the free capacity left for a group of
/// interchangeable targets.
/// </summary>
public sealed record SearchBudget
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SearchBudget"/> class.
    /// </summary>
    /// <param name="maxSteps">Maximum number of search steps (&gt; 0).</param>
    public SearchBudget(long maxSteps)
    {
        if (maxSteps <= 0)
        {
            throw new DomainException(
                "Search budget must allow at least one step.",
                SchedulingErrorCodes.SearchBudgetInvalid);
        }

        MaxSteps = maxSteps;
    }

    /// <summary>
    /// Gets the maximum number of search steps.
    /// </summary>
    public long MaxSteps { get; }
}
