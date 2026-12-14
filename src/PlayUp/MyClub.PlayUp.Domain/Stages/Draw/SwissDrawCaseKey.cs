// -----------------------------------------------------------------------
// <copyright file="SwissDrawCaseKey.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Text.RegularExpressions;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Identifies one Swiss round 1 draw case (M1-H, M1-A, …, BYE).
/// </summary>
public sealed partial class SwissDrawCaseKey : IEquatable<SwissDrawCaseKey>
{
    private static readonly Regex MatchSidePattern = MatchSideRegex();

    /// <summary>
    /// Gets the bye case key literal.
    /// </summary>
    public const string ByeLiteral = "BYE";

    private SwissDrawCaseKey(string value, bool isBye, int? matchIndex, bool? isHome)
    {
        Value = value;
        IsBye = isBye;
        MatchIndex = matchIndex;
        IsHome = isHome;
    }

    /// <summary>
    /// Gets the wire/storage key.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Gets a value indicating whether this is the bye case.
    /// </summary>
    public bool IsBye { get; }

    /// <summary>
    /// Gets the 1-based match index for home/away cases.
    /// </summary>
    public int? MatchIndex { get; }

    /// <summary>
    /// Gets whether this is the home side of a match case.
    /// </summary>
    public bool? IsHome { get; }

    /// <summary>
    /// Parses a case key string.
    /// </summary>
    public static SwissDrawCaseKey Parse(string caseKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseKey);
        var normalized = caseKey.Trim().ToUpperInvariant();
        if (normalized == ByeLiteral)
        {
            return new SwissDrawCaseKey(ByeLiteral, true, null, null);
        }

        var match = MatchSidePattern.Match(normalized);
        if (!match.Success)
        {
            throw new DomainException(
                $"Swiss draw case '{caseKey}' is unknown.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        var index = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var side = match.Groups[2].Value;
        var isHome = side == "H";
        return new SwissDrawCaseKey($"{normalized}", false, index, isHome);
    }

    /// <summary>
    /// Enumerates all case keys for an entry pool of the given size.
    /// </summary>
    public static IReadOnlyList<SwissDrawCaseKey> EnumerateForEntryCount(int entryCount)
    {
        if (entryCount < 2)
        {
            throw new DomainException(
                "Swiss draw requires at least two entries.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        var matchCount = entryCount / 2;
        var cases = new List<SwissDrawCaseKey>((matchCount * 2) + (entryCount % 2 == 1 ? 1 : 0));
        for (var i = 1; i <= matchCount; i++)
        {
            cases.Add(Parse($"M{i}-H"));
            cases.Add(Parse($"M{i}-A"));
        }

        if (entryCount % 2 == 1)
        {
            cases.Add(Parse(ByeLiteral));
        }

        return cases;
    }

    /// <inheritdoc />
    public bool Equals(SwissDrawCaseKey? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SwissDrawCaseKey other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => Value;

    [GeneratedRegex("^M([1-9][0-9]*)-(H|A)$", RegexOptions.CultureInvariant)]
    private static partial Regex MatchSideRegex();
}
