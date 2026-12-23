// -----------------------------------------------------------------------
// <copyright file="FixtureOutcomeResolver.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Pure fixture outcome helper: derives Winner/Loser from TieFormat and confrontation legs.
/// </summary>
/// <remarks>
/// Referential frame is <see cref="EntryId"/> (never SlotA/B, never global Home/Away).
/// Extra time / shootout of confrontation are allowed only on the last leg (otherwise Invalid).
/// <see cref="TieFormat.ExtraTimeRule"/> authorizes ExtraTimePlayed; when configured, shootout
/// is evaluated only after extra time has been played. TAB without ET remains allowed when
/// ExtraTimeRule is absent.
/// A <see cref="ResultType.Forfeit"/> or <see cref="ResultType.WalkOver"/> on any finished leg
/// eliminates that side from the whole confrontation. A cancelled remaining leg is accepted
/// only after such a result; Scheduled or Postponed remaining legs stay unfinished.
/// </remarks>
public static class FixtureOutcomeResolver
{
    /// <summary>
    /// Resolves winner and loser for a confrontation.
    /// </summary>
    /// <param name="tieFormat">Round tie format.</param>
    /// <param name="snapshot">Assembled legs.</param>
    /// <returns>The decided fixture outcome.</returns>
    public static FixtureOutcome Resolve(TieFormat tieFormat, FixtureConfrontationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(tieFormat);
        ArgumentNullException.ThrowIfNull(snapshot);

        var legs = ValidateAndOrderLegs(tieFormat, snapshot);
        EnsureLegsReadyForResolution(legs);
        EnsureConfrontationEntries(legs);
        EnsureFinishedLegsHaveScores(legs);
        var (entryA, entryB) = ResolveEntryPair(legs);

        if (TryResolveWithdrawal(legs, entryA, entryB) is { } withdrawalOutcome)
        {
            return withdrawalOutcome;
        }

        EnsureNonFinalWithoutConfrontationResolution(tieFormat, legs);
        EnsureExtraTimeAuthorization(tieFormat, legs);

        return tieFormat.NumberOfLegs == TieFormat.SingleLeg
            ? ResolveSingleLeg(tieFormat, legs[0])
            : ResolveTwoLegAggregate(tieFormat, legs, entryA, entryB);
    }

