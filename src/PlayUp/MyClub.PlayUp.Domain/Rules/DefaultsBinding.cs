// -----------------------------------------------------------------------
// <copyright file="DefaultsBinding.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Provenance metadata: which heritable regulation parts on a Stage still follow Competition defaults.
/// Stored on the Stage aggregate — not inside MatchRules / StandingRules value objects.
/// </summary>
public sealed class DefaultsBinding : IEquatable<DefaultsBinding>
{
    private readonly HeritableRegulationPart _bound;

    private DefaultsBinding(HeritableRegulationPart bound) => _bound = bound;

    /// <summary>
    /// All Match parts bound; Standing parts bound only when <paramref name="isClassifyingPhase" /> is true.
    /// </summary>
    public static DefaultsBinding AllBound(bool isClassifyingPhase)
    {
        const HeritableRegulationPart match = HeritableRegulationPart.MatchDuration
                                              | HeritableRegulationPart.ExtraTime
                                              | HeritableRegulationPart.PenaltyShootout
                                              | HeritableRegulationPart.AdministrativeResult;

        return !isClassifyingPhase
            ? new DefaultsBinding(match)
            : new DefaultsBinding(match | HeritableRegulationPart.Points | HeritableRegulationPart.RankingCriteria);
    }

    /// <summary>
    /// No parts follow Competition (fully specialized stage).
    /// </summary>
    public static DefaultsBinding AllUnbound() => new(default);

    /// <summary>
    /// Gets the bound parts (deterministic order for serialization).
    /// </summary>
    public IReadOnlyList<HeritableRegulationPart> BoundParts =>
        [.. Enum.GetValues<HeritableRegulationPart>().Where(IsBound)];

    /// <inheritdoc />
    public bool Equals(DefaultsBinding? other) => other is not null && _bound == other._bound;

    /// <summary>
    /// Gets whether the part still follows Competition defaults.
    /// </summary>
    public bool IsBound(HeritableRegulationPart part) => _bound.HasFlag(part);

    /// <summary>
    /// Returns a binding with the part unbound (idempotent).
    /// </summary>
    public DefaultsBinding Unbind(HeritableRegulationPart part) =>
        IsBound(part) ? new DefaultsBinding(_bound & ~part) : this;

    /// <summary>
    /// Returns a binding with the part bound (idempotent).
    /// </summary>
    public DefaultsBinding Bind(HeritableRegulationPart part) =>
        IsBound(part) ? this : new DefaultsBinding(_bound | part);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DefaultsBinding other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _bound.GetHashCode();
}
