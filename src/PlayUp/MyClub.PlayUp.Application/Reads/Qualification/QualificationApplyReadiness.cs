// -----------------------------------------------------------------------
// <copyright file="QualificationApplyReadiness.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Shared apply-qualification readiness consulted by Overview.
/// The apply command will use the same predicate when the unplayed-source refusal is added.
/// </summary>
internal static class QualificationApplyReadiness
{
    /// <summary>
    /// Whether a counting match of <paramref name="source"/> is still neither played nor cancelled.
    /// Apply qualification currently accepts a provisional standing, so this predicate does not block.
    /// </summary>
    internal static bool HasOpenCountingMatch(
        Stage source,
        IReadOnlyList<MatchAttentionSlice> matches)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(matches);
        _ = source;
        _ = matches;
        return false;
    }
}
