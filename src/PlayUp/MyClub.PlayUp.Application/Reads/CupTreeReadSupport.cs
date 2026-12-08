// -----------------------------------------------------------------------
// <copyright file="CupTreeReadSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Progression;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Shared cup-tree read projections (lot 4) — round order, hub/schematic shape, intra-phase progression attention.
/// </summary>
internal static class CupTreeReadSupport
{
    internal static StructureCupShapeDto? MapCupShape(Stage stage) =>
        stage.CupShape is not { } shape
            ? null
            : new StructureCupShapeDto(
                shape.FirstRoundConfrontations,
                shape.RoundCount,
                shape.ThirdPlaceEnabled);

    /// <summary>
    /// Rounds in ascending <see cref="Round.CupTreeRoundNumber"/> (competitive 1..N, third place last).
    /// Legacy mono-round cups return list order.
    /// </summary>
    internal static IReadOnlyList<Round> RoundsInFormOrder(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.CupShape is null || stage.Rounds.Count == 0)
        {
            return stage.Rounds;
        }

        return
        [
            .. stage.Rounds
                .OrderBy(round => round.CupTreeRoundNumber == CupShape.ThirdPlaceRoundNumber
                    ? int.MaxValue
                    : round.CupTreeRoundNumber ?? int.MaxValue)
                .ThenBy(round => round.Name, StringComparer.Ordinal)
        ];
    }

    internal static int RoundDisplayOrder(Stage stage, Round round)
    {
        var ordered = RoundsInFormOrder(stage);
        for (var index = 0; index < ordered.Count; index++)
        {
            if (ordered[index].Id.Equals(round.Id))
            {
                return index;
            }
        }

        return ordered.Count == 0 ? 0 : Math.Max(0, ordered.Count - 1);
    }

    internal static StructureCupTreeRoundReadDto[] AssembleCupTreeRounds(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage)
    {
        if (stage.CupShape is null)
        {
            return [];
        }

        var mutable = StructureMaterializeAssembler.IsCupMaterializeCommandEnabled(competition, stage);
        var pairContext = new CupBracketPairMaterialization.ResolutionContext(
            competitionStages,
            matchSummariesByStage);
        var rounds = RoundsInFormOrder(stage);
        var list = new List<StructureCupTreeRoundReadDto>(rounds.Count);
        foreach (var round in rounds)
        {
            var cupTreeRoundNumber = round.CupTreeRoundNumber ?? 0;
            var pairsInRound = stage.BracketPairs
                .Where(pair => PairBelongsToCupRound(stage, pair, cupTreeRoundNumber))
                .ToArray();
            var eligible = 0;
            var pendingProgressionFixtures = new List<Guid>();
            var scope = new CupCreatableRoundRead.Scope(cupTreeRoundNumber, pairsInRound);
            foreach (var pair in pairsInRound)
            {
                var evaluation = CupPairEvaluation.Evaluate(
                    new CupPairEvaluationInput(
                        competition,
                        stage,
                        pair,
                        competitionStages,
                        matchSummariesByStage,
                        mutable));
                if (evaluation.EligibleForMaterialize
                    && CupTreeMaterializationPrerequisites.AllowsMaterializingPair(stage, pair, pairContext))
                {
                    eligible++;
                }
            }

            CollectPendingFormProgressionFixtureIds(stage, pairsInRound, matchSummariesByStage, pendingProgressionFixtures);

            var tie = Stage.ResolveEffectiveTieFormat(round, stage.Regulation);
            list.Add(
                new StructureCupTreeRoundReadDto(
                    cupTreeRoundNumber,
                    round.Id.Value,
                    round.Name,
                    MapTieFormat(tie),
                    eligible,
                    MaterializeCommandEnabled: mutable && eligible > 0,
                    CupCreatableRoundRead.CountCapacityMatchSlots(stage, scope),
                    CupCreatableRoundRead.CountMaterializedMatchSlots(stage, scope),
                    pendingProgressionFixtures.Count == 0 ? null : pendingProgressionFixtures));
        }

        return [.. list];
    }

    internal static List<StructureConfrontationSegmentDto> BuildConfrontationSegments(Stage stage)
    {
        var segments = new List<StructureConfrontationSegmentDto>();
        StructureConfrontationSegmentDto? current = null;
        var orderedRounds = RoundsInFormOrder(stage);

        for (var index = 0; index < orderedRounds.Count; index++)
        {
            var round = orderedRounds[index];
            var tie = Stage.ResolveEffectiveTieFormat(round, stage.Regulation);
            var roundRef = new StructureConfrontationRoundRefDto(
                round.Id.Value,
                round.Name,
                index,
                InheritsDefaultTieFormat: round.TieFormat is null);
            if (current is not null && SameTieSignature(current, tie))
            {
                current = current with { Rounds = [.. current.Rounds, roundRef] };
                segments[^1] = current;
                continue;
            }

            current = new StructureConfrontationSegmentDto(
                [roundRef],
                tie.NumberOfLegs,
                tie.AggregateScoring,
                HasAwayGoalsRule: tie.AwayGoalsRule is not null,
                HasTieExtraTime: tie.ExtraTimeRule is not null,
                HasTiePenaltyShootout: tie.PenaltyShootoutRule is not null);
            segments.Add(current);
        }

        return segments;
    }

    internal static Guid ResolveProgressionRoundId(Stage stage, ProgressionPath path)
    {
        if (stage.CupShape is not null)
        {
            var pair = stage.BracketPairs.FirstOrDefault(candidate =>
                string.Equals(candidate.PairKey, path.SourcePairKey, StringComparison.Ordinal));
            if (pair is not null)
            {
                var round = CupBracketRoundMapping.ResolveRoundOwningPair(
                    stage.Rounds,
                    stage.CupShape,
                    stage.BracketPairs,
                    pair);
                if (round is not null)
                {
                    return round.Id.Value;
                }
            }
        }

        if (stage.Rounds.Count == 1)
        {
            return stage.Rounds[0].Id.Value;
        }

        foreach (var round in stage.Rounds)
        {
            if (round.Fixtures.Any(fixture =>
                    string.Equals(fixture.BracketPairKey, path.SourcePairKey, StringComparison.Ordinal)))
            {
                return round.Id.Value;
            }
        }

        var fallbackPair = stage.BracketPairs.FirstOrDefault(candidate =>
            string.Equals(candidate.PairKey, path.SourcePairKey, StringComparison.Ordinal));
        if (stage.CupShape is not null && fallbackPair is not null)
        {
            var round = CupBracketRoundMapping.ResolveRoundOwningPair(
                stage.Rounds,
                stage.CupShape,
                stage.BracketPairs,
                fallbackPair);
            if (round is not null)
            {
                return round.Id.Value;
            }
        }

        return stage.Rounds.Count > 0 ? RoundsInFormOrder(stage)[^1].Id.Value : Guid.Empty;
    }

    internal static bool ShouldProjectProgressionPath(Stage stage, ProgressionPath path)
    {
        if (stage.CupShape is null)
        {
            return true;
        }

        var pair = stage.BracketPairs.FirstOrDefault(candidate =>
            string.Equals(candidate.PairKey, path.SourcePairKey, StringComparison.Ordinal));
        if (pair is { IsThirdPlace: true })
        {
            return false;
        }

        if (path.Outcome == ProgressionOutcome.Winner
            && pair is not null
            && pair.RoundNumber != stage.CupShape.RoundCount)
        {
            return false;
        }

        return pair is null || !pair.IsThirdPlace;
    }

    internal static void CollectCupFormFeedAttentions(
        Stage stage,
        IReadOnlyList<MatchAttentionSlice> matches,
        List<NeedsAttentionItemDto> items)
    {
        if (stage.CupShape is null)
        {
            return;
        }

        foreach (var sourcePair in stage.BracketPairs.Where(pair => !pair.IsThirdPlace))
        {
            var fixture = stage.FindFixtureByBracketPairKey(sourcePair.PairKey);
            if (fixture is null || !AllLegsFinished(fixture, matches))
            {
                continue;
            }

            FixtureOutcome outcome;
            try
            {
                var round = CupTreeRoundPairs.ResolveRound(stage, sourcePair)
                            ?? stage.Rounds.FirstOrDefault();
                if (round is null)
                {
                    continue;
                }

                var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, matches);
                outcome = FixtureOutcomeResolver.Resolve(
                    Stage.ResolveEffectiveTieFormat(round, stage.Regulation),
                    snapshot);
            }
            catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
            {
                continue;
            }

            foreach (var downstream in stage.BracketPairs)
            {
                TryAttentionForFeed(
                    stage,
                    sourcePair.PairKey,
                    outcome,
                    downstream,
                    downstream.SlotAKey,
                    downstream.SlotAFeed,
                    fixture,
                    items);
                TryAttentionForFeed(
                    stage,
                    sourcePair.PairKey,
                    outcome,
                    downstream,
                    downstream.SlotBKey,
                    downstream.SlotBFeed,
                    fixture,
                    items);
            }
        }
    }

    internal static IReadOnlyList<SchematicFeedWireDto> BuildFeedWires(Stage stage)
    {
        if (stage.CupShape is null)
        {
            return [];
        }

        var wires = new List<SchematicFeedWireDto>();
        foreach (var pair in stage.BracketPairs)
        {
            AppendWire(wires, pair, pair.SlotAFeed, pair.SlotAKey);
            AppendWire(wires, pair, pair.SlotBFeed, pair.SlotBKey);
        }

        return wires;
    }

    internal static SchematicFeedOriginDto? MapCupFormFeedOrigin(
        Stage stage,
        string slotKey,
        BracketPairSlotFeed feed,
        IReadOnlyList<Stage> competitionStages)
    {
        var sourcePair = stage.BracketPairs.FirstOrDefault(pair =>
            string.Equals(pair.PairKey, feed.SourcePairKey, StringComparison.Ordinal));
        var fixture = sourcePair is null ? null : stage.FindFixtureByBracketPairKey(sourcePair.PairKey);
        return new SchematicFeedOriginDto(
            FeedKind.Progression,
            SourceStageId: stage.Id.Value,
            SourceStageName: stage.Name.Value,
            SourcePairKey: feed.SourcePairKey,
            SourceFixtureNumber: fixture is null ? null : FindFixtureNumber(stage, fixture.Id),
            Outcome: feed.Outcome,
            SlotKey: slotKey);
    }

    internal static IReadOnlyDictionary<string, int> MaterializeEligibleCountByCupRound(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage)
    {
        if (stage.CupShape is null)
        {
            return new Dictionary<string, int>(StringComparer.Ordinal);
        }

        var mutable = StructureMaterializeAssembler.IsCupMaterializeCommandEnabled(competition, stage);
        var pairContext = new CupBracketPairMaterialization.ResolutionContext(
            competitionStages,
            matchSummariesByStage);
        var counts = new Dictionary<int, int>();
        foreach (var pair in stage.BracketPairs)
        {
            var evaluation = CupPairEvaluation.Evaluate(
                new CupPairEvaluationInput(
                    competition,
                    stage,
                    pair,
                    competitionStages,
                    matchSummariesByStage,
                    mutable));
            if (!evaluation.EligibleForMaterialize
                || !CupTreeMaterializationPrerequisites.AllowsMaterializingPair(stage, pair, pairContext))
            {
                continue;
            }

            var roundNumber = pair.IsThirdPlace ? CupShape.ThirdPlaceRoundNumber : pair.RoundNumber;
            counts.TryGetValue(roundNumber, out var current);
            counts[roundNumber] = current + 1;
        }

        return counts.ToDictionary(pair => pair.Key.ToString(CultureInfo.InvariantCulture), pair => pair.Value);
    }

    private static void AppendWire(
        List<SchematicFeedWireDto> wires,
        BracketPair targetPair,
        BracketPairSlotFeed? feed,
        string targetSlotKey)
    {
        if (feed is null)
        {
            return;
        }

        wires.Add(new SchematicFeedWireDto(feed.SourcePairKey, targetSlotKey, feed.Outcome, targetPair.PairKey));
    }

    private static void TryAttentionForFeed(
        Stage stage,
        string normalizedSourcePairKey,
        FixtureOutcome outcome,
        BracketPair downstream,
        string slotKey,
        BracketPairSlotFeed? feed,
        Fixture sourceFixture,
        List<NeedsAttentionItemDto> items)
    {
        if (feed is null
            || !string.Equals(
                BracketPair.NormalizePairKey(feed.SourcePairKey),
                BracketPair.NormalizePairKey(normalizedSourcePairKey),
                StringComparison.Ordinal))
        {
            return;
        }

        var expected = feed.Outcome == ProgressionOutcome.Winner
            ? outcome.WinnerEntryId
            : outcome.LoserEntryId;
        var slot = stage.FindSlot(slotKey);
        if (slot?.EntryId is null)
        {
            items.Add(new NeedsAttentionItemDto(
                NeedsAttentionAssembler.SourceProgressionPending,
                NeedsAttentionAssembler.SeverityBlocking,
                "Fixture",
                sourceFixture.Id.Value.ToString()));
            return;
        }

        if (!slot.EntryId.Equals(expected))
        {
            items.Add(new NeedsAttentionItemDto(
                NeedsAttentionAssembler.SourceProgressionConflict,
                NeedsAttentionAssembler.SeverityBlocking,
                "Fixture",
                sourceFixture.Id.Value.ToString()));
        }
    }

    private static void CollectPendingFormProgressionFixtureIds(
        Stage stage,
        IReadOnlyList<BracketPair> pairsInRound,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        List<Guid> fixtureIds)
    {
        if (matchSummariesByStage is null
            || !matchSummariesByStage.TryGetValue(stage.Id, out var rows))
        {
            return;
        }

        var slices = MatchAttentionSlice.FromSummaryRows(
            new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> { [stage.Id] = rows });
        var stageMatches = slices.TryGetValue(stage.Id, out var list) ? list : [];

        foreach (var pair in pairsInRound)
        {
            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            if (fixture is null || !AllLegsFinished(fixture, stageMatches))
            {
                continue;
            }

            if (HasPendingIntraPhaseFeed(stage, pair, fixture, stageMatches))
            {
                fixtureIds.Add(fixture.Id.Value);
            }
        }
    }

    private static bool HasPendingIntraPhaseFeed(
        Stage stage,
        BracketPair sourcePair,
        Fixture fixture,
        IReadOnlyList<MatchAttentionSlice> matches)
    {
        FixtureOutcome outcome;
        try
        {
            var round = CupTreeRoundPairs.ResolveRound(stage, sourcePair)
                        ?? stage.Rounds.FirstOrDefault();
            if (round is null)
            {
                return false;
            }

            var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, matches);
            outcome = FixtureOutcomeResolver.Resolve(
                Stage.ResolveEffectiveTieFormat(round, stage.Regulation),
                snapshot);
        }
        catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
        {
            return false;
        }

        foreach (var downstream in stage.BracketPairs)
        {
            if (IsFeedPending(stage, sourcePair.PairKey, outcome, downstream.SlotAKey, downstream.SlotAFeed))
            {
                return true;
            }

            if (IsFeedPending(stage, sourcePair.PairKey, outcome, downstream.SlotBKey, downstream.SlotBFeed))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFeedPending(
        Stage stage,
        string sourcePairKey,
        FixtureOutcome outcome,
        string slotKey,
        BracketPairSlotFeed? feed)
    {
        if (feed is null
            || !string.Equals(
                BracketPair.NormalizePairKey(feed.SourcePairKey),
                BracketPair.NormalizePairKey(sourcePairKey),
                StringComparison.Ordinal))
        {
            return false;
        }

        var expected = feed.Outcome == ProgressionOutcome.Winner
            ? outcome.WinnerEntryId
            : outcome.LoserEntryId;
        var slot = stage.FindSlot(slotKey);
        return slot?.EntryId is null || !slot.EntryId.Equals(expected);
    }

    private static bool PairBelongsToCupRound(Stage stage, BracketPair pair, int cupTreeRoundNumber)
    {
        if (pair.IsThirdPlace)
        {
            return cupTreeRoundNumber == CupShape.ThirdPlaceRoundNumber;
        }

        return pair.RoundNumber == cupTreeRoundNumber;
    }

    private static bool AllLegsFinished(Fixture fixture, IReadOnlyList<MatchAttentionSlice> matches)
    {
        if (fixture.MatchIds.Count == 0)
        {
            return false;
        }

        foreach (var matchId in fixture.MatchIds)
        {
            var match = matches.FirstOrDefault(candidate => candidate.Id.Equals(matchId));
            if (match is null || match.Status != MatchStatus.Finished)
            {
                return false;
            }
        }

        return true;
    }

    private static StructureTieFormatSummaryDto MapTieFormat(TieFormat tie) =>
        new(
            tie.NumberOfLegs,
            tie.AggregateScoring,
            tie.AwayGoalsRule is not null,
            tie.ExtraTimeRule is not null,
            tie.PenaltyShootoutRule is not null);

    private static bool SameTieSignature(StructureConfrontationSegmentDto segment, TieFormat tie) =>
        segment.NumberOfLegs == tie.NumberOfLegs
        && segment.AggregateScoring == tie.AggregateScoring
        && segment.HasAwayGoalsRule == (tie.AwayGoalsRule is not null)
        && segment.HasTieExtraTime == (tie.ExtraTimeRule is not null)
        && segment.HasTiePenaltyShootout == (tie.PenaltyShootoutRule is not null);

    private static int? FindFixtureNumber(Stage stage, FixtureId fixtureId)
    {
        foreach (var round in stage.Rounds)
        {
            var fixtures = round.Fixtures.OrderBy(f => f.Id.Value).ToArray();
            for (var index = 0; index < fixtures.Length; index++)
            {
                if (fixtures[index].Id.Equals(fixtureId))
                {
                    return index + 1;
                }
            }
        }

        return null;
    }
}
