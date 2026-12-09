// -----------------------------------------------------------------------
// <copyright file="CupLegacyEntryRoundConfrontationCountRead.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Hub projection for entry-round confrontation count on legacy (without-tree) cups.
/// </summary>
internal static class CupLegacyEntryRoundConfrontationCountRead
{
    /// <summary>
    /// Resolves a count when the entry round is identifiable; otherwise <see langword="null"/>.
    /// </summary>
    internal static int? TryResolve(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.CupShape is not null || stage.Rounds.Count == 0)
        {
            return null;
        }

        if (stage.BracketPairs.Any(HasIntraTreeSlotFeed))
        {
            var feedDerived = stage.BracketPairs.Count(pair => !HasIntraTreeSlotFeed(pair));
            return feedDerived > 0 ? feedDerived : null;
        }

        foreach (var round in stage.Rounds)
        {
            var confrontationCount = round.Fixtures
                .Select(fixture => fixture.BracketPairKey)
                .Where(key => key is not null)
                .Distinct(StringComparer.Ordinal)
                .Count();
            if (confrontationCount > 0)
            {
                return confrontationCount;
            }
        }

        if (stage.Rounds.Count == 1)
        {
            var canonical = CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage);
            if (canonical.Count > 0)
            {
                return canonical.Count;
            }
        }

        return null;
    }

    private static bool HasIntraTreeSlotFeed(BracketPair pair) =>
        pair.SlotAFeed is not null || pair.SlotBFeed is not null;
}