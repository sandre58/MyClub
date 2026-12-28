// -----------------------------------------------------------------------
// <copyright file="StageConfrontationMaterializationState.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Shared confrontation coverage for Materialize workspace and Start readiness (Ch/G/Cup).
/// </summary>
internal static class StageConfrontationMaterializationState
{
    /// <summary>
    /// Ready Championship / Groups whose structural prerequisites are met but round-robin yields no confrontation.
    /// </summary>
    internal static bool LacksExploitableInitialConfrontations(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);

        if (stage.Status is not StageStatus.Ready)
        {
            return false;
        }

        var format = StructureSkeleton.InferFormat(stage);
        return format switch
        {
            StructureFormatKind.Championship when ChampionshipSwissPhasePlaces.IsRosterComplete(
                    competition,
                    stage,
                    competitionStages) =>
                CountChampionshipDeterminedConfrontations(competition, stage, competitionStages) == 0,
            StructureFormatKind.Groups when AreGroupsReady(stage) =>
                CountGroupsDeterminedConfrontations(stage) == 0,
            _ => false
        };
    }

    /// <summary>
    /// Count of confrontations that are determined and not yet materialized on a Ready stage,
    /// whatever the competition status: a phase must not start without them.
    /// Swiss counts entry-round pairs whose two cases are occupied and have no fixture yet.
    /// </summary>
    internal static int CountEligibleUnmaterialized(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<MatchSummaryRow> matchSummaries,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(matchSummaries);

        if (stage.Status is not StageStatus.Ready)
        {
            return 0;
        }

        var format = StructureSkeleton.InferFormat(stage);
        return format switch
        {
            StructureFormatKind.Championship => CountChampionshipEligible(
                competition,
                stage,
                competitionStages,
                matchSummaries),
            StructureFormatKind.Groups => CountGroupsEligible(stage, matchSummaries),
            StructureFormatKind.Cup => CountCupEligible(competition, stage, draws, competitionStages, matchSummaries, penaltiesByStage),
            StructureFormatKind.Swiss => CountSwissEligible(stage),
            null => 0,
            _ => 0
        };
    }

    private static int CountSwissEligible(Stage stage)
    {
        if (stage.Status is not StageStatus.Ready || stage.SwissSettings?.TeamCount is null)
        {
            return 0;
        }

        var count = 0;
        foreach (var pair in EntryRoundShape.For(stage).Pairs)
        {
            var slotA = stage.FindSlot(pair.SlotAKey)?.EntryId;
            var slotB = stage.FindSlot(pair.SlotBKey)?.EntryId;
            if (slotA is null || slotB is null || slotA.Equals(slotB))
            {
                continue;
            }

            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            if (fixture is null || fixture.Attachments.Count == 0)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountChampionshipEligible(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<MatchSummaryRow> matchSummaries)
    {
        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            return 0;
        }

        var entries = ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, stage);
        if (entries.Count < 2)
        {
            return 0;
        }

        var determined = CountChampionshipDeterminedConfrontations(competition, stage, competitionStages);
        if (determined == 0)
        {
            return 0;
        }

        var covered = CoveredPairs(stage, matchSummaries);
        var pairs = ChampionshipDeterminedPairs(entries, stage.MatchGenerationFormat);
        var materialized = pairs.Count(pair =>
            covered.Contains(MaterializeMatches.CoverageKey(pair.Home, pair.Away, stage.MatchGenerationFormat)));
        return determined - materialized;
    }

    private static int CountChampionshipDeterminedConfrontations(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            return 0;
        }

        var entries = ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, stage);
        return ChampionshipDeterminedPairs(entries, stage.MatchGenerationFormat).Length;
    }

    private static (EntryId Home, EntryId Away)[] ChampionshipDeterminedPairs(
        IReadOnlyList<EntryId> entries,
        MatchGenerationFormat format) =>
        entries.Count < 2
            ? []
            : [.. MaterializeMatches.BuildRoundRobinRounds(entries, format).SelectMany(round => round)];

    private static int CountGroupsEligible(
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matchSummaries)
    {
        if (!AreGroupsReady(stage))
        {
            return 0;
        }

        var covered = CoveredPairs(stage, matchSummaries);
        var determined = CountGroupsDeterminedConfrontations(stage);
        return determined == 0
            ? 0
            : (from @group in stage.Groups
               where @group.EntryIds.Count >= 2
               select MaterializeMatches.BuildRoundRobinRounds([.. @group.EntryIds], stage.MatchGenerationFormat)
                   .SelectMany(round => round)
                into pairs
               select pairs.Count(pair =>
                   !covered.Contains(
                       MaterializeMatches.CoverageKey(pair.Home, pair.Away, stage.MatchGenerationFormat)))).Sum();
    }

    private static int CountGroupsDeterminedConfrontations(Stage stage) =>
        stage.Groups
            .Where(group => group.EntryIds.Count >= 2)
            .Sum(group => MaterializeMatches.BuildRoundRobinRounds(
                    [.. group.EntryIds],
                    stage.MatchGenerationFormat)
                .Sum(round => round.Count));

    private static bool AreGroupsReady(Stage stage) =>
        stage.Groups.Count > 0 && stage.Groups.All(group => group.EntryIds.Count >= 2);

    private static int CountCupEligible(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<MatchSummaryRow> matchSummaries,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (stage.BracketPairs.Count == 0)
        {
            return 0;
        }

        var summariesByStage = matchSummaries
            .GroupBy(row => row.StageId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<MatchSummaryRow>)[.. group]);

        var pairs = CupBracketPairSelection.EntryRoundOrAllPairs(stage);
        return pairs.Count(pair => CupBracketPairMaterialization.IsEligibleForMaterialization(
            stage,
            draws,
            pair,
            competitionStages,
            penaltiesByStage,
            new CupBracketPairMaterialization.ResolutionContext(competitionStages, summariesByStage, penaltiesByStage),
            competition));
    }

    private static HashSet<(EntryId First, EntryId Second)> CoveredPairs(
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matchSummaries) =>
    [
        .. matchSummaries
            .Where(row => row.StageId.Equals(stage.Id) && row.HomeEntryId is not null && row.AwayEntryId is not null)
            .Select(row => MaterializeMatches.CoverageKey(
                row.HomeEntryId!.Value,
                row.AwayEntryId!.Value,
                stage.MatchGenerationFormat))
    ];
}
