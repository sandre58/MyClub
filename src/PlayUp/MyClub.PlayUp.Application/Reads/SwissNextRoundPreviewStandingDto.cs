// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPreviewStandingDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Compact standing line for the Swiss next-round preview (engine rank and points).
/// </summary>
public sealed record SwissNextRoundPreviewStandingDto(
    Guid EntryId,
    int Rank,
    int Points);
