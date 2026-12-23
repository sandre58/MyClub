// -----------------------------------------------------------------------
// <copyright file="MaterializeCupFromOccupiedSlots.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: materialize Cup Fixtures + Matches from occupied <see cref="BracketPair"/>s.
/// </summary>
/// <remarks>
/// Progression only fills Slot.EntryId. This UC creates Fixture(SlotA/B, BracketPairKey) and Matches when
/// a pair is eligible. Reuses leg rules via <see cref="CupConfrontationMaterializer"/>.
/// Does not author ProgressionRules, create Stages, or schedule.
/// </remarks>
public static class MaterializeCupFromOccupiedSlots
{
    /// <summary>
    /// Materializes confrontations for eligible bracket pairs on a Cup stage.
    /// </summary>
    /// <param name="competition">Owning competition.</param>
    /// <param name="stage">Cup stage (rounds only).</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="pairKeys">
    /// Explicit <see cref="BracketPair.PairKey"/> list. Non-empty → only those pairs, each of which must exist and be
    /// eligible.
    /// Null or empty does not plan the round unless <paramref name="planEntireRound" /> is true.
    /// </param>
    /// <param name="existingMatches">Matches already known for the stage.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">Stages of competition.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <param name="matchSummariesByStage">Summaries match by stage.</param>
    /// <param name="planEntireRound">
    /// When true and <paramref name="pairKeys" /> is null or empty, plans every eligible pair on the round, including a
    /// side that is still unknown.
    /// Ignored when <paramref name="pairKeys" /> lists specific pairs.
    /// </param>
    public static MaterializeCupFromOccupiedSlotsResult Execute(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<string>? pairKeys,
        IReadOnlyList<Match> existingMatches,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage = null,
        bool planEntireRound = false)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(existingMatches);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (stage.IsSwiss)
        {
            return ExecuteSwiss(
                competition,
                stage,
                draws,
                pairKeys,
                existingMatches,
                clock,
                competitionStages,
                matchSummariesByStage,
                penaltiesByStage,
                planEntireRound);
        }

