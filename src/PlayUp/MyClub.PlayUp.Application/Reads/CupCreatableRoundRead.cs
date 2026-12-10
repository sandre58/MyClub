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
            return ExpandScopeWithParallelThirdPlaceWhenEligible(stage, active, pairContext);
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

        return null;
    }

    internal static int CountMaterializedMatchSlots(
        Stage stage,
        Scope scope) =>
        scope.Pairs.Sum(pair =>
        {
            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            return fixture?.Attachments.Count ?? 0;
        });

    internal static int CountFullTreeMaterializedMatchSlots(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.CupShape is not { } shape)
        {
            return 0;
        }

        return CountMaterializedMatchSlots(stage, new Scope(null, AllBracketPairsOnTree(stage, shape)));
    }

    internal static int CountCapacityMatchSlots(
        Stage stage,
        Scope scope)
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

    /// <summary>
    /// Match slots left on the primary creatable round, plus third place when its gate is open
    /// but the primary creatable round is still a competitive round (PR 4 « il reste N »).
    /// </summary>
    internal static int CountRemainingMatchSlotsOnCreatableRound(
        Stage stage,
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        bool phaseMutable,
        CupBracketPairMaterialization.ResolutionContext? pairContext)
    {
        if (TryResolveCreatableRound(stage, pairContext) is not { } primary)
        {
            return 0;
        }

        var scope = ExpandScopeWithParallelThirdPlaceWhenEligible(stage, primary, pairContext);
        return CountRemainingMatchSlotsToCreate(
            stage,
            scope,
            competition,
            competitionStages,
            phaseMutable,
            pairContext);
    }

    private static Scope ExpandScopeWithParallelThirdPlaceWhenEligible(
        Stage stage,
        Scope primary,
        CupBracketPairMaterialization.ResolutionContext? pairContext)
    {
        if (stage.CupShape is not { ThirdPlaceEnabled: true } shape)
        {
            return primary;
        }

        if (!CupTreeMaterializationPrerequisites.AllowsMaterializingCupRound(
                stage,
                CupShape.ThirdPlaceRoundNumber,
                pairContext))
        {
            return primary;
        }

        var thirdPlacePairs = PairsInCupRound(stage, CupShape.ThirdPlaceRoundNumber);
        var finalPairs = PairsInCupRound(stage, shape.RoundCount);
        if (thirdPlacePairs.Count == 0 || finalPairs.Count == 0)
        {
            return primary;
        }

        if (primary.CupTreeRoundNumber == CupShape.ThirdPlaceRoundNumber)
        {
            return MergeScopePairs(primary.CupTreeRoundNumber, finalPairs, thirdPlacePairs);
        }

        if (primary.CupTreeRoundNumber != shape.RoundCount)
        {
            return primary;
        }

        return MergeScopePairs(primary.CupTreeRoundNumber, primary.Pairs, thirdPlacePairs);
    }

    private static Scope MergeScopePairs(
        int? cupTreeRoundNumber,
        IReadOnlyList<BracketPair> first,
        IReadOnlyList<BracketPair> second)
    {
        var pairs = new List<BracketPair>(first.Count + second.Count);
        pairs.AddRange(first);
        pairs.AddRange(second);
        return new Scope(cupTreeRoundNumber, pairs);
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

    private static List<BracketPair> AllBracketPairsOnTree(Stage stage, CupShape shape)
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
