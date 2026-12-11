// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPreviewByeDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Optional bye in a Swiss next-round preview.
/// </summary>
public sealed record SwissNextRoundPreviewByeDto(
    Guid EntryId,
    string DisplayName);
