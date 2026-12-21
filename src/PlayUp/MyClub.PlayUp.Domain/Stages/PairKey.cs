// -----------------------------------------------------------------------
// <copyright file="PairKey.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Normalized persistent identity of a <see cref="BracketPair"/> (e.g. P1).
/// Built only through <see cref="Create(string?)"/>, so every instance is trimmed and within <see cref="BracketPair.PairKeyMaxLength"/>.
/// </summary>
public readonly record struct PairKey
{
    private PairKey(string value) => Value = value;

    /// <summary>
    /// Gets the normalized pair key.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Normalizes a raw pair key (trim, non-empty, bounded length).
    /// </summary>
    /// <exception cref="DomainException">The key is null, blank or too long.</exception>
    public static PairKey Create(string? pairKey)
    {
        if (string.IsNullOrWhiteSpace(pairKey))
        {
            throw new DomainException("BracketPair key cannot be empty.", StageErrorCodes.InvalidConfiguration);
        }

        var key = pairKey.Trim();
        return key.Length > BracketPair.PairKeyMaxLength
            ? throw new DomainException(
                $"BracketPair key exceeds max length {BracketPair.PairKeyMaxLength}.",
                StageErrorCodes.InvalidConfiguration)
            : new PairKey(key);
    }

    /// <summary>
    /// Returns an already-normalized key unchanged.
    /// </summary>
    public static PairKey Create(PairKey pairKey) => pairKey;

    /// <summary>
    /// Implicit normalization from a raw string at API boundaries.
    /// </summary>
    public static implicit operator PairKey(string pairKey) => FromString(pairKey);

    /// <summary>
    /// Alias of <see cref="Create(string?)"/> used by the implicit conversion from string.
    /// </summary>
    public static PairKey FromString(string? pairKey) => Create(pairKey);

    /// <inheritdoc />
    public override string ToString() => Value;
}
