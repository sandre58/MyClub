// -----------------------------------------------------------------------
// <copyright file="SwissGenerateNextRoundReadinessDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Shared Swiss next-round readiness (Overview, Structure hub, preview).
/// </summary>
public sealed record SwissGenerateNextRoundReadinessDto(
    bool Ready,
    IReadOnlyList<string> BlockerCodes,
    int NextRoundIndex,
    int GeneratedRoundCount,
    int PlannedRoundCount);
