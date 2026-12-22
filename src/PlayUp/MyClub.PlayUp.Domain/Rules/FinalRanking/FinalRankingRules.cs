// -----------------------------------------------------------------------
// <copyright file="FinalRankingRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Ordered set of <see cref="FinalRankingPath"/> (final competition ranks from confrontations).
/// </summary>
public sealed record FinalRankingRules
{
    private readonly FinalRankingPath[] _paths;

    /// <summary>
    /// Initializes a new instance of the <see cref="FinalRankingRules"/> class.
    /// </summary>
    /// <param name="paths">Award paths (non-empty).</param>
    public FinalRankingRules(IReadOnlyList<FinalRankingPath> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        if (paths.Count == 0)
        {
            throw new DomainException(
                "Placement award rules require at least one path.",
                RulesErrorCodes.FinalRankingRulesInvalid);
        }

        if (paths.Select(p => (p.SourcePairKey, p.Outcome)).Distinct().Count() != paths.Count)
        {
            throw new DomainException(
                "Placement award (source, outcome) pairs must be unique.",
                RulesErrorCodes.FinalRankingRulesInvalid);
        }

        if (paths.Select(p => p.Rank).Distinct().Count() != paths.Count)
        {
            throw new DomainException(
                "Placement award ranks must be unique.",
                RulesErrorCodes.FinalRankingRulesInvalid);
        }

        _paths =
        [
            .. paths.OrderBy(p => p.SourcePairKey, StringComparer.Ordinal)
                .ThenBy(p => p.Outcome)
                .ThenBy(p => p.Rank)
        ];
    }

    /// <summary>
    /// Gets the award paths.
    /// </summary>
    public IReadOnlyList<FinalRankingPath> Paths => _paths;

    /// <inheritdoc />
    public bool Equals(FinalRankingRules? other) =>
        other is not null && _paths.SequenceEqual(other._paths);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = default;
        foreach (var path in _paths)
        {
            hash.Add(path);
        }

        return hash.ToHashCode();
    }
}
