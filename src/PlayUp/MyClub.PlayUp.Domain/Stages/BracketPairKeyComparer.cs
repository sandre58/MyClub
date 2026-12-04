// -----------------------------------------------------------------------
// <copyright file="BracketPairKeyComparer.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Culture-invariant natural order for <see cref="BracketPair"/> keys (alternating letter and digit runs).
/// </summary>
public static class BracketPairKeyComparer
{
    /// <summary>Gets the shared comparer instance for LINQ and collections.</summary>
    public static IComparer<string> Comparer { get; } = new OrdinalComparer();

    /// <summary>
    /// Compares two pair keys in natural segment order.
    /// </summary>
    public static int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var indexX = 0;
        var indexY = 0;
        while (indexX < x.Length && indexY < y.Length)
        {
            var charX = x[indexX];
            var charY = y[indexY];

            if (IsAsciiDigit(charX) && IsAsciiDigit(charY))
            {
                var startX = indexX;
                while (indexX < x.Length && IsAsciiDigit(x[indexX]))
                {
                    indexX++;
                }

                var startY = indexY;
                while (indexY < y.Length && IsAsciiDigit(y[indexY]))
                {
                    indexY++;
                }

                var digitCompare = CompareDigitRuns(
                    x.AsSpan(startX, indexX - startX),
                    y.AsSpan(startY, indexY - startY));
                if (digitCompare != 0)
                {
                    return digitCompare;
                }

                continue;
            }

            if (charX != charY)
            {
                return charX.CompareTo(charY);
            }

            indexX++;
            indexY++;
        }

        return x.Length.CompareTo(y.Length);
    }

    private static int CompareDigitRuns(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        var trimmedLeft = TrimLeadingZeros(left);
        var trimmedRight = TrimLeadingZeros(right);

        if (trimmedLeft.Length != trimmedRight.Length)
        {
            return trimmedLeft.Length.CompareTo(trimmedRight.Length);
        }

        var numericCompare = trimmedLeft.CompareTo(trimmedRight, StringComparison.Ordinal);
        if (numericCompare != 0)
        {
            return numericCompare;
        }

        return left.CompareTo(right, StringComparison.Ordinal);
    }

    private static bool IsAsciiDigit(char value) => value is >= '0' and <= '9';

    private static ReadOnlySpan<char> TrimLeadingZeros(ReadOnlySpan<char> digits)
    {
        var start = 0;
        while (start < digits.Length - 1 && digits[start] == '0')
        {
            start++;
        }

        return digits[start..];
    }

    private sealed class OrdinalComparer : IComparer<string>
    {
        public int Compare(string? x, string? y) => BracketPairKeyComparer.Compare(x, y);
    }
}
