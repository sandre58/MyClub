// -----------------------------------------------------------------------
// <copyright file="MaterializeMatches.cs" company="Stéphane ANDRE">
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
/// Application use case: materialize Fixtures and Matches for Championship / Groups.
/// Cup uses <see cref="MaterializeCupFromOccupiedSlots"/> exclusively (BracketPair → Fixture).
/// </summary>
/// <remarks>
/// Orchestrates Domain primitives only (AddMatchday / AddFixture / Match.Create / AttachMatch).
/// Idempotent when expected pairs are already attached. Single round-robin coverage ignores
/// home and away; double round-robin keeps directed legs distinct.
/// Championship / Groups read <see cref="Stage.MatchGenerationFormat"/> (Single or Double Round-Robin + PairMirror).
/// </remarks>
public static class MaterializeMatches
{
    /// <summary>
    /// Materializes matches for the inferred format of the primary stage.
    /// </summary>
    /// <param name="competition">Owning competition (entries).</param>
    /// <param name="stage">Primary stage.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="existingMatches">Matches already loaded for the stage (idempotence).</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">Competition stages.</param>
    /// <returns>Created matches and attached identities.</returns>
    public static MaterializeMatchesResult Execute(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Match> existingMatches,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(existingMatches);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (!stage.CompetitionId.Equals(competition.Id))
        {
            throw new ApplicationFailureException(
                $"Stage '{stage.Id}' does not belong to competition '{competition.Id}'.",
                ApplicationErrorCodes.StageNotInCompetition);
        }

        EnsureMutable(competition, stage);
        StructureDrawConsumptionGate.EnsureNoObsoleteDrawsOnStage(stage, draws);

        var format = StructureSkeleton.InferFormat(stage)
                     ?? throw new ApplicationFailureException(
                         "Stage has no recognised V1 structure for materialization.",
                         ApplicationErrorCodes.MaterializationFailure);

        return format switch
        {
            StructureFormatKind.Championship => MaterializeChampionship(
                competition,
                stage,
                competitionStages,
                existingMatches,
                clock),
            StructureFormatKind.Groups => MaterializeGroups(competition, stage, existingMatches, clock),
            StructureFormatKind.Cup => throw new ApplicationFailureException(
                "Cup stages use MaterializeCupFromOccupiedSlots (BracketPair → Fixture) — MaterializeMatches is not applicable.",
                ApplicationErrorCodes.MaterializationFailure),

            // Unbound Cup fixtures (no BracketPairKey) are not deleted here.
            StructureFormatKind.Swiss => throw new ApplicationFailureException(
                "Swiss stages use GenerateNextRound — MaterializeMatches is not applicable.",
                ApplicationErrorCodes.MaterializationFailure),
            _ => throw new ApplicationFailureException(
                $"Materialization does not support format '{format}'.",
                ApplicationErrorCodes.MaterializationFailure)
        };
    }

    /// <summary>
    /// Count of determined pairs not yet attached on <paramref name="stage" />.
    /// Single round-robin treats a pair as covered whichever side each team is on.
    /// Zero when Championship/Groups cannot run <see cref="Execute"/> yet (or Cup/Swiss).
    /// </summary>
    public static int CountUncoveredDeterminedPairs(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(existingMatches);
        ArgumentNullException.ThrowIfNull(competitionStages);
        return CountUncoveredDeterminedPairs(
            competition,
            stage,
            StageStartReadinessGuard.ToSummaryRows(existingMatches),
            competitionStages);
    }

    /// <summary>
    /// Count of determined Home/Away pairs not yet attached — projected match rows only.
    /// </summary>
    public static int CountUncoveredDeterminedPairs(
        Competition competition,
        Stage stage,
        IReadOnlyList<MatchSummaryRow> existingMatches,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(existingMatches);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (!stage.CompetitionId.Equals(competition.Id))
        {
            return 0;
        }

        var format = StructureSkeleton.InferFormat(stage);
        var existingByPair = IndexExistingCoverageKeys(stage, existingMatches);
        return format switch
        {
            StructureFormatKind.Championship => CountUncoveredChampionship(
                competition,
                stage,
                competitionStages,
                existingByPair),
            StructureFormatKind.Groups => CountUncoveredGroups(stage, existingByPair),
            StructureFormatKind.Cup or StructureFormatKind.Swiss or null => 0,
            _ => 0
        };
    }

