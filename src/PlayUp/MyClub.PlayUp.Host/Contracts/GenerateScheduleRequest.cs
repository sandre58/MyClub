// -----------------------------------------------------------------------
// <copyright file="GenerateScheduleRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for generating a schedule proposal.
/// </summary>
/// <remarks><c>TimeZoneId</c> is part of the wire contract and is not used to generate the schedule.</remarks>
public sealed record GenerateScheduleRequest(
    [property: JsonRequired] DateTimeOffset HorizonStart,
    [property: JsonRequired] DateTimeOffset HorizonEnd,
    [property: JsonRequired] int GranularityMinutes,
    string? TimeZoneId,
    [property: JsonRequired] IReadOnlyList<Guid> ResourceIds,
    IReadOnlyList<Guid>? TargetMatchIds = null,
    int MatchDurationMinutes = 90);
