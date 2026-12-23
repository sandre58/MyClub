// -----------------------------------------------------------------------
// <copyright file="CalculateStanding.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Standings;

/// <summary>
/// Application helper: assemble finished matches and calculate a standing view.
/// Deduction of penalty points is performed only by <see cref="StandingCalculator"/> —
/// Host/Application must supply stage penalties (<c>penaltiesByStage</c>) and must not subtract points themselves.
/// </summary>
public static class CalculateStanding
{
    /// <summary>
    /// Calculates a standing for the given participants and matches.
    /// </summary>
    /// <param name="participants">Ranking universe entries.</param>
    /// <param name="matches">Already-loaded matches (non-finished ignored).</param>
    /// <param name="rules">Standing rules.</param>
    /// <param name="penalties">
    /// Standing penalty snapshots of the ranked stage (see <see cref="ToStandingPenalties(IReadOnlyDictionary{StageId, StageStandingPenalties}, StageId)"/>).
    /// </param>
    /// <param name="filter">Match filter (default all).</param>
    /// <returns>Calculated standing view.</returns>
    public static Standing Execute(
        IReadOnlyList<EntryId> participants,
        IEnumerable<Match> matches,
        StandingRules rules,
        IReadOnlyList<StandingPenalty> penalties,
        StandingVenueFilter filter = StandingVenueFilter.All)
    {
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(penalties);

        var snapshots = StandingMatchAssembler.Assemble(matches);
        return StandingCalculator.Calculate(participants, snapshots, rules, filter, penalties);
    }

    /// <summary>
    /// Calculates a standing from attention slices (finished matches only).
    /// </summary>
    public static Standing Execute(
        IReadOnlyList<EntryId> participants,
        IEnumerable<MatchAttentionSlice> matches,
        StandingRules rules,
        IReadOnlyList<StandingPenalty> penalties,
        StandingVenueFilter filter = StandingVenueFilter.All)
    {
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(penalties);

        var snapshots = StandingMatchAssembler.Assemble(matches);
        return StandingCalculator.Calculate(participants, snapshots, rules, filter, penalties);
    }

    /// <summary>
    /// Calculates a standing from projected summary rows (finished rows only).
    /// </summary>
    public static Standing Execute(
        IReadOnlyList<EntryId> participants,
        IEnumerable<MatchSummaryRow> matches,
        StandingRules rules,
        IReadOnlyList<StandingPenalty> penalties,
        StandingVenueFilter filter = StandingVenueFilter.All)
    {
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(penalties);

        var snapshots = StandingMatchAssembler.Assemble(matches);
        return StandingCalculator.Calculate(participants, snapshots, rules, filter, penalties);
    }

    /// <summary>
    /// Maps stage penalty entities to calculation snapshots (pure mapping; no deduction).
    /// </summary>
    public static IReadOnlyList<StandingPenalty> ToStandingPenalties(
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        StageId stageId)
    {
        ArgumentNullException.ThrowIfNull(penaltiesByStage);
        return penaltiesByStage.TryGetValue(stageId, out var penalties)
            ? [.. penalties.Penalties.Select(p => new StandingPenalty(p.EntryId, p.PointsDeducted))]
            : [];
    }
}
