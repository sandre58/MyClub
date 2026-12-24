// -----------------------------------------------------------------------
// <copyright file="MatchLoadProfile.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// Controls how much match data is loaded for a competition-scoped read bundle.
/// </summary>
public enum MatchLoadProfile
{
    /// <summary>No match data.</summary>
    None = 0,

    /// <summary>Minimal slice for Needs Attention (status, sides, result when finished).</summary>
    AttentionSlice = 1,

    /// <summary>List projection without sheet owned collections.</summary>
    SummaryRow = 2,
}
