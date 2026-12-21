// -----------------------------------------------------------------------
// <copyright file="ScheduleProposalDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Scheduling;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Read-friendly schedule generation outcome (not persisted).
/// <see cref="Outcome"/> is the full outcome; the boolean flags are kept for existing clients
/// and are all false when the outcome is <see cref="SchedulingOutcome.SearchLimitReached"/>.
/// </summary>
public sealed record ScheduleProposalDto(
    bool IsSuccess,
    bool IsNoSolution,
    bool IsInvalidRequest,
    IReadOnlyList<ScheduleAssignmentDto> Assignments,
    SchedulingOutcome Outcome);

/// <summary>One proposed placement.</summary>
public sealed record ScheduleAssignmentDto(Guid MatchId, DateTimeOffset Start, Guid ResourceId);
