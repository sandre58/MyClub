// -----------------------------------------------------------------------
// <copyright file="PlannedMatchCompletion.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Shared sporting-completion verdict: every planned confrontation exists and is closed,
/// unless it can never receive its teams.
/// </summary>
internal static class PlannedMatchCompletion
{
    /// <summary>
    /// Machine reason when a planned confrontation is missing or can still be played.
    /// </summary>
    public const string ReasonMissingPlannedMatches = "MissingPlannedMatches";

    /// <summary>
    /// Evaluates whether <paramref name="stage" /> is sportively finished.
    /// </summary>
    public static PlannedMatchCompletionResult Evaluate(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(matchesByStage);
        ArgumentNullException.ThrowIfNull(penaltiesByStage);

        var stageMatches = matchesByStage.GetValueOrDefault(stage.Id) ?? [];
        var openMatches = stageMatches.Count(match =>
            match.Status is not (MatchStatus.Finished or MatchStatus.Cancelled));
        var format = StructureSkeleton.InferFormat(stage);
        var missing = format switch
        {
            StructureFormatKind.Championship => CountMissingChampionship(
                competition,
                stage,
                competitionStages,
                stageMatches),
            StructureFormatKind.Groups => CountMissingGroups(stage, stageMatches),
            StructureFormatKind.Cup => CountMissingCup(
                competition,
                stage,
                competitionStages,
                matchesByStage,
                penaltiesByStage),
            StructureFormatKind.Swiss => CountMissingSwiss(competition, stage, competitionStages),
            _ => 0
        };

        var blockingOpen = CountBlockingOpenMatches(
            stage,
            competitionStages,
            matchesByStage,
            competition,
            penaltiesByStage,
            stageMatches);
        return new PlannedMatchCompletionResult(
            missing == 0 && blockingOpen == 0,
            missing,
            openMatches,
            blockingOpen);
    }

    /// <summary>
    /// True when the cup final that decides the competition winner is still level without a decider.
    /// </summary>
    public static bool HasUndecidedCompetitionFinal(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage)
    {
        if (competition.StageIds.Count == 0)
        {
            return false;
        }

        var lastStageId = competition.StageIds[^1];
        var stage = stages.FirstOrDefault(candidate => candidate.Id.Equals(lastStageId));
        if (stage is null || StructureSkeleton.InferFormat(stage) != StructureFormatKind.Cup)
        {
            return false;
        }

        var final = stage.BracketPairs
            .Where(pair => !pair.IsThirdPlace)
            .MaxBy(pair => pair.RoundNumber);
        if (final is null)
        {
            return false;
        }

        var fixture = stage.FindFixtureByBracketPairKey(final.PairKey);
        if (fixture is null || fixture.Attachments.Count == 0)
        {
            return false;
        }

        var matches = matchesByStage.GetValueOrDefault(stage.Id) ?? [];
        var legs = matches.Where(row => fixture.MatchIds.Contains(row.Id)).ToList();
        if (legs.Count != fixture.Attachments.Count
            || legs.Any(leg => leg.Status != MatchStatus.Finished)
            || legs.Any(leg => leg.Result?.Type is ResultType.Forfeit or ResultType.WalkOver))
        {
            return false;
        }

        var round = stage.FindRoundForConfrontationKey(PairKey.Create(final.PairKey));
        if (round is null)
        {
            return false;
        }

        try
        {
            _ = FixtureOutcomeResolver.Resolve(
                Stage.ResolveEffectiveTieFormat(round, stage.Regulation),
                FixtureConfrontationSnapshotAssembler.Assemble(fixture, legs));
            return false;
        }
        catch (DomainException exception) when (exception.Code == StageErrorCodes.FixtureOutcomeUndecided)
        {
            return true;
        }
        catch (DomainException)
        {
            return false;
        }
    }

