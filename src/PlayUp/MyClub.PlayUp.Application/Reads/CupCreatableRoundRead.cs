// -----------------------------------------------------------------------
// <copyright file="CupCreatableRoundRead.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Cup « tour créable maintenant » for read gauges (Q5, Q10) — uses
/// <see cref="CupTreeMaterializationPrerequisites"/> round gates.
/// </summary>
internal static class CupCreatableRoundRead
{
    internal readonly record struct Scope(
        int? CupTreeRoundNumber,
        IReadOnlyList<BracketPair> Pairs);

    internal static Scope? TryResolveCreatableRound(
        Stage stage,
        CupBracketPairMaterialization.ResolutionContext? pairContext = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.CupShape is { } shape)
        {
            foreach (var cupTreeRoundNumber in RoundNumbersInMaterializeOrder(shape))
            {
                if (!CupTreeMaterializationPrerequisites.AllowsMaterializingCupRound(
                        stage,
                        cupTreeRoundNumber,
                        pairContext))
                {
                    continue;
                }

                var pairs = PairsInCupRound(stage, cupTreeRoundNumber);
                if (pairs.Count == 0)
                {
                    continue;
                }

                if (pairs.Any(pair => !CupBracketPairMaterialization.IsConfrontationMaterialized(stage, pair, pairContext)))
                {
                    return new Scope(cupTreeRoundNumber, pairs);
                }
            }

            return null;
        }

        var entryPairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        return entryPairs.Count == 0 ? null : new Scope(null, entryPairs);
    }

    /// <summary>
    /// Gauge scope: active creatable round, or full tree when every confrontation is already materialized.
    /// </summary>
    internal static Scope? TryResolveGaugeScope(
        Stage stage,
        CupBracketPairMaterialization.ResolutionContext? pairContext = null)
    {
        if (TryResolveCreatableRound(stage, pairContext) is { } active)
        {
            return active;
        }

        if (stage.CupShape is { } shape)
        {
            var pairs = AllBracketPairsOnTree(stage, shape);
            if (pairs.Count > 0
                && pairs.All(pair =>
                    CupBracketPairMaterialization.IsConfrontationMaterialized(stage, pair, pairContext)))
            {
                return new Scope(null, pairs);
            }

            return null;
        }

        var entryPairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        if (entryPairs.Count > 0
            && entryPairs.All(pair =>
                CupBracketPairMaterialization.IsConfrontationMaterialized(stage, pair, pairContext)))
        {
            return new Scope(null, entryPairs);
        }

        return null;
    }

    internal static int CountMaterializedMatchSlots(
        Stage stage,
        Scope scope,
        CupBracketPairMaterialization.ResolutionContext? pairContext = null) =>
        scope.Pairs.Sum(pair =>
        {
            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            return fixture?.Attachments.Count ?? 0;
        });

    internal static int CountCapacityMatchSlots(
        Stage stage,
        Scope scope,
        CupBracketPairMaterialization.ResolutionContext? pairContext = null)
    {
        var total = 0;
        foreach (var pair in scope.Pairs)
        {
            var legs = CupBracketPairMaterialization.ExpectedLegs(stage, pair);
            total += StructureMatchProductionCapacity.ConfrontationsToMatchSlots(1, legs);
        }

        return total;
    }

    internal static int CountRemainingMatchSlotsToCreate(
        Stage stage,
        Scope scope,
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        bool phaseMutable,
        CupBracketPairMaterialization.ResolutionContext? pairContext = null)
    {
        var remaining = 0;
        foreach (var pair in scope.Pairs)
        {
            if (CupBracketPairMaterialization.IsConfrontationMaterialized(stage, pair, pairContext))
            {
                continue;
            }

            if (!CupTreeMaterializationPrerequisites.AllowsMaterializingPair(stage, pair, pairContext))
            {
                continue;
            }

            var evaluation = CupPairEvaluation.Evaluate(
                new CupPairEvaluationInput(
                    competition,
                    stage,
                    pair,
                    competitionStages,
                    pairContext?.MatchSummariesByStage,
                    phaseMutable));
            if (!evaluation.EligibleForMaterialize)
            {
                continue;
            }

            var legs = CupBracketPairMaterialization.ExpectedLegs(stage, pair);
            remaining += StructureMatchProductionCapacity.ConfrontationsToMatchSlots(1, legs);
        }

        return remaining;
    }

    private static IEnumerable<int> RoundNumbersInMaterializeOrder(CupShape shape)
    {
        for (var roundNumber = 1; roundNumber <= shape.RoundCount; roundNumber++)
        {
            yield return roundNumber;
        }

        if (shape.ThirdPlaceEnabled)
        {
            yield return CupShape.ThirdPlaceRoundNumber;
        }
    }

    private static IReadOnlyList<BracketPair> PairsInCupRound(Stage stage, int cupTreeRoundNumber)
    {
        if (cupTreeRoundNumber == CupShape.ThirdPlaceRoundNumber)
        {
            return
            [
                .. stage.BracketPairs.Where(pair => pair.IsThirdPlace)
            ];
        }

        return CupTreeRoundPairs.PairsInCompetitiveRound(stage, cupTreeRoundNumber);
    }

    private static IReadOnlyList<BracketPair> AllBracketPairsOnTree(Stage stage, CupShape shape)
    {
        var pairs = new List<BracketPair>();
        for (var roundNumber = 1; roundNumber <= shape.RoundCount; roundNumber++)
        {
            pairs.AddRange(CupTreeRoundPairs.PairsInCompetitiveRound(stage, roundNumber));
        }

        if (shape.ThirdPlaceEnabled)
        {
            pairs.AddRange(stage.BracketPairs.Where(pair => pair.IsThirdPlace));
        }

        return pairs;
    }
}