    private static int CountUncoveredChampionship(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        HashSet<(EntryId First, EntryId Second)> existingByPair)
    {
        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            return 0;
        }

        var entries = ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, stage);
        return entries.Count < 2
            ? 0
            : CountMissingPairs(
                BuildRoundRobinRounds(entries, stage.MatchGenerationFormat),
                existingByPair,
                stage.MatchGenerationFormat);
    }

    private static int CountUncoveredGroups(
        Stage stage,
        HashSet<(EntryId First, EntryId Second)> existingByPair) =>
        stage.Groups.Count == 0 || stage.Groups.Any(group => group.EntryIds.Count < 2)
            ? 0
            : stage.Groups.Sum(group =>
                CountMissingPairs(
                    BuildRoundRobinRounds([.. group.EntryIds], stage.MatchGenerationFormat),
                    existingByPair,
                    stage.MatchGenerationFormat));

    private static int CountMissingPairs(
        IReadOnlyList<IReadOnlyList<(EntryId Home, EntryId Away)>> rounds,
        HashSet<(EntryId First, EntryId Second)> existingByPair,
        MatchGenerationFormat format)
    {
        var missing = 0;
        foreach (var round in rounds)
        {
            foreach (var (home, away) in round)
            {
                if (!existingByPair.Contains(CoverageKey(home, away, format)))
                {
                    missing++;
                }
            }
        }

        return missing;
    }

    private static HashSet<(EntryId First, EntryId Second)> IndexExistingCoverageKeys(
        Stage stage,
        IReadOnlyList<MatchSummaryRow> existingMatches)
    {
        var keys = new HashSet<(EntryId First, EntryId Second)>();
        foreach (var match in existingMatches)
        {
            if (stage.HasMatch(match.Id)
                && match is { HomeEntryId: { } home, AwayEntryId: { } away })
            {
                keys.Add(CoverageKey(home, away, stage.MatchGenerationFormat));
            }
        }

        return keys;
    }

    private static MaterializeMatchesResult MaterializeChampionship(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> existingMatches,
        IClock clock)
    {
        ParallelRootChampionshipGuard.EnsureAllowed(competitionStages);

        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            throw new ApplicationFailureException(
                "Championship materialization requires a complete phase composition.",
                ApplicationErrorCodes.MaterializationFailure);
        }

        var entries = ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, stage);
        if (entries.Count < 2)
        {
            throw new ApplicationFailureException(
                "Championship materialization requires at least two composition entries.",
                ApplicationErrorCodes.MaterializationFailure);
        }

        var rounds = BuildRoundRobinRounds(entries, stage.MatchGenerationFormat);
        return MaterializeRoundsOnMatchdays(competition, stage, existingMatches, rounds, clock);
    }

    private static MaterializeMatchesResult MaterializeGroups(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IClock clock)
    {
        if (stage.Groups.Count == 0)
        {
            throw new ApplicationFailureException(
                "Groups materialization requires groups on the stage.",
                ApplicationErrorCodes.MaterializationFailure);
        }

        var existing = IndexExistingCoverage(stage, existingMatches);

        var maxRounds = 0;
        var perGroupRounds = new List<IReadOnlyList<IReadOnlyList<(EntryId Home, EntryId Away)>>>();
        foreach (var group in stage.Groups)
        {
            if (group.EntryIds.Count != group.Capacity)
            {
                throw new ApplicationFailureException(
                    $"Group '{group.Name}' needs exactly {group.Capacity} assigned entries before materialization.",
                    ApplicationErrorCodes.MaterializationFailure);
            }

            var rounds = BuildRoundRobinRounds([.. group.EntryIds], stage.MatchGenerationFormat);
            perGroupRounds.Add(rounds);
            maxRounds = Math.Max(maxRounds, rounds.Count);
        }

        var expectedTotal = perGroupRounds.Sum(rounds => rounds.Sum(round => round.Count));
        var alreadyPresent = perGroupRounds
            .SelectMany(rounds => rounds.SelectMany(round => round))
            .Count(pair => existing.Keys.Contains(CoverageKey(pair.Home, pair.Away, stage.MatchGenerationFormat)));
        if (alreadyPresent == expectedTotal)
        {
            return new MaterializeMatchesResult(
                [],
                [.. existingMatches.Select(match => match.Id)],
                true);
        }

        EnsureMatchdays(stage, maxRounds, clock);
        var matchdaysByIndex = stage.Matchdays.OrderBy(matchday => matchday.Number).ToList();

        var created = new List<Match>();
        foreach (var rounds in perGroupRounds)
        {
            for (var roundIndex = 0; roundIndex < rounds.Count; roundIndex++)
            {
                var matchday = matchdaysByIndex[roundIndex];
                foreach (var (home, away) in rounds[roundIndex])
                {
                    var key = CoverageKey(home, away, stage.MatchGenerationFormat);
                    if (existing.Keys.Contains(key))
                    {
                        continue;
                    }

                    var fixture = stage.AddFixture(matchday.Id, clock);
                    var match = Match.Create(competition.Id, stage.Id, home, away, clock);
                    stage.AttachMatch(fixture.Id, match.Id, 1, clock);
                    created.Add(match);
                    existing.Keys.Add(key);
                    existing.Matches.Add(match);
                }
            }
        }

        return new MaterializeMatchesResult(
            created,
            [.. existing.Matches.Select(match => match.Id)],
            false);
    }

    private static MaterializeMatchesResult MaterializeRoundsOnMatchdays(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<IReadOnlyList<(EntryId Home, EntryId Away)>> rounds,
        IClock clock)
    {
        var existing = IndexExistingCoverage(stage, existingMatches);

        var expectedPairs = rounds.SelectMany(round => round).ToList();
        var missing = expectedPairs
            .Where(pair => !existing.Keys.Contains(CoverageKey(pair.Home, pair.Away, stage.MatchGenerationFormat)))
            .ToList();

        if (missing.Count == 0)
        {
            return new MaterializeMatchesResult(
                [],
                [.. existingMatches.Select(match => match.Id)],
                true);
        }

        EnsureMatchdays(stage, rounds.Count, clock);
        var matchdaysByIndex = stage.Matchdays.OrderBy(matchday => matchday.Number).ToList();

        var created = new List<Match>();
        for (var roundIndex = 0; roundIndex < rounds.Count; roundIndex++)
        {
            var matchday = matchdaysByIndex[roundIndex];
            foreach (var (home, away) in rounds[roundIndex])
            {
                var key = CoverageKey(home, away, stage.MatchGenerationFormat);
                if (existing.Keys.Contains(key))
                {
                    continue;
                }

                var fixture = stage.AddFixture(matchday.Id, clock);
                var match = Match.Create(competition.Id, stage.Id, home, away, clock);
                stage.AttachMatch(fixture.Id, match.Id, 1, clock);
                created.Add(match);
                existing.Keys.Add(key);
                existing.Matches.Add(match);
            }
        }

        var attached = existing.Matches.Select(match => match.Id).ToArray();
        return new MaterializeMatchesResult(created, attached, false);
    }

    /// <summary>
    /// Builds packed matchday rounds for Championship / Groups according to <paramref name="format" />.
    /// </summary>
    /// <remarks>
    /// DoubleRoundRobin = first-leg circle packing + PairMirror (swap Home/Away), without H/A streak optimization.
    /// Single round-robin and the first leg of double round-robin orient the fixed team's pair by round parity.
    /// Home/away balance holds for a fresh generation; existing matches keep their sides.
    /// Contract is invariants B1–B6; circle method is the packing implementation used here.
    /// </remarks>
    public static IReadOnlyList<IReadOnlyList<(EntryId Home, EntryId Away)>> BuildRoundRobinRounds(
        IReadOnlyList<EntryId> entries,
        MatchGenerationFormat format)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (!Enum.IsDefined(format))
        {
            throw new ApplicationFailureException(
                $"Unknown match generation format '{format}'.",
                ApplicationErrorCodes.MaterializationFailure);
        }

        var phase1 = CircleMethodRounds(entries);
        if (format == MatchGenerationFormat.SingleRoundRobin)
        {
            return phase1;
        }

        var mirrored = phase1
            .Select(round =>
            {
                IReadOnlyList<(EntryId Home, EntryId Away)> mirroredRound =
                    [.. round.Select(pair => (pair.Away, pair.Home))];
                return mirroredRound;
            })
            .ToArray();
        return [.. phase1, .. mirrored];
    }

    /// <summary>
    /// Circle method: packs entries into rounds so each team plays at most once per round.
    /// The fixed team is at home on even rounds and away on odd rounds; other pairs keep
    /// home = working[i], away = working[n-1-i].
    /// </summary>
    internal static IReadOnlyList<IReadOnlyList<(EntryId Home, EntryId Away)>> CircleMethodRounds(
        IReadOnlyList<EntryId> entries)
    {
        var ordered = entries.Distinct().OrderBy(id => id.Value).ToList();
        if (ordered.Count < 2)
        {
            return [];
        }

        var working = ordered.ToList();
        var bye = EntryId.New();
        var hasBye = working.Count % 2 != 0;
        if (hasBye)
        {
            working.Add(bye);
        }

        var n = working.Count;
        var rounds = new List<IReadOnlyList<(EntryId, EntryId)>>();
        for (var round = 0; round < n - 1; round++)
        {
            var roundPairs = new List<(EntryId, EntryId)>();
            for (var i = 0; i < n / 2; i++)
            {
                var a = working[i];
                var b = working[n - 1 - i];
                if (hasBye && (a.Equals(bye) || b.Equals(bye)))
                {
                    continue;
                }

                roundPairs.Add(OrientCirclePair(a, b, i, round));
            }

            rounds.Add(roundPairs);

            // Rotate all but first.
            var last = working[^1];
            for (var i = working.Count - 1; i > 1; i--)
            {
                working[i] = working[i - 1];
            }

            working[1] = last;
        }

        return rounds;
    }

    /// <summary>
    /// Overload for callers that still pass combinatorial pairs (extracts entries).
    /// </summary>
    internal static IReadOnlyList<IReadOnlyList<(EntryId Home, EntryId Away)>> CircleMethodRounds(
        IReadOnlyList<(EntryId Home, EntryId Away)> allPairs) =>
        CircleMethodRounds(
            [.. allPairs.SelectMany(pair => new[] { pair.Home, pair.Away }).Distinct()]);

    private static ExistingCoverage IndexExistingCoverage(
        Stage stage,
        IReadOnlyList<Match> existingMatches)
    {
        var coverage = new ExistingCoverage();
        foreach (var match in existingMatches)
        {
            if (!stage.HasMatch(match.Id) || match.HomeEntryId is not { } home || match.AwayEntryId is not { } away)
            {
                continue;
            }

            coverage.Keys.Add(CoverageKey(home, away, stage.MatchGenerationFormat));
            coverage.Matches.Add(match);
        }

        return coverage;
    }

    private static void EnsureMatchdays(Stage stage, int requiredCount, IClock clock)
    {
        var nextNumber = stage.Matchdays.Count == 0
            ? 1
            : stage.Matchdays.Max(matchday => matchday.Number) + 1;
        while (stage.Matchdays.Count < requiredCount)
        {
            stage.AddMatchday(nextNumber++, clock);
        }
    }

    /// <summary>
    /// Coverage identity of a confrontation for the given generation format.
    /// </summary>
    internal static (EntryId First, EntryId Second) CoverageKey(
        EntryId home,
        EntryId away,
        MatchGenerationFormat format) =>
        format == MatchGenerationFormat.SingleRoundRobin
            ? CanonicalOrdered(home, away)
            : (home, away);

    private static (EntryId Home, EntryId Away) OrientCirclePair(
        EntryId first,
        EntryId second,
        int pairIndex,
        int round)
    {
        if (pairIndex == 0)
        {
            return round % 2 == 0 ? (first, second) : (second, first);
        }

        return (first, second);
    }

    private static (EntryId First, EntryId Second) CanonicalOrdered(EntryId a, EntryId b) =>
        a.Value.CompareTo(b.Value) <= 0 ? (a, b) : (b, a);

    private sealed class ExistingCoverage
    {
        public HashSet<(EntryId First, EntryId Second)> Keys { get; } = [];

        public List<Match> Matches { get; } = [];
    }

    private static void EnsureMutable(Competition competition, Stage stage)
    {
        StageMaterializeGuard.EnsureCompetitionCanProduce(competition);
        StageMaterializeGuard.EnsureStageReadyForMaterialize(stage);
    }
}