    private static int CountMissingChampionship(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<MatchSummaryRow> stageMatches)
    {
        var roster = ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, stage);
        if (roster.Count < 2)
        {
            return 0;
        }

        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            return Math.Max(1, CountMissingRoundRobinPairs(stage, roster, stageMatches));
        }

        return CountMissingRoundRobinPairs(stage, roster, stageMatches);
    }

    private static int CountMissingGroups(Stage stage, IReadOnlyList<MatchSummaryRow> stageMatches)
    {
        var occupying = stage.Groups.Sum(group => group.EntryIds.Count);
        if (occupying < 2)
        {
            return 0;
        }

        if (stage.Groups.Any(group => group.EntryIds.Count != group.Capacity))
        {
            var known = stage.Groups
                .Where(group => group.EntryIds.Count >= 2)
                .Sum(group => CountMissingRoundRobinPairs(stage, [.. group.EntryIds], stageMatches));
            return Math.Max(1, known);
        }

        return stage.Groups.Sum(group =>
            CountMissingRoundRobinPairs(stage, [.. group.EntryIds], stageMatches));
    }

    private static int CountMissingRoundRobinPairs(
        Stage stage,
        IReadOnlyList<EntryId> entries,
        IReadOnlyList<MatchSummaryRow> stageMatches)
    {
        if (entries.Count < 2)
        {
            return 0;
        }

        var expected = MaterializeMatches.BuildRoundRobinRounds(entries, stage.MatchGenerationFormat)
            .SelectMany(round => round)
            .GroupBy(pair => UnorderedPair(pair.Home, pair.Away))
            .ToDictionary(group => group.Key, group => group.Count());
        var actual = stageMatches
            .Where(match => match.HomeEntryId is not null && match.AwayEntryId is not null)
            .GroupBy(match => UnorderedPair(match.HomeEntryId!.Value, match.AwayEntryId!.Value))
            .ToDictionary(group => group.Key, group => group.Count());

        var missing = 0;
        foreach (var (pair, count) in expected)
        {
            actual.TryGetValue(pair, out var present);
            if (present < count)
            {
                missing += count - present;
            }
        }

        return missing;
    }

    private static int CountMissingCup(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var missing = 0;
        foreach (var pair in stage.BracketPairs)
        {
            var expectedLegs = CupBracketPairMaterialization.ExpectedLegs(stage, pair);
            var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
            var attached = fixture?.Attachments.Count ?? 0;
            if (attached >= expectedLegs)
            {
                continue;
            }

            if (UnfillableCupMatches.PairCanNeverBePlayed(
                    stage,
                    pair,
                    competitionStages,
                    matchesByStage,
                    competition,
                    penaltiesByStage))
            {
                continue;
            }

            missing += expectedLegs - attached;
        }

        return missing;
    }

    private static int CountMissingSwiss(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        var roster = ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, stage);
        if (roster.Count < 2)
        {
            return 0;
        }

        var plannedRounds = stage.SwissSettings?.RoundCount ?? 0;
        if (plannedRounds <= 0)
        {
            return 0;
        }

        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            return Math.Max(1, plannedRounds - stage.Matchdays.Count);
        }

        var pairsPerRound = roster.Count / 2;
        var generatedRounds = stage.Matchdays.Count;
        var missingRounds = Math.Max(0, plannedRounds - generatedRounds);
        var missing = missingRounds * pairsPerRound;
        foreach (var matchday in stage.Matchdays)
        {
            var attached = matchday.Fixtures.Sum(fixture => fixture.Attachments.Count);
            if (attached < pairsPerRound)
            {
                missing += pairsPerRound - attached;
            }
        }

        return missing;
    }

    private static int CountBlockingOpenMatches(
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        Competition competition,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        IReadOnlyList<MatchSummaryRow> stageMatches)
    {
        var open = stageMatches
            .Where(match => match.Status is not (MatchStatus.Finished or MatchStatus.Cancelled))
            .ToArray();
        if (open.Length == 0)
        {
            return 0;
        }

        var unfillable = UnfillableCupMatches.Find(
            stage,
            competitionStages,
            matchesByStage,
            competition,
            penaltiesByStage);
        return open.Count(match => !unfillable.Contains(match.Id));
    }

    private static (Guid Left, Guid Right) UnorderedPair(EntryId first, EntryId second) =>
        first.Value.CompareTo(second.Value) <= 0
            ? (first.Value, second.Value)
            : (second.Value, first.Value);
}

/// <summary>
/// Sporting-completion verdict for one stage.
/// </summary>
/// <param name="IsSportivelyFinished">True when nothing playable remains.</param>
/// <param name="MissingPlannedMatchCount">Playable planned matches that do not exist yet.</param>
/// <param name="OpenMatchCount">Existing matches that are not finished or cancelled.</param>
/// <param name="BlockingOpenMatchCount">Open matches that can still be played.</param>
internal sealed record PlannedMatchCompletionResult(
    bool IsSportivelyFinished,
    int MissingPlannedMatchCount,
    int OpenMatchCount,
    int BlockingOpenMatchCount);
