// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundStartGate.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Cup Ready → Running: entry-round placement and materialized entry matches must be complete.
/// </summary>
internal static class CupEntryRoundStartGate
{
    internal static void EnsureEntryRoundReady(
        Stage stage,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants) =>
        CupEntryRoundStartRules.EnsureEntryRoundReady(stage, materializedParticipants);
}
