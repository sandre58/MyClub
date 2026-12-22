// -----------------------------------------------------------------------
// <copyright file="BackfillResolutionProvenanceCategoryCounts.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Witness counts written during a backfill run, broken down by provenance kind.
/// </summary>
/// <param name="Direct">Slots with verified direct-assignment provenance.</param>
/// <param name="Qualification">Qualification replay witnesses.</param>
/// <param name="Progression">Progression replay witnesses.</param>
/// <param name="Draw">Published draw witnesses.</param>
/// <param name="Unverified">Explicit unverified witnesses.</param>
public sealed record BackfillResolutionProvenanceCategoryCounts(
    int Direct,
    int Qualification,
    int Progression,
    int Draw,
    int Unverified);
