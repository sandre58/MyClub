// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPreviewPairDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// One home / away pairing in a Swiss next-round preview.
/// </summary>
public sealed record SwissNextRoundPreviewPairDto(
    Guid HomeEntryId,
    string HomeDisplayName,
    Guid AwayEntryId,
    string AwayDisplayName);
