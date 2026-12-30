// -----------------------------------------------------------------------
// <copyright file="GenerateNextRoundResponse.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for <c>POST /api/stages/{stageId}/swiss/generate-next-round</c>.
/// </summary>
/// <param name="RoundIndex">Swiss round / Matchday number generated.</param>
/// <param name="CreatedCount">Number of Match aggregates created in this call.</param>
/// <param name="AttachedMatchIds">Match identities created.</param>
/// <param name="ByeEntryId">Bye recipient when N odd; otherwise null.</param>
public sealed record GenerateNextRoundResponse(
    int RoundIndex,
    int CreatedCount,
    IReadOnlyList<Guid> AttachedMatchIds,
    Guid? ByeEntryId);
