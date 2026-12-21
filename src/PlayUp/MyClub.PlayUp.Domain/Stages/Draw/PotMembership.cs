// -----------------------------------------------------------------------
// <copyright file="PotMembership.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Concrete Entry→Pot assignments for a Draw instance (Host/orchestration input).
/// Distinct from <see cref="Rules.PotRules"/> (regulation count) and from SeedMap.
/// Optional independently of SeedMap; never a destination by itself.
/// </summary>
public sealed record PotMembership
{
    private readonly Dictionary<EntryId, int> _pots;

    /// <summary>
    /// Initializes a new instance of the <see cref="PotMembership"/> class.
    /// </summary>
    /// <param name="pots">Entry to pot number (≥ 1) map.</param>
    public PotMembership(IReadOnlyDictionary<EntryId, int> pots)
    {
        ArgumentNullException.ThrowIfNull(pots);

        if (pots.Any(pair => pair.Value < 1))
        {
            throw new DomainException(
                "Pot numbers must be at least 1.",
                StageErrorCodes.DrawInputsInvalid);
        }

        _pots = pots.ToDictionary(static pair => pair.Key, static pair => pair.Value);
    }

    /// <summary>
    /// Gets the pot memberships.
    /// </summary>
    public IReadOnlyDictionary<EntryId, int> Pots => _pots;
}
