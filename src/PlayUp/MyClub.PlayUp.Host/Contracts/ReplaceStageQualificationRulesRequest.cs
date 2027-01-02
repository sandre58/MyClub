// -----------------------------------------------------------------------
// <copyright file="ReplaceStageQualificationRulesRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for replacing qualification rules on a stage (intents authoring SoT).
/// </summary>
/// <param name="ExpectedVersion">
/// Version of the stored rules the change is based on, as returned by the structure view.
/// </param>
/// <param name="Intents">
/// Authoring intents. A non-empty list replaces rules. Absent, null, or empty is accepted only when
/// <paramref name="Clear" /> is <see langword="true" />.
/// </param>
/// <param name="Clear">
/// When <see langword="true" />, clears rules. Mutually exclusive with a non-empty <paramref name="Intents" /> list.
/// </param>
public sealed record ReplaceStageQualificationRulesRequest(
    [property: JsonRequired] string ExpectedVersion,
    IReadOnlyList<QualificationIntentRequest>? Intents = null,
    bool Clear = false);

/// <summary>
/// One HTTP qualification authoring intent (destination = peer Population or Place).
/// </summary>
public sealed record QualificationIntentRequest(
    [property: JsonRequired] Guid IntentId,
    [property: JsonRequired] int Order,
    [property: JsonRequired] QualificationIntentSourceKind SourceKind,
    [property: JsonRequired] int PositionFrom,
    [property: JsonRequired] int PositionTo,
    [property: JsonRequired] Guid DestinationStageId,
    Guid? GroupId = null,
    int? AcrossGroupsPosition = null,
    int? MinimumPoints = null,
    IReadOnlyList<string>? DestinationSlotKeys = null,
    IReadOnlyList<Guid>? DestinationGroupIds = null,
    bool DestinationForm = false);
