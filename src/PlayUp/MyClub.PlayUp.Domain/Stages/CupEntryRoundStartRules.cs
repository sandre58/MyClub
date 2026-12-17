// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundStartRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Shared Cup entry-round Start readiness (placement slots + materialized entry matches).
/// </summary>
public static class CupEntryRoundStartRules
{
    /// <summary>Whether entry-round Start rules apply to <paramref name="stage"/>.</summary>
    public static bool AppliesTo(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.Groups.Count > 0)
        {
            return false;
        }

        if (stage.IsSwiss)
        {
            var shape = EntryRoundShape.For(stage);
            return shape.Pairs.Count > 0 || shape.OrphanSlotKey is not null;
        }

        if (stage.CupShape is not null)
        {
            return true;
        }

        return stage.BracketPairs.Count > 0
               || CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage).Count > 0;
    }

    /// <summary>
    /// Entry-round bracket pairs that must be placement-complete before Start.
    /// Uses full canonical expectation (missing scaffold pairs block Start).
    /// </summary>
    public static IReadOnlyList<BracketPair> ResolveEntryRoundPairs(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.CupShape is not null)
        {
            return CupBracketPairSelection.EntryRoundPairs(stage);
        }

        var expected = CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage);
        if (expected.Count > 0)
        {
            return expected;
        }

        if (stage.BracketPairs.Count > 0 && stage.Groups.Count == 0 && !stage.IsSwiss)
        {
            return
            [
                .. stage.BracketPairs.Where(pair => !pair.IsThirdPlace && pair.RoundNumber == 1)
            ];
        }

        return [];
    }

    /// <summary>Whether any expected entry-round pair has an unfilled placement slot.</summary>
    public static bool HasIncompletePlacement(Stage stage)
    {
        if (!AppliesTo(stage))
        {
            return false;
        }

        if (stage.IsSwiss)
        {
            return SwissPlacementIncomplete(stage);
        }

        var pairs = ResolveEntryRoundPairs(stage);
        if (pairs.Count == 0)
        {
            return true;
        }

        return pairs.Any(pair => !IsPairPlacementComplete(stage, pair));
    }

    /// <summary>Whether any materialized entry-round match lacks both participants in <paramref name="snapshots"/>.</summary>
    public static bool HasIncompleteMaterializedEntryMatches(
        Stage stage,
        IReadOnlyList<MatchParticipantSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        if (!AppliesTo(stage))
        {
            return false;
        }

        var pairs = ResolveEntryRoundPairs(stage);
        if (pairs.Count == 0)
        {
            return true;
        }

        var pairKeys = pairs.Select(pair => pair.PairKey).ToHashSet(StringComparer.Ordinal);
        var byMatchId = IndexSnapshots(snapshots);
        foreach (var fixture in FixturesForEntryRoundPairs(stage, pairKeys))
        {
            foreach (var matchId in fixture.MatchIds)
            {
                if (!byMatchId.TryGetValue(matchId, out var snapshot)
                    || snapshot.HomeEntryId is null
                    || snapshot.AwayEntryId is null)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Throws <see cref="StageErrorCodes.NotReady"/> when placement or materialized entry matches are incomplete.</summary>
    public static void EnsureEntryRoundReady(
        Stage stage,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(materializedParticipants);
        if (!AppliesTo(stage))
        {
            return;
        }

        if (stage.IsSwiss)
        {
            EnsureSwissEntryRoundReady(stage);
            return;
        }

        var pairs = ResolveEntryRoundPairs(stage);
        if (pairs.Count == 0)
        {
            throw new DomainException(
                "Cup entry round has no confrontations ready before Start.",
                StageErrorCodes.NotReady);
        }

        foreach (var pair in pairs)
        {
            if (!IsPairPlacementComplete(stage, pair))
            {
                throw new DomainException(
                    "Cup entry-round places must all be filled before Start.",
                    StageErrorCodes.NotReady);
            }
        }

        EnsureMaterializedEntryMatchesResolved(stage, pairs, materializedParticipants);
    }

    /// <summary>First empty Swiss entry case, in slot order, or null when every case is filled.</summary>
    public static string? FirstEmptySwissCase(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        var shape = EntryRoundShape.For(stage);
        foreach (var pair in shape.Pairs)
        {
            if (!IsSlotPlacementFilled(stage, pair.SlotAKey))
            {
                return pair.SlotAKey;
            }

            if (!IsSlotPlacementFilled(stage, pair.SlotBKey))
            {
                return pair.SlotBKey;
            }
        }

        return shape.OrphanSlotKey is { } orphan && !IsSlotPlacementFilled(stage, orphan)
            ? orphan
            : null;
    }

    /// <summary>Whether both placement slots of <paramref name="pair"/> are filled on <paramref name="stage"/>.</summary>
    public static bool IsPairPlacementComplete(Stage stage, BracketPair pair) =>
        IsSlotPlacementFilled(stage, pair.SlotAKey)
        && IsSlotPlacementFilled(stage, pair.SlotBKey);

    private static void EnsureMaterializedEntryMatchesResolved(
        Stage stage,
        IReadOnlyList<BracketPair> entryPairs,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var pairKeys = entryPairs.Select(pair => pair.PairKey).ToHashSet(StringComparer.Ordinal);
        var byMatchId = IndexSnapshots(materializedParticipants);
        foreach (var fixture in FixturesForEntryRoundPairs(stage, pairKeys))
        {
            foreach (var matchId in fixture.MatchIds)
            {
                if (!byMatchId.TryGetValue(matchId, out _))
                {
                    throw new DomainException(
                        "Cup entry-round materialized match is missing from participant snapshots before Start.",
                        StageErrorCodes.NotReady);
                }

                var snapshot = byMatchId[matchId];
                if (snapshot.HomeEntryId is null || snapshot.AwayEntryId is null)
                {
                    throw new DomainException(
                        "Cup entry-round materialized matches must have both participants before Start.",
                        StageErrorCodes.NotReady);
                }
            }
        }
    }

    private static Dictionary<MatchId, MatchParticipantSnapshot> IndexSnapshots(
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var byMatchId = new Dictionary<MatchId, MatchParticipantSnapshot>();
        foreach (var snapshot in materializedParticipants)
        {
            if (!byMatchId.TryAdd(snapshot.MatchId, snapshot))
            {
                throw new DomainException(
                    "Duplicate participant snapshot for the same match before Start.",
                    StageErrorCodes.NotReady);
            }
        }

        return byMatchId;
    }

    private static bool SwissPlacementIncomplete(Stage stage)
    {
        var shape = EntryRoundShape.For(stage);
        if (shape.Pairs.Count == 0 && shape.OrphanSlotKey is null)
        {
            return true;
        }

        return FirstEmptySwissCase(stage) is not null;
    }

    private static void EnsureSwissEntryRoundReady(Stage stage)
    {
        if (FirstEmptySwissCase(stage) is { } empty)
        {
            throw new DomainException(
                $"Start is blocked because case '{empty}' is empty.",
                StageErrorCodes.NotReady);
        }

        foreach (var pair in EntryRoundShape.For(stage).Pairs)
        {
            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            if (fixture is null || fixture.Attachments.Count == 0)
            {
                throw new DomainException(
                    "Swiss entry-round matches must be created before Start.",
                    StageErrorCodes.NotReady);
            }
        }
    }

    private static bool IsSlotPlacementFilled(Stage stage, string slotKey)
    {
        if (stage.FindSlot(slotKey)?.EntryId is not null)
        {
            return true;
        }

        return !stage.IsSwiss
            && stage.DirectAssignments.Any(assignment =>
                string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal));
    }

    private static IEnumerable<Fixture> FixturesForEntryRoundPairs(
        Stage stage,
        HashSet<string> entryPairKeys)
    {
        if (stage.IsSwiss)
        {
            foreach (var matchday in stage.Matchdays)
            {
                foreach (var fixture in matchday.Fixtures)
                {
                    if (fixture.BracketPairKey is { } key && entryPairKeys.Contains(key))
                    {
                        yield return fixture;
                    }
                }
            }

            yield break;
        }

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
