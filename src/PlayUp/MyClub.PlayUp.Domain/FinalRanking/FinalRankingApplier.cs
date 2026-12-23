// -----------------------------------------------------------------------
// <copyright file="FinalRankingApplier.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.FinalRanking;

/// <summary>
/// Pure placement helper: maps an award path and confrontation outcome to a final-rank instruction.
/// Distinct from <see cref="Progression.ProgressionApplier"/> (slot routing).
/// </summary>
public static class FinalRankingApplier
{
    /// <summary>
    /// Applies a single placement award path to a decided confrontation outcome.
    /// </summary>
    /// <param name="path">Declarative award path (source pair key, outcome, rank).</param>
    /// <param name="sourcePairKey">
    /// Structural key supplied by Application (must match <see cref="FinalRankingPath.SourcePairKey"/>).
    /// </param>
    /// <param name="outcome">Decided winner/loser of the confrontation.</param>
    /// <returns>Final placement instruction (no Stage mutation).</returns>
    [SuppressMessage("ReSharper", "ParameterOnlyUsedForPreconditionCheck.Global", Justification = "False positive")]
    public static FinalRankingInstruction Apply(
        FinalRankingPath path,
        PairKey sourcePairKey,
        FixtureOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(outcome);

        if (!string.Equals(path.SourcePairKey, PairKey.Create(sourcePairKey).Value, StringComparison.Ordinal))
        {
            throw new DomainException(
                "Placement award path source does not match the supplied confrontation key.",
                StageErrorCodes.FinalRankingApplyFixtureMismatch);
        }

        return new FinalRankingInstruction(path.Rank, outcome.EntryFor(path.Outcome));
    }

    /// <summary>
    /// Applies all award paths for a structural source key, ordered by rank ascending.
    /// </summary>
    /// <param name="rules">Placement award rules.</param>
    /// <param name="sourcePairKey">Structural confrontation key.</param>
    /// <param name="outcome">Decided winner/loser of the confrontation.</param>
    /// <returns>Instructions for that source (empty when no path matches).</returns>
    public static IReadOnlyList<FinalRankingInstruction> ApplyForSource(
        FinalRankingRules rules,
        PairKey sourcePairKey,
        FixtureOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(outcome);

        var key = PairKey.Create(sourcePairKey).Value;
        return
        [
            .. rules.Paths
                .Where(path => string.Equals(path.SourcePairKey, key, StringComparison.Ordinal))
                .Select(path => Apply(path, key, outcome))
                .OrderBy(instruction => instruction.Rank)
        ];
    }
}
