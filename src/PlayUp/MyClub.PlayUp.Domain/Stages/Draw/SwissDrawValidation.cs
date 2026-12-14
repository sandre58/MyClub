// -----------------------------------------------------------------------
// <copyright file="SwissDrawValidation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Validates Swiss draw case assignments for publish and consumption.
/// </summary>
public static class SwissDrawValidation
{
    /// <summary>
    /// Ensures assignments are complete and consistent for the implied entry count.
    /// </summary>
    public static void EnsureCompleteAndValid(
        IReadOnlyList<SwissDrawCaseAssignment> cases,
        out IReadOnlyList<SwissPairing> pairings,
        out EntryId? byeEntryId)
    {
        ArgumentNullException.ThrowIfNull(cases);
        if (cases.Count == 0)
        {
            throw new DomainException(
                "Swiss draw case assignments cannot be empty.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        var assigned = cases.Where(c => c.EntryId is not null).Select(c => c.EntryId!.Value).ToList();
        if (assigned.Distinct().Count() != assigned.Count)
        {
            throw new DomainException(
                "Swiss draw cannot assign the same entry to multiple cases.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        var hasBye = cases.Any(c => c.Key.IsBye);
        var entryCount = assigned.Count;
        var expectedCases = SwissDrawCaseKey.EnumerateForEntryCount(Math.Max(entryCount, 2));
        if (cases.Count != expectedCases.Count
            || cases.Any(c => cases.Count(a => string.Equals(a.CaseKey, c.CaseKey, StringComparison.Ordinal)) != 1))
        {
            throw new DomainException(
                "Swiss draw case set does not match the entry count.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        if (hasBye && entryCount % 2 == 0)
        {
            throw new DomainException(
                "Swiss draw cannot assign a bye with an even entry count.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        if (!hasBye && entryCount % 2 == 1)
        {
            throw new DomainException(
                "Swiss draw requires a bye case for an odd entry count.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        if (cases.Any(c => c.EntryId is null))
        {
            throw new DomainException(
                "Swiss draw is incomplete; every case must be filled before publish.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        var pool = assigned.ToHashSet();
        foreach (var assignment in cases)
        {
            if (assignment.EntryId is { } entry && !pool.Contains(entry))
            {
                throw new DomainException(
                    "Swiss draw references an entry outside the assignment set.",
                    StageErrorCodes.SwissDrawPairingInvalid);
            }
        }

        byeEntryId = hasBye
            ? cases.First(c => c.Key.IsBye).EntryId
            : null;

        var matchCases = cases.Where(c => !c.Key.IsBye).GroupBy(c => c.Key.MatchIndex!.Value).OrderBy(g => g.Key).ToList();
        var built = new List<SwissPairing>(matchCases.Count);
        foreach (var group in matchCases)
        {
            var home = group.FirstOrDefault(c => c.Key.IsHome == true)?.EntryId
                ?? throw new DomainException(
                    "Swiss draw is missing a home case.",
                    StageErrorCodes.SwissDrawPairingInvalid);
            var away = group.FirstOrDefault(c => c.Key.IsHome == false)?.EntryId
                ?? throw new DomainException(
                    "Swiss draw is missing an away case.",
                    StageErrorCodes.SwissDrawPairingInvalid);
            built.Add(new SwissPairing(home, away));
        }

        pairings = built;
    }

    /// <summary>
    /// Returns whether every case for the entry pool size has an entry assigned.
    /// </summary>
    public static bool IsCompleteForEntryCount(IReadOnlyList<SwissDrawCaseAssignment> cases, int entryCount)
    {
        if (cases.Count == 0 || entryCount < 2)
        {
            return false;
        }

        try
        {
            var expected = SwissDrawCaseKey.EnumerateForEntryCount(entryCount);
            if (cases.Count != expected.Count)
            {
                return false;
            }

            var byKey = cases.ToDictionary(c => c.CaseKey, StringComparer.Ordinal);
            return expected.All(key => byKey.TryGetValue(key.Value, out var assignment) && assignment.EntryId is not null);
        }
        catch (DomainException)
        {
            return false;
        }
    }
}
