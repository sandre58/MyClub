// -----------------------------------------------------------------------
// <copyright file="ResolveFinalRankings.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Pure Application resolution: FixtureOutcome + FinalRankingRules → FinalRankingInstruction[].
/// No Stage mutation, no persistence, no Host Apply — Read projection only.
/// </summary>
public static class ResolveFinalRankings
{
    /// <summary>
    /// Resolves all determinable final placements across competition stages.
    /// Undecided / unmaterialized sources are skipped (partial outcome — missing ranks are not invented).
    /// </summary>
    /// <param name="stages">Competition stages (canonical instances).</param>
    /// <param name="matchesByStage">Matches keyed by owning stage.</param>
    /// <returns>Determined placements ordered by rank; empty when none can be derived.</returns>
    public static IReadOnlyList<FinalRankingInstruction> Execute(
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>> matchesByStage) =>
        Execute(stages, MatchAttentionSlice.FromMatchesByStage(matchesByStage));

    /// <summary>
    /// Resolves all determinable final placements from projected match summary rows.
    /// </summary>
    /// <param name="stages">Competition stages (canonical instances).</param>
    /// <param name="matchesByStage">Summary rows keyed by owning stage.</param>
    /// <returns>Determined placements ordered by rank; empty when none can be derived.</returns>
    public static IReadOnlyList<FinalRankingInstruction> Execute(
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage) =>
        Execute(stages, MatchAttentionSlice.FromSummaryRows(matchesByStage));

    /// <summary>
    /// Resolves all determinable final placements from attention read slices.
    /// </summary>
    private static IReadOnlyList<FinalRankingInstruction> Execute(
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>> matchesByStage)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        var byRank = new SortedDictionary<int, EntryId>();

        foreach (var stage in stages)
        {
            var rules = stage.Regulation.FinalRankingRules;
            if (rules is null)
            {
                continue;
            }

            var stageMatches = matchesByStage.TryGetValue(stage.Id, out var list) ? list : [];
            var sourceKeys = rules.Paths
                .Select(path => path.SourcePairKey)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            foreach (var sourcePairKey in sourceKeys)
            {
                if (!TryResolveSourceAwards(stage, sourcePairKey, stageMatches, rules, out var instructions))
                {
                    continue;
                }

                foreach (var instruction in instructions)
                {
                    // First determined award for a rank wins; Domain rules already uniquify within one ruleset.
                    byRank.TryAdd(instruction.Rank, instruction.EntryId);
                }
            }
        }

        return [.. byRank.Select(pair => new FinalRankingInstruction(pair.Key, pair.Value))];
    }

    private static bool TryResolveSourceAwards(
        Stage stage,
        PairKey sourcePairKey,
        IReadOnlyList<MatchAttentionSlice> matches,
        FinalRankingRules rules,
        out IReadOnlyList<FinalRankingInstruction> instructions)
    {
        instructions = [];

        var fixture = ResolveFixtureFromSourcePairKey(stage, sourcePairKey);
        if (fixture is null)
        {
            return false;
        }

        var round = stage.Rounds.FirstOrDefault(candidate =>
            candidate.Fixtures.Any(f => f.Id.Equals(fixture.Id)));
        if (round is null)
        {
            return false;
        }

        if (!AllLegsFinished(fixture, matches))
        {
            return false;
        }

        try
        {
            var tieFormat = Stage.ResolveEffectiveTieFormat(round, stage.Regulation);
            if (fixture.Attachments.Count != tieFormat.NumberOfLegs)
            {
                return false;
            }

            var attachedIds = fixture.Attachments.Select(a => a.MatchId).ToHashSet();
            var fixtureMatches = matches.Where(m => attachedIds.Contains(m.Id)).ToArray();
            if (fixtureMatches.Length != fixture.Attachments.Count)
            {
                return false;
            }

            var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, fixtureMatches);
            var outcome = FixtureOutcomeResolver.Resolve(tieFormat, snapshot);
            instructions = FinalRankingApplier.ApplyForSource(rules, sourcePairKey, outcome);
            return instructions.Count > 0;
        }
        catch (DomainException)
        {
            return false;
        }
        catch (ApplicationFailureException)
        {
            return false;
        }
    }

    private static Fixture? ResolveFixtureFromSourcePairKey(Stage stage, PairKey sourcePairKey) =>
        stage.FindFixtureByBracketPairKey(sourcePairKey);

    private static bool AllLegsFinished(Fixture fixture, IReadOnlyList<MatchAttentionSlice> matches) =>
        fixture.Attachments.Count != 0
        && FixtureConfrontationSnapshotAssembler.AreLegsReadyForResolution(fixture, matches);
}
