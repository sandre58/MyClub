// -----------------------------------------------------------------------
// <copyright file="SchedulingOutcome.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Scheduling;

/// <summary>
/// Outcome of a <see cref="ScheduleGenerator"/> run.
/// </summary>
public enum SchedulingOutcome
{
    /// <summary>
    /// A complete schedule was found.
    /// </summary>
    Success,

    /// <summary>
    /// The search space was fully explored and no admissible complete schedule exists.
    /// </summary>
    NoSolution,

    /// <summary>
    /// The request is structurally invalid.
    /// </summary>
    InvalidRequest,

    /// <summary>
    /// The search budget ran out before a schedule was found or ruled out; nothing is known about feasibility.
    /// </summary>
    SearchLimitReached,
}
