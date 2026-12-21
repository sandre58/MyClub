// -----------------------------------------------------------------------
// <copyright file="SchedulingResult.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Scheduling;

/// <summary>
/// Result of <see cref="ScheduleGenerator"/>, qualified by a <see cref="SchedulingOutcome"/>.
/// </summary>
public sealed class SchedulingResult
{
    private readonly SchedulingValidationError[] _errors;

    private SchedulingResult(
        SchedulingOutcome outcome,
        Schedule? schedule,
        IReadOnlyList<SchedulingValidationError>? errors)
    {
        Outcome = outcome;
        Schedule = schedule;
        _errors = errors is null ? [] : [.. errors];
    }

    /// <summary>
    /// Gets the outcome of the run.
    /// </summary>
    public SchedulingOutcome Outcome { get; }

    /// <summary>
    /// Gets a value indicating whether the request is structurally invalid.
    /// </summary>
    public bool IsInvalidRequest => Outcome == SchedulingOutcome.InvalidRequest;

    /// <summary>
    /// Gets a value indicating whether no admissible complete schedule exists.
    /// </summary>
    public bool IsNoSolution => Outcome == SchedulingOutcome.NoSolution;

    /// <summary>
    /// Gets a value indicating whether the search budget ran out before a conclusion.
    /// </summary>
    public bool IsSearchLimitReached => Outcome == SchedulingOutcome.SearchLimitReached;

    /// <summary>
    /// Gets a value indicating whether a complete schedule was found.
    /// </summary>
    public bool IsSuccess => Outcome == SchedulingOutcome.Success;

    /// <summary>
    /// Gets the schedule when <see cref="IsSuccess"/>; otherwise <see langword="null" />.
    /// </summary>
    public Schedule? Schedule { get; }

    /// <summary>
    /// Gets structured errors when <see cref="IsInvalidRequest"/>; otherwise empty.
    /// </summary>
    public IReadOnlyList<SchedulingValidationError> Errors => _errors;

    /// <summary>
    /// Creates a success outcome.
    /// </summary>
    public static SchedulingResult Success(Schedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        return new SchedulingResult(SchedulingOutcome.Success, schedule, null);
    }

    /// <summary>
    /// Creates a no-solution outcome.
    /// </summary>
    public static SchedulingResult NoSolution() => new(SchedulingOutcome.NoSolution, null, null);

    /// <summary>
    /// Creates a search-limit-reached outcome.
    /// </summary>
    public static SchedulingResult SearchLimitReached() => new(SchedulingOutcome.SearchLimitReached, null, null);

    /// <summary>
    /// Creates an invalid-request outcome.
    /// </summary>
    public static SchedulingResult InvalidRequest(IReadOnlyList<SchedulingValidationError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return errors.Count == 0
            ? throw new ArgumentException("InvalidRequest requires at least one error.", nameof(errors))
            : new SchedulingResult(SchedulingOutcome.InvalidRequest, null, errors);
    }
}
