// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPreviewDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Read-only Swiss next-round preview (pairings + fingerprint).
/// </summary>
public sealed record SwissNextRoundPreviewDto(
    bool Ready,
    IReadOnlyList<string> BlockerCodes,
    int NextRoundIndex,
    int GeneratedRoundCount,
    int PlannedRoundCount,
    IReadOnlyList<SwissNextRoundPreviewPairDto> Pairs,
    SwissNextRoundPreviewByeDto? Bye,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? PreviewFingerprint,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<SwissNextRoundPreviewStandingDto>? Standings = null);