    /// <summary>
    /// Returns whether every leg can enter outcome resolution: finished, or a cancelled
    /// remaining leg after the other leg finished as forfeit or walkover.
    /// </summary>
    public static bool AreLegsReadyForResolution(IReadOnlyList<FixtureLegSnapshot> legs)
    {
        ArgumentNullException.ThrowIfNull(legs);
        if (legs.Count == 0)
        {
            return false;
        }

        var allowsCancelledRemainder = legs.Count == TieFormat.TwoLegs
            && legs.Any(IsFinishedWithdrawal);
        foreach (var leg in legs)
        {
            if (leg.Status == MatchStatus.Finished)
            {
                continue;
            }

            if (leg.Status == MatchStatus.Cancelled && allowsCancelledRemainder)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private static FixtureLegSnapshot[] ValidateAndOrderLegs(
        TieFormat tieFormat,
        FixtureConfrontationSnapshot snapshot)
    {
        if (snapshot.Legs.Count != tieFormat.NumberOfLegs)
        {
            throw new DomainException(
                $"Fixture confrontation requires exactly {tieFormat.NumberOfLegs} leg(s).",
                StageErrorCodes.FixtureOutcomeInvalid);
        }

        var ordered = snapshot.Legs.OrderBy(l => l.LegIndex).ToArray();
        for (var i = 0; i < ordered.Length; i++)
        {
            var expected = i + 1;
            if (ordered[i].LegIndex != expected)
            {
                throw new DomainException(
                    $"Fixture confrontation legs must use LegIndex 1..{tieFormat.NumberOfLegs} exactly once.",
                    StageErrorCodes.FixtureOutcomeInvalid);
            }
        }

        return ordered;
    }

    private static void EnsureConfrontationEntries(IReadOnlyList<FixtureLegSnapshot> legs)
    {
        foreach (var leg in legs)
        {
            if (leg.HomeEntryId is not { } home || leg.AwayEntryId is not { } away || home.Equals(away))
            {
                throw new DomainException(
                    "Fixture outcome requires distinct home and away entries on each leg.",
                    StageErrorCodes.FixtureOutcomeInvalid);
            }
        }
    }

    private static void EnsureLegsReadyForResolution(FixtureLegSnapshot[] legs)
    {
        if (AreLegsReadyForResolution(legs))
        {
            return;
        }

        var unfinished = legs.First(leg =>
            leg.Status != MatchStatus.Finished
            && !(leg.Status == MatchStatus.Cancelled
                 && legs.Length == TieFormat.TwoLegs
                 && legs.Any(IsFinishedWithdrawal)));
        throw new DomainException(
            $"Fixture outcome requires finished matches (leg {unfinished.LegIndex} status was '{unfinished.Status}').",
            StageErrorCodes.FixtureOutcomeNotFinished);
    }

    private static void EnsureFinishedLegsHaveScores(IReadOnlyList<FixtureLegSnapshot> legs)
    {
        foreach (var leg in legs.Where(candidate => candidate.Status == MatchStatus.Finished))
        {
            if (leg.Score is null)
            {
                throw new DomainException(
                    $"Fixture outcome requires a score on finished leg {leg.LegIndex}.",
                    StageErrorCodes.FixtureOutcomeInvalid);
            }
        }
    }

    private static FixtureOutcome? TryResolveWithdrawal(
        IReadOnlyList<FixtureLegSnapshot> legs,
        EntryId entryA,
        EntryId entryB)
    {
        HashSet<EntryId>? forfeitingSides = null;
        foreach (var leg in legs)
        {
            if (!IsFinishedWithdrawal(leg))
            {
                continue;
            }

            var score = leg.Score!.Value;
            if (score.HomeGoals == score.AwayGoals)
            {
                throw new DomainException(
                    "Fixture outcome is undecided when a forfeit or walkover has an equal score.",
                    StageErrorCodes.FixtureOutcomeUndecided);
            }

            var forfeiting = score.HomeGoals < score.AwayGoals
                ? leg.HomeEntryId!.Value
                : leg.AwayEntryId!.Value;
            forfeitingSides ??= [];
            forfeitingSides.Add(forfeiting);
        }

        if (forfeitingSides is null)
        {
            return null;
        }

        if (forfeitingSides.Count != 1)
        {
            throw new DomainException(
                "Fixture outcome is undecided when both sides forfeit or walk over.",
                StageErrorCodes.FixtureOutcomeUndecided);
        }

        var loser = forfeitingSides.Single();
        var winner = loser.Equals(entryA) ? entryB : entryA;
        return new FixtureOutcome(winner, loser);
    }

    private static bool IsFinishedWithdrawal(FixtureLegSnapshot leg) =>
        leg.Status == MatchStatus.Finished
        && leg.ResultType is ResultType.Forfeit or ResultType.WalkOver;

    private static void EnsureNonFinalWithoutConfrontationResolution(
        TieFormat tieFormat,
        IReadOnlyList<FixtureLegSnapshot> legs)
    {
        var lastIndex = tieFormat.NumberOfLegs;
        foreach (var leg in legs.Where(l => l.LegIndex < lastIndex))
        {
            if (leg.ExtraTimePlayed || leg.PenaltyShootoutScore is not null)
            {
                throw new DomainException(
                    $"Extra time or penalty shootout is not allowed on non-final leg {leg.LegIndex}.",
                    StageErrorCodes.FixtureOutcomeInvalid);
            }
        }
    }

    private static void EnsureExtraTimeAuthorization(
        TieFormat tieFormat,
        IReadOnlyList<FixtureLegSnapshot> legs)
    {
        if (tieFormat.ExtraTimeRule is not null)
        {
            return;
        }

        if (legs.Any(leg => leg.ExtraTimePlayed))
        {
            throw new DomainException(
                "Extra time was played but TieFormat does not allow extra time.",
                StageErrorCodes.FixtureOutcomeInvalid);
        }
    }

    private static (EntryId EntryA, EntryId EntryB) ResolveEntryPair(IReadOnlyList<FixtureLegSnapshot> legs)
    {
        var entries = legs
            .SelectMany(l => new[] { l.HomeEntryId, l.AwayEntryId })
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();

        return entries.Length != 2 ? throw new DomainException("Fixture confrontation requires exactly two distinct entries across all legs.", StageErrorCodes.FixtureOutcomeInvalid) : legs.Select(leg => new HashSet<EntryId> { leg.HomeEntryId!.Value, leg.AwayEntryId!.Value }).Any(pair => !pair.SetEquals(entries)) ? throw new DomainException("All confrontation legs must share the same two entries.", StageErrorCodes.FixtureOutcomeInvalid) : ((EntryId EntryA, EntryId EntryB))(entries[0], entries[1]);
    }

    private static FixtureOutcome ResolveSingleLeg(TieFormat tieFormat, FixtureLegSnapshot leg)
    {
        var score = leg.Score!.Value;
        return score.HomeGoals != score.AwayGoals
            ? score.HomeGoals > score.AwayGoals
                ? new FixtureOutcome(leg.HomeEntryId!.Value, leg.AwayEntryId!.Value)
                : new FixtureOutcome(leg.AwayEntryId!.Value, leg.HomeEntryId!.Value)
            : ResolveLevelScore(tieFormat, leg);
    }

    private static FixtureOutcome ResolveTwoLegAggregate(
        TieFormat tieFormat,
        IReadOnlyList<FixtureLegSnapshot> legs,
        EntryId entryA,
        EntryId entryB) =>
        TwoLegAggregateEvaluator.Evaluate(tieFormat, entryA, entryB, legs) switch
        {
            TwoLegAggregatePlayDecision.EntryAWins => new FixtureOutcome(entryA, entryB),
            TwoLegAggregatePlayDecision.EntryBWins => new FixtureOutcome(entryB, entryA),
            TwoLegAggregatePlayDecision.StillLevel => ResolveLevelScore(tieFormat, legs[^1]),
            _ => throw new InvalidOperationException("Unknown two-leg aggregate decision.")
        };

    /// <summary>
    /// Resolves a still-level confrontation on the last leg (ET then TAB when configured).
    /// </summary>
    private static FixtureOutcome ResolveLevelScore(TieFormat tieFormat, FixtureLegSnapshot lastLeg) =>
        tieFormat.ExtraTimeRule is not null && !lastLeg.ExtraTimePlayed
            ? throw new DomainException(
                "Fixture outcome is undecided: extra time is required but has not been played.",
                StageErrorCodes.FixtureOutcomeUndecided)
            : ResolveByShootout(tieFormat, lastLeg);

    private static FixtureOutcome ResolveByShootout(TieFormat tieFormat, FixtureLegSnapshot leg)
    {
        if (tieFormat.PenaltyShootoutRule is not null)
        {
            return leg.PenaltyShootoutScore is not { } shootout
                ? throw new DomainException(
                    "Fixture outcome is undecided when the score is a draw.",
                    StageErrorCodes.FixtureOutcomeUndecided)
                : shootout.HomeGoals == shootout.AwayGoals
                    ? throw new DomainException(
                        "Fixture outcome requires a decisive penalty shootout score.",
                        StageErrorCodes.FixtureOutcomeInvalid)
                    : shootout.HomeGoals > shootout.AwayGoals
                        ? new FixtureOutcome(leg.HomeEntryId!.Value, leg.AwayEntryId!.Value)
                        : new FixtureOutcome(leg.AwayEntryId!.Value, leg.HomeEntryId!.Value);
        }

        if (leg.PenaltyShootoutScore is not null)
        {
            throw new DomainException(
                "Penalty shootout score is present but TieFormat does not allow a shootout.",
                StageErrorCodes.FixtureOutcomeInvalid);
        }

        throw new DomainException(
            "Fixture outcome is undecided when the score is a draw.",
            StageErrorCodes.FixtureOutcomeUndecided);
    }
}
