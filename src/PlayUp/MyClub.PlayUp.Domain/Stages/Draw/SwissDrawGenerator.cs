// -----------------------------------------------------------------------
// <copyright file="SwissDrawGenerator.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Produces Swiss round 1 draw resolutions from a photographed entry list.
/// </summary>
public static class SwissDrawGenerator
{
    /// <summary>
    /// Shuffles the entry list in place (Fisher–Yates), then builds match cases: pairs 1–2, 3–4, …,
    /// home = first of each pair, bye = last entry when count is odd.
    /// </summary>
    public static (IReadOnlyList<SwissDrawCaseAssignment> Cases, SwissDrawResolutionMetadata Metadata) GenerateRandom(
        IReadOnlyList<EntryId> photographedEntries,
        IRandomSource random,
        int seed,
        DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(photographedEntries);
        ArgumentNullException.ThrowIfNull(random);

        var working = photographedEntries.ToList();
        Shuffle(working, random);

        var cases = BuildCasesFromOrder(working);
        var metadata = new SwissDrawResolutionMetadata(SwissDrawOrigin.Random, seed, generatedAt);
        return (cases, metadata);
    }

    /// <summary>
    /// Builds complete case assignments from a shuffled entry order.
    /// </summary>
    public static IReadOnlyList<SwissDrawCaseAssignment> BuildCasesFromOrder(IReadOnlyList<EntryId> shuffledEntries)
    {
        ArgumentNullException.ThrowIfNull(shuffledEntries);
        var caseKeys = SwissDrawCaseKey.EnumerateForEntryCount(shuffledEntries.Count);
        var assignments = new List<SwissDrawCaseAssignment>(caseKeys.Count);
        var entryIndex = 0;

        foreach (var caseKey in caseKeys)
        {
            if (caseKey.IsBye)
            {
                assignments.Add(new SwissDrawCaseAssignment(caseKey.Value, shuffledEntries[^1]));
                continue;
            }

            assignments.Add(new SwissDrawCaseAssignment(caseKey.Value, shuffledEntries[entryIndex++]));
        }

        return assignments;
    }

    /// <summary>
    /// Converts complete case assignments to pairings for round materialization.
    /// </summary>
    public static SwissPairingResult ToPairingResult(IReadOnlyList<SwissDrawCaseAssignment> completeCases)
    {
        ArgumentNullException.ThrowIfNull(completeCases);
        SwissDrawValidation.EnsureCompleteAndValid(completeCases, out var pairings, out var bye);
        return SwissPairingResult.Success(pairings, bye);
    }

    /// <summary>
    /// Creates an empty manual case grid for the photographed entry count.
    /// </summary>
    public static (IReadOnlyList<SwissDrawCaseAssignment> Cases, SwissDrawResolutionMetadata Metadata) CreateEmptyManualShell(
        int entryCount,
        DateTimeOffset generatedAt)
    {
        if (entryCount < 2)
        {
            throw new DomainException(
                "Swiss draw requires at least two entries.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        var caseKeys = SwissDrawCaseKey.EnumerateForEntryCount(entryCount);
        var cases = caseKeys
            .Select(key => new SwissDrawCaseAssignment(key.Value, entryId: null))
            .ToList();
        var metadata = new SwissDrawResolutionMetadata(SwissDrawOrigin.Manual, null, generatedAt);
        return (cases, metadata);
    }

    private static void Shuffle(List<EntryId> items, IRandomSource random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.NextInt32(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
