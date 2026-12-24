// -----------------------------------------------------------------------
// <copyright file="ApplyScheduleRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Reads;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for applying a schedule proposal.
/// </summary>
/// <remarks><c>MatchDurationMinutes</c> is used to check overlaps; it is not stored.</remarks>
public sealed record ApplyScheduleRequest(
    [property: JsonRequired] IReadOnlyList<ScheduleAssignmentDto> Assignments,
    [property: JsonRequired] IReadOnlyList<Guid> TargetMatchIds,
    int MatchDurationMinutes = 90);
