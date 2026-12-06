// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundStartGate.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Cup Ready → Running: entry-round placement and materialized entry matches must be complete.
/// </summary>
internal static class CupEntryRoundStartGate
{
    internal static void EnsureEntryRoundReady(
        Stage stage,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(materializedParticipants);
        if (!AppliesTo(stage))
        {
            return;
        }

        var pairs = ResolveEntryRoundPairs(stage);
        if (pairs.Count == 0)
        {
            return;
        }

        foreach (var pair in pairs)
        {
            if (!IsSlotPlacementFilled(stage, pair.SlotAKey)
                || !IsSlotPlacementFilled(stage, pair.SlotBKey))
            {
                throw new DomainException(
                    "Cup entry-round places must all be filled before Start.",
                    StageErrorCodes.NotReady);
            }
        }

        EnsureMaterializedEntryMatchesResolved(stage, pairs, materializedParticipants);
    }

    private static bool AppliesTo(Stage stage)
    {
        if (stage.IsSwiss || stage.Groups.Count > 0)
        {
            return false;
        }

        if (stage.CupShape is not null)
        {
            return true;
        }

        return stage.BracketPairs.Count > 0;
    }

    private static IReadOnlyList<BracketPair> ResolveEntryRoundPairs(Stage stage)
    {
        if (stage.CupShape is not null)
        {
            return
            [
                .. stage.BracketPairs.Where(pair => !pair.IsThirdPlace && pair.RoundNumber == 1)
            ];
        }

        var expected = CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage);
        if (expected.Count == 0)
        {
            return stage.BracketPairs.Count > 0 ? stage.BracketPairs : [];
        }

        if (CupBracketTopologyClassifier.Classify(stage) is CupBracketTopologyKind.CanonicalIncomplete)
        {
            var presentKeys = stage.BracketPairs
                .Select(pair => pair.PairKey)
                .ToHashSet(StringComparer.Ordinal);
            return [.. expected.Where(pair => presentKeys.Contains(pair.PairKey))];
        }

        return expected;
    }

    private static void EnsureMaterializedEntryMatchesResolved(
        Stage stage,
        IReadOnlyList<BracketPair> entryPairs,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var pairKeys = entryPairs.Select(pair => pair.PairKey).ToHashSet(StringComparer.Ordinal);
        var byMatchId = materializedParticipants.ToDictionary(snapshot => snapshot.MatchId);
        foreach (var fixture in FixturesForEntryRoundPairs(stage, pairKeys))
        {
            foreach (var matchId in fixture.MatchIds)
            {
                if (!byMatchId.TryGetValue(matchId, out var snapshot)
                    || snapshot.HomeEntryId is null
                    || snapshot.AwayEntryId is null)
                {
                    throw new DomainException(
                        "Cup entry-round materialized matches must have both participants before Start.",
                        StageErrorCodes.NotReady);
                }
            }
        }
    }

    private static bool IsSlotPlacementFilled(Stage stage, string slotKey) =>
        stage.FindSlot(slotKey)?.EntryId is not null
        || stage.DirectAssignments.Any(assignment =>
            string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal));

    private static IEnumerable<Fixture> FixturesForEntryRoundPairs(
        Stage stage,
        IReadOnlySet<string> entryPairKeys)
    {
        foreach (var round in stage.Rounds)
        {
            var isEntryRound = stage.CupShape is not null
                ? round.CupTreeRoundNumber == 1
                : round == stage.Rounds[0];
            if (!isEntryRound)
            {
                continue;
            }

            foreach (var fixture in round.Fixtures)
            {
                if (fixture.BracketPairKey is { } key && entryPairKeys.Contains(key))
                {
                    yield return fixture;
                }
            }
        }
    }
}
