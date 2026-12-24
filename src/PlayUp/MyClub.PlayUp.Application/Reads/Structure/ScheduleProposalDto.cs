// -----------------------------------------------------------------------
// <copyright file="ScheduleProposalDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Scheduling;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Read-friendly schedule generation outcome (not persisted).
/// <see cref="Outcome"/> is the full outcome; the boolean flags are kept for existing clients
/// and are all false when the outcome is <see cref="SchedulingOutcome.SearchLimitReached"/>.
/// <see cref="Errors"/> is filled only when the outcome is <see cref="SchedulingOutcome.InvalidRequest"/>;
/// otherwise it is empty.
/// </summary>
public sealed record ScheduleProposalDto(
    bool IsSuccess,
    bool IsNoSolution,
    bool IsInvalidRequest,
    IReadOnlyList<ScheduleAssignmentDto> Assignments,
    SchedulingOutcome Outcome,
    IReadOnlyList<ScheduleValidationErrorDto> Errors);

/// <summary>One proposed placement.</summary>
public sealed record ScheduleAssignmentDto(
    [property: JsonRequired] Guid MatchId,
    [property: JsonRequired] DateTimeOffset Start,
    [property: JsonRequired] Guid ResourceId);

/// <summary>
/// One reason a schedule generation request is invalid.
/// <see cref="Code"/> is contractual; <see cref="Message"/> is a diagnostic English text and is not.
/// <see cref="Subjects"/> holds the match or resource ids (GUID strings) the error refers to, if any.
/// </summary>
public sealed record ScheduleValidationErrorDto(string Code, string Message, IReadOnlyList<string> Subjects);
