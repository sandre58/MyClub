// -----------------------------------------------------------------------
// <copyright file="SetCompetitionScheduleRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for setting declared competition schedule (both null clears).
/// </summary>
/// <param name="ScheduledStart">Declared start.</param>
/// <param name="ScheduledEnd">Declared end.</param>
public sealed record SetCompetitionScheduleRequest(
    [property: JsonRequired] DateTimeOffset? ScheduledStart,
    [property: JsonRequired] DateTimeOffset? ScheduledEnd);