        return ExecuteCupTree(
            competition,
            stage,
            draws,
            pairKeys,
            existingMatches,
            clock,
            competitionStages,
            penaltiesByStage,
            matchSummariesByStage,
            planEntireRound);
    }

    private static MaterializeCupFromOccupiedSlotsResult ExecuteCupTree(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<string>? pairKeys,
        IReadOnlyList<Match> existingMatches,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        bool planEntireRound)
    {
        var pairContext = new CupBracketPairMaterialization.ResolutionContext(
            competitionStages,
            matchSummariesByStage,
            penaltiesByStage);

        ValidateCupTreeMaterializeRequest(
            competition,
            stage,
            draws,
            pairKeys,
            competitionStages,
            penaltiesByStage,
            planEntireRound);

        var requestEmpty = pairKeys is null || pairKeys.Count == 0;
        var targets = ResolveTargetPairs(
            stage,
            draws,
            pairKeys,
            requestEmpty,
            competitionStages,
            penaltiesByStage,
            pairContext,
            competition);
        if (targets.Count == 0)
        {
            return TryCompleteWhenNoTargets(stage, pairContext, requestEmpty)
                   ?? throw new ApplicationFailureException(
                       "No eligible bracket pairs to materialize.",
                       ApplicationErrorCodes.MaterializationFailure);
        }

        var knownById = IndexExistingMatchesOnStage(stage, existingMatches);
        var resolved = ResolveCupTreeFixtures(
            competition,
            stage,
            draws,
            targets,
            competitionStages,
            matchSummariesByStage,
            penaltiesByStage,
            clock);

        var legMatchOutcome = MatchCupTreeExistingLegs(resolved, knownById, existingMatches);
        if (legMatchOutcome.AlreadyComplete)
        {
            return new MaterializeCupFromOccupiedSlotsResult([], [.. legMatchOutcome.MatchedMatchIds], true);
        }

        if (legMatchOutcome.RejectsPartialState)
        {
            throw new ApplicationFailureException(
                "MaterializeCupFromOccupiedSlots requires empty target fixtures or an exact complete match (partial/divergent state is rejected).",
                ApplicationErrorCodes.MaterializationFailure);
        }

        return AttachCupTreeLegs(stage, resolved, clock);
    }

    private static void ValidateCupTreeMaterializeRequest(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<string>? pairKeys,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        bool planEntireRound)
    {
        if (!stage.CompetitionId.Equals(competition.Id))
        {
            throw new ApplicationFailureException(
                $"Stage '{stage.Id}' does not belong to competition '{competition.Id}'.",
                ApplicationErrorCodes.StageNotInCompetition);
        }

        EnsureMutable(competition, stage, draws, pairKeys, competitionStages, penaltiesByStage);
        CupCanonicalBracketTopologyGate.EnsureBeforeMaterialize(stage);

        if (stage.Rounds.Count == 0 || stage.Matchdays.Count > 0 || stage.Groups.Count > 0)
        {
            throw new ApplicationFailureException(
                "MaterializeCupFromOccupiedSlots requires a Cup stage (rounds only).",
                ApplicationErrorCodes.MaterializationFailure);
        }

        var requestEmpty = pairKeys is null || pairKeys.Count == 0;
        if (requestEmpty && !planEntireRound)
        {
            throw new ApplicationFailureException(
                "Planning a cup round requires pair keys or an explicit request to plan the whole round.",
                ApplicationErrorCodes.CupRoundPlanSelectionRequired);
        }
    }

    private static MaterializeCupFromOccupiedSlotsResult? TryCompleteWhenNoTargets(
        Stage stage,
        CupBracketPairMaterialization.ResolutionContext pairContext,
        bool requestEmpty) =>
        requestEmpty
        && stage.BracketPairs.Count > 0
        && stage.BracketPairs.All(pair => CupBracketPairMaterialization.IsConfrontationMaterialized(stage, pair, pairContext))
            ? new MaterializeCupFromOccupiedSlotsResult([], [], AlreadyComplete: true)
            : null;

    private static Dictionary<MatchId, Match> IndexExistingMatchesOnStage(
        Stage stage,
        IReadOnlyList<Match> existingMatches) =>
        existingMatches
            .Where(match => stage.HasMatch(match.Id))
            .ToDictionary(match => match.Id);

    private static List<(BracketPair Pair, Fixture Fixture, EntryId? Home, EntryId? Away, int ExpectedLegs)>
        ResolveCupTreeFixtures(
            Competition competition,
            Stage stage,
            StageDraws draws,
            List<BracketPair> targets,
            IReadOnlyList<Stage> competitionStages,
            IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
            IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
            IClock clock)
    {
        var resolved = new List<(BracketPair Pair, Fixture Fixture, EntryId? Home, EntryId? Away, int ExpectedLegs)>(
            targets.Count);
        foreach (var pair in targets)
        {
            var evaluation = CupPairEvaluation.Evaluate(
                new CupPairEvaluationInput(
                    competition,
                    stage,
                    draws,
                    pair,
                    competitionStages,
                    matchSummariesByStage,
                    true,
                    penaltiesByStage));
            var home = stage.FindSlot(pair.SlotAKey)?.EntryId;
            var away = stage.FindSlot(pair.SlotBKey)?.EntryId;
            if (!evaluation.EligibleForMaterialize
                || (home is { } knownHome && away is { } knownAway && knownHome.Equals(knownAway)))
            {
                throw new ApplicationFailureException(
                    $"Bracket pair '{pair.PairKey}' is not eligible for materialization.",
                    CupPairEvaluation.ResolveMaterializeErrorCode(evaluation));
            }

            var round = CupTreeRoundPairs.ResolveRound(stage, pair)
                        ?? throw new ApplicationFailureException(
                            $"Bracket pair '{pair.PairKey}' is not bound to a round.",
                            ApplicationErrorCodes.MaterializationFailure);
            var expectedLegs = CupConfrontationMaterializer.ExpectedLegsForRound(stage, round);

            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey)
                          ?? stage.AddFixture(
                              round.Id,
                              clock,
                              pair.SlotAKey,
                              pair.SlotBKey,
                              pair.PairKey);
            resolved.Add((pair, fixture, home, away, expectedLegs));
        }

        return resolved;
    }

    private static (bool AlreadyComplete, bool RejectsPartialState, HashSet<MatchId> MatchedMatchIds)
        MatchCupTreeExistingLegs(
            List<(BracketPair Pair, Fixture Fixture, EntryId? Home, EntryId? Away, int ExpectedLegs)> resolved,
            IReadOnlyDictionary<MatchId, Match> knownById,
            IReadOnlyList<Match> existingMatches)
    {
        var matchedIndexes = new HashSet<int>();
        var matchedMatchIds = new HashSet<MatchId>();
        for (var i = 0; i < resolved.Count; i++)
        {
            var item = resolved[i];
            if (!CupConfrontationMaterializer.TryMatchCompleteLegs(
                    item.Fixture,
                    item.Home,
                    item.Away,
                    knownById,
                    item.ExpectedLegs,
                    out var matchedIds))
            {
                continue;
            }

            matchedIndexes.Add(i);
            foreach (var matchId in matchedIds)
            {
                matchedMatchIds.Add(matchId);
            }
        }

        var allMatched = matchedIndexes.Count == resolved.Count;
        var noneMatched = matchedIndexes.Count == 0;
        var anyAttachments = resolved.Any(item => item.Fixture.MatchIds.Count > 0);
        var targetMatchIds = resolved.SelectMany(item => item.Fixture.MatchIds).ToHashSet();
        var unmatchedOnTargets = existingMatches
            .Where(match => targetMatchIds.Contains(match.Id) && !matchedMatchIds.Contains(match.Id))
            .ToArray();

        if (allMatched && unmatchedOnTargets.Length == 0)
        {
            return (true, false, matchedMatchIds);
        }

        var rejectsPartialState = !noneMatched || unmatchedOnTargets.Length > 0 || anyAttachments;
        return (false, rejectsPartialState, matchedMatchIds);
    }

    private static MaterializeCupFromOccupiedSlotsResult AttachCupTreeLegs(
        Stage stage,
        List<(BracketPair Pair, Fixture Fixture, EntryId? Home, EntryId? Away, int ExpectedLegs)> resolved,
        IClock clock)
    {
        var created = new List<Match>();
        var attached = new List<MatchId>();
        foreach (var legs in resolved.Select(item => CupConfrontationMaterializer.AttachLegs(
                     stage,
                     item.Fixture.Id,
                     item.Home,
                     item.Away,
                     item.ExpectedLegs,
                     clock)))
        {
            created.AddRange(legs);
            attached.AddRange(legs.Select(match => match.Id));
        }

        return new MaterializeCupFromOccupiedSlotsResult(created, attached, AlreadyComplete: false);
    }

    private static MaterializeCupFromOccupiedSlotsResult ExecuteSwiss(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<string>? pairKeys,
        IReadOnlyList<Match> existingMatches,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        bool planEntireRound)
    {
        _ = existingMatches;
        if (!stage.CompetitionId.Equals(competition.Id))
        {
            throw new ApplicationFailureException(
                $"Stage '{stage.Id}' does not belong to competition '{competition.Id}'.",
                ApplicationErrorCodes.StageNotInCompetition);
        }

        StageMaterializeGuard.EnsureCompetitionCanProduce(competition);
        StageMaterializeGuard.EnsureStageReadyForMaterialize(stage);
        StructureDrawConsumptionGate.EnsureNoObsoleteDrawsOnStage(stage, draws);
        CupCanonicalBracketTopologyGate.EnsureBeforeMaterialize(stage);

        if (stage.SwissSettings?.TeamCount is null)
        {
            throw new ApplicationFailureException(
                "Swiss phase has no team count; rebuild the structure before creating round 1 matches.",
                ApplicationErrorCodes.StructureNotMutable);
        }

        var shape = EntryRoundShape.For(stage);
        var requestEmpty = pairKeys is null || pairKeys.Count == 0;
        if (requestEmpty && !planEntireRound)
        {
            throw new ApplicationFailureException(
                "Planning a cup round requires pair keys or an explicit request to plan the whole round.",
                ApplicationErrorCodes.CupRoundPlanSelectionRequired);
        }

        var pairContext = new CupBracketPairMaterialization.ResolutionContext(
            competitionStages,
            matchSummariesByStage,
            penaltiesByStage);
        var targets = ResolveSwissTargetPairs(
            stage,
            pairKeys,
            requestEmpty,
            pairContext);
        switch (targets.Count)
        {
            case > 0
                when shape.Pairs.All(pair =>
                    targets.Any(target => string.Equals(target.PairKey, pair.PairKey, StringComparison.Ordinal))
                    || CupBracketPairMaterialization.IsConfrontationMaterialized(stage, pair, pairContext)):
                SwissRoundOneRoster.EnsureCompositionMatchesSlotOccupants(stage, competitionStages);
                break;
            case 0 when requestEmpty && shape.Pairs.Count > 0 && shape.Pairs.All(pair =>
                CupBracketPairMaterialization.IsConfrontationMaterialized(stage, pair, pairContext)):
                stage.RecordSwissRoundOneByeIfEligible();
                return new MaterializeCupFromOccupiedSlotsResult([], [], true);
            case 0:
                throw new ApplicationFailureException(
                    "No eligible bracket pairs to materialize.",
                    ApplicationErrorCodes.MaterializationFailure);
        }

        var matchday = stage.Matchdays.FirstOrDefault(item => item.Number == 1)
                       ?? stage.AddMatchday(1, clock);
        var created = new List<Match>(targets.Count);
        foreach (var pair in targets)
        {
            var home = stage.FindSlot(pair.SlotAKey)?.EntryId
                       ?? throw new ApplicationFailureException(
                           $"Bracket pair '{pair.PairKey}' is not eligible for materialization.",
                           ApplicationErrorCodes.SwissPairIncomplete);
            var away = stage.FindSlot(pair.SlotBKey)?.EntryId
                       ?? throw new ApplicationFailureException(
                           $"Bracket pair '{pair.PairKey}' is not eligible for materialization.",
                           ApplicationErrorCodes.SwissPairIncomplete);
            var fixture = stage.AddFixture(
                matchday.Id,
                clock,
                pair.SlotAKey,
                pair.SlotBKey,
                pair.PairKey);
            var match = Match.Create(competition.Id, stage.Id, home, away, clock);
            stage.AttachMatch(fixture.Id, match.Id, 1, clock);
            created.Add(match);
        }

        stage.RecordSwissRoundOneByeIfEligible();

        return new MaterializeCupFromOccupiedSlotsResult(
            created,
            [.. created.Select(match => match.Id)],
            false);
    }

    private static List<BracketPair> ResolveTargetPairs(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<string>? pairKeys,
        bool requestEmpty,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        CupBracketPairMaterialization.ResolutionContext? pairContext,
        Competition? competition = null)
    {
        if (requestEmpty)
        {
            return
            [
                .. stage.BracketPairs.Where(pair =>
                    IsEligible(stage, draws, pair, competitionStages, penaltiesByStage, pairContext, competition))
            ];
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var targets = new List<BracketPair>(pairKeys!.Count);
        foreach (var rawKey in pairKeys)
        {
            if (string.IsNullOrWhiteSpace(rawKey))
            {
                throw new ApplicationFailureException(
                    "Bracket pair keys must be non-empty.",
                    ApplicationErrorCodes.MaterializationPairKeyInvalid);
            }

            string key;
            try
            {
                key = PairKey.Create(rawKey).Value;
            }
            catch (DomainException)
            {
                throw new ApplicationFailureException(
                    $"Bracket pair key '{rawKey}' is invalid.",
                    ApplicationErrorCodes.MaterializationPairKeyInvalid);
            }

            if (!seen.Add(key))
            {
                throw new ApplicationFailureException(
                    $"Duplicate bracket pair key '{key}' in the batch.",
                    ApplicationErrorCodes.MaterializationPairKeyInvalid);
            }

            var pair = stage.FindBracketPair(key)
                       ?? throw new ApplicationFailureException(
                           $"Bracket pair '{key}' was not found on the stage.",
                           ApplicationErrorCodes.MaterializationFailure);

            if (!IsEligible(stage, draws, pair, competitionStages, penaltiesByStage, pairContext, competition))
            {
                var evaluation = CupPairEvaluation.Evaluate(
                    new CupPairEvaluationInput(
                        competition!,
                        stage,
                        draws,
                        pair,
                        competitionStages,
                        pairContext?.MatchSummariesByStage,
                        true,
                        penaltiesByStage));
                throw new ApplicationFailureException(
                    $"Bracket pair '{key}' is not eligible for materialization.",
                    CupPairEvaluation.ResolveMaterializeErrorCode(evaluation));
            }

            targets.Add(pair);
        }

        return targets;
    }

    /// <summary>
    /// Bracket pairs that <see cref="Execute"/> would materialize when <c>pairKeys</c> is empty.
    /// </summary>
    public static int CountEligiblePairs(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        Competition? competition = null,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        var context = new CupBracketPairMaterialization.ResolutionContext(competitionStages, matchSummariesByStage, penaltiesByStage);

        return stage.IsSwiss
            ? stage.BracketPairs.Count(pair =>
                SwissRoundOneMaterialization.IsEligible(stage, pair, context))
            : stage.BracketPairs.Count(pair =>
                IsEligible(stage, draws, pair, competitionStages, penaltiesByStage, context, competition));
    }

    /// <summary>Eligible pair keys (no side effects).</summary>
    internal static IReadOnlyList<string> CollectEligiblePairKeys(
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        Competition? competition = null,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        var context = new CupBracketPairMaterialization.ResolutionContext(competitionStages, matchSummariesByStage, penaltiesByStage);

        return stage.IsSwiss ? [.. stage.BracketPairs.Where(pair => SwissRoundOneMaterialization.IsEligible(stage, pair, context)).Select(pair => pair.PairKey)] : [.. stage.BracketPairs.Where(pair => IsEligible(stage, draws, pair, competitionStages, penaltiesByStage, context, competition)).Select(pair => pair.PairKey)];
    }

    private static List<BracketPair> ResolveSwissTargetPairs(
        Stage stage,
        IReadOnlyList<string>? pairKeys,
        bool requestEmpty,
        CupBracketPairMaterialization.ResolutionContext? pairContext)
    {
        if (requestEmpty)
        {
            return
            [
                .. stage.BracketPairs.Where(pair => SwissRoundOneMaterialization.IsEligible(stage, pair, pairContext))
            ];
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var targets = new List<BracketPair>(pairKeys!.Count);
        foreach (var rawKey in pairKeys)
        {
            if (string.IsNullOrWhiteSpace(rawKey))
            {
                throw new ApplicationFailureException(
                    "Bracket pair keys must be non-empty.",
                    ApplicationErrorCodes.MaterializationPairKeyInvalid);
            }

            string key;
            try
            {
                key = PairKey.Create(rawKey).Value;
            }
            catch (DomainException)
            {
                throw new ApplicationFailureException(
                    $"Bracket pair key '{rawKey}' is invalid.",
                    ApplicationErrorCodes.MaterializationPairKeyInvalid);
            }

            if (!seen.Add(key))
            {
                throw new ApplicationFailureException(
                    $"Duplicate bracket pair key '{key}' in the batch.",
                    ApplicationErrorCodes.MaterializationPairKeyInvalid);
            }

            var pair = stage.FindBracketPair(key)
                       ?? throw new ApplicationFailureException(
                           $"Bracket pair '{key}' was not found on the stage.",
                           ApplicationErrorCodes.MaterializationFailure);

            if (!SwissRoundOneMaterialization.IsCompletePair(stage, pair))
            {
                throw new ApplicationFailureException(
                    "Complete both slots in the pair before creating its match.",
                    ApplicationErrorCodes.SwissPairIncomplete);
            }

            if (!SwissRoundOneMaterialization.IsEligible(stage, pair, pairContext))
            {
                throw new ApplicationFailureException(
                    $"Bracket pair '{key}' is not eligible for materialization.",
                    ApplicationErrorCodes.MaterializationFailure);
            }

            targets.Add(pair);
        }

        return targets;
    }

    private static bool IsEligible(
        Stage stage,
        StageDraws draws,
        BracketPair pair,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        CupBracketPairMaterialization.ResolutionContext? pairContext = null,
        Competition? competition = null) =>
        CupBracketPairMaterialization.IsEligibleForMaterialization(
            stage,
            draws,
            pair,
            competitionStages,
            penaltiesByStage,
            pairContext,
            competition);

    /// <summary>
    /// Cup-tree materialization guards: registered shape in Ready or Running; legacy cups Ready only.
    /// Does not unlock structure shape/feed edits; Running allows add-only match production on the tree.
    /// </summary>
    private static void EnsureMutable(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<string>? pairKeys,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        StageMaterializeGuard.EnsureCompetitionCanProduce(competition);
        StageMaterializeGuard.EnsureCupStageMaterializable(stage);
        StructureMaterializeExecutionGate.EnsureCupStage(stage);
        StructureMaterializeAttributionGate.EnsureCupStage(stage, draws, pairKeys, competitionStages, penaltiesByStage);
        StructureDrawConsumptionGate.EnsureNoObsoleteDrawsOnStage(stage, draws);
    }
}
