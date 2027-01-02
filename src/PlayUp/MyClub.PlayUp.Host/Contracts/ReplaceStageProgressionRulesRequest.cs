// -----------------------------------------------------------------------
// <copyright file="ReplaceStageProgressionRulesRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for replacing progression rules on a stage (intents authoring SoT).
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
public sealed record ReplaceStageProgressionRulesRequest(
    [property: JsonRequired] string ExpectedVersion,
    IReadOnlyList<ProgressionIntentRequest>? Intents = null,
    bool Clear = false);

/// <summary>
/// One HTTP progression intent.
/// </summary>
public sealed record ProgressionIntentRequest(
    Guid? IntentId,
    [property: JsonRequired] int Order,
    [property: JsonRequired] Guid RoundId,
    [property: JsonRequired] ProgressionOutcome Outcome,
    [property: JsonRequired] Guid DestinationStageId,
    IReadOnlyList<string>? DestinationSlotKeys = null,
    IReadOnlyList<Guid>? DestinationGroupIds = null,
    bool DestinationForm = false);
