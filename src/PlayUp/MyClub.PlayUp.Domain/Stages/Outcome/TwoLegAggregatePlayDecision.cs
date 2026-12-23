// -----------------------------------------------------------------------
// <copyright file="TwoLegAggregatePlayDecision.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Result of evaluating two-legged play scores (aggregate and optional away goals).
/// </summary>
public enum TwoLegAggregatePlayDecision
{
    /// <summary>Entry A leads on aggregate or away goals.</summary>
    EntryAWins,

    /// <summary>Entry B leads on aggregate or away goals.</summary>
    EntryBWins,

    /// <summary>Aggregate and away goals (when active) leave the confrontation level.</summary>
    StillLevel
}
