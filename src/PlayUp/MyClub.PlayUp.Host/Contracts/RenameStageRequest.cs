// -----------------------------------------------------------------------
// <copyright file="RenameStageRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP body for renaming a stage.</summary>
/// <param name="Name">New display name.</param>
public sealed record RenameStageRequest([property: JsonRequired] string Name);

/// <summary>HTTP body for adding a matchday.</summary>
/// <param name="Number">Optional 1-based number; next available when omitted.</param>
public sealed record AddStageMatchdayRequest(int? Number = null);

/// <summary>HTTP response after adding a matchday.</summary>
public sealed record AddStageMatchdayResponse(Guid MatchdayId, int Number);

/// <summary>HTTP body for adding a group.</summary>
/// <param name="Name">Optional group name; A/B/… when omitted.</param>
/// <param name="Capacity">Declared seat capacity (≥ 2). When omitted, reuses the shared capacity of existing groups.</param>
public sealed record AddStageGroupRequest(string? Name = null, int? Capacity = null);

/// <summary>HTTP response after adding a group.</summary>
public sealed record AddStageGroupResponse(Guid GroupId, string Name, int Capacity);

/// <summary>HTTP body for changing one group's declared capacity.</summary>
/// <param name="Capacity">New capacity (≥ 2).</param>
public sealed record SetGroupCapacityRequest([property: JsonRequired] int Capacity);

/// <summary>HTTP body for match generation format.</summary>
/// <param name="Format">SingleRoundRobin | DoubleRoundRobin.</param>
public sealed record ReplaceStageMatchGenerationFormatRequest(string? Format);

/// <summary>HTTP body for Swiss planned rounds.</summary>
/// <param name="RoundCount">Planned Swiss rounds K (≥ 1).</param>
/// <param name="TeamCount">When set and different from the stored N, the change is refused.</param>
public sealed record ReplaceStageSwissSettingsRequest([property: JsonRequired] int RoundCount, int? TeamCount = null);
