// -----------------------------------------------------------------------
// <copyright file="StandingCalculator.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Standings;

/// <summary>
/// Pure standing calculation from participants, finished match snapshots, rules, match filter, and optional penalties and byes.
/// Head-to-head ranking uses the same <see cref="StandingVenueFilter"/> as global statistics.
/// Penalties and byes adjust global points only (not the head-to-head mini-table).
/// </summary>
public static class StandingCalculator
{
    /// <summary>
    /// Calculates an ordered standing view.
    /// </summary>
    /// <param name="participants">Entries included in the ranking universe (non-empty, unique).</param>
    /// <param name="matches">Finished match snapshots (may include non-participants; ignored for them).</param>
    /// <param name="rules">Standing rules (points + ordered criteria).</param>
    /// <param name="filter">Which side of each match counts for each entry.</param>
    /// <param name="penalties">
    /// Optional global point deductions. Applied after match points and before ranking.
    /// Host/Application must supply stage penalties here; they must not subtract points themselves.
    /// </param>
    /// <param name="byes">
    /// Optional Swiss byes, one item per bye. Each adds the points of a win and nothing else: no match played,
    /// win, or goal. A bye has no venue, so it counts only with <see cref="StandingVenueFilter.All"/>.
    /// </param>
    /// <returns>A calculated standing view.</returns>
    public static Standing Calculate(
        IReadOnlyList<EntryId> participants,
        IReadOnlyList<StandingMatch> matches,
        StandingRules rules,
        StandingVenueFilter filter = StandingVenueFilter.All,
        IReadOnlyList<StandingPenalty>? penalties = null,
        IReadOnlyList<EntryId>? byes = null)
    {
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(rules);

        if (participants.Count == 0)
        {
            throw new DomainException(
                "Standing requires at least one participant.",
                StandingErrorCodes.ParticipantsInvalid);
        }

        if (participants.Distinct().Count() != participants.Count)
        {
            throw new DomainException(
                "Standing participants must be unique.",
                StandingErrorCodes.ParticipantsInvalid);
        }

        if (!Enum.IsDefined(filter))
        {
            throw new DomainException(
                "Match filter is unknown.",
                StandingErrorCodes.StandingVenueFilterInvalid);
        }

        var participantSet = participants.ToHashSet();
        var stats = participants.ToDictionary(id => id, _ => new MutableStats());

        foreach (var match in matches)
        {
            ApplyMatch(stats, participantSet, match, filter, rules.Points);
        }

        ApplyByes(stats, participantSet, byes, filter, rules.Points);
        ApplyPenalties(stats, participantSet, penalties);

        var rows = participants
            .Select(id =>
            {
                var s = stats[id];
                return new RankableRow(id, s.Played, s.Wins, s.Draws, s.Losses, s.GoalsFor, s.GoalsAgainst, s.Points);
            })
            .ToList();

        var (ordered, completeTies) = Rank(
            rows,
            rules.RankingCriteria,
            matches,
            rules.Points,
            filter,
            rules.HeadToHeadMode);
        var result = new StandingRow[ordered.Count];
        for (var i = 0; i < ordered.Count; i++)
        {
            var row = ordered[i];
            result[i] = new StandingRow(
                row.EntryId,
                i + 1,
                row.Played,
                row.Wins,
                row.Draws,
                row.Losses,
                row.GoalsFor,
                row.GoalsAgainst,
                row.Points);
        }

        return new Standing(result, completeTies);
    }

    private static void ApplyByes(
        Dictionary<EntryId, MutableStats> stats,
        HashSet<EntryId> participants,
        IReadOnlyList<EntryId>? byes,
        StandingVenueFilter filter,
        PointsPolicy points)
    {
        if (byes is null || filter != StandingVenueFilter.All)
        {
            return;
        }

        foreach (var entryId in byes)
        {
            if (participants.Contains(entryId))
            {
                stats[entryId].AwardPoints(points.WinPoints);
            }
        }
    }

    private static void ApplyPenalties(
        Dictionary<EntryId, MutableStats> stats,
        HashSet<EntryId> participants,
        IReadOnlyList<StandingPenalty>? penalties)
    {
        if (penalties is null || penalties.Count == 0)
        {
            return;
        }

        foreach (var penalty in penalties)
        {
            if (!participants.Contains(penalty.EntryId))
            {
                continue;
            }

            stats[penalty.EntryId].DeductPoints(penalty.PointsDeducted);
        }
    }

    private static void ApplyMatch(
        Dictionary<EntryId, MutableStats> stats,
        HashSet<EntryId> participants,
        StandingMatch match,
        StandingVenueFilter filter,
        PointsPolicy points)
    {
        var homeIn = participants.Contains(match.HomeEntryId);
        var awayIn = participants.Contains(match.AwayEntryId);
        switch (homeIn)
        {
            case false when !awayIn:
                return;
            case true when CountsHome(filter):
                stats[match.HomeEntryId].RecordMatch(
                    match.HomeGoals,
                    match.AwayGoals,
                    points,
                    match.IsDoubleForfeit);
                break;
        }

        if (awayIn && CountsAway(filter))
        {
            stats[match.AwayEntryId].RecordMatch(
                match.AwayGoals,
                match.HomeGoals,
                points,
                match.IsDoubleForfeit);
        }
    }

    private static (List<RankableRow> Ordered, IReadOnlyList<IReadOnlyList<EntryId>> CompleteTies) Rank(
        List<RankableRow> rows,
        IReadOnlyList<RankingCriterion> criteria,
        IReadOnlyList<StandingMatch> matches,
        PointsPolicy points,
        StandingVenueFilter filter,
        HeadToHeadMode headToHeadMode)
    {
        var groups = new List<List<RankableRow>> { rows };
        foreach (var criterion in criteria)
        {
            var nextGroups = new List<List<RankableRow>>();
            foreach (var group in groups)
            {
                if (group.Count <= 1)
                {
                    nextGroups.Add(group);
                    continue;
                }

                nextGroups.AddRange(
                    criterion == RankingCriterion.HeadToHead
                        ? PartitionByHeadToHead(group, matches, points, filter, headToHeadMode)
                        : PartitionByGlobalCriterion(group, criterion));
            }

            groups = nextGroups;
        }

        var ordered = new List<RankableRow>(rows.Count);
        var completeTies = new List<IReadOnlyList<EntryId>>();
        foreach (var group in groups)
        {
            if (group.Count <= 1)
            {
                ordered.AddRange(group);
                continue;
            }

            completeTies.Add([.. group.Select(row => row.EntryId)]);
            ordered.AddRange(group.OrderBy(r => r.EntryId.Value));
        }

        return (ordered, completeTies);
    }

    private static List<List<RankableRow>> PartitionByGlobalCriterion(
        List<RankableRow> group,
        RankingCriterion criterion)
    {
        var ordered = group
            .OrderByDescending(r => GlobalKey(r, criterion))
            .ThenBy(r => r.EntryId.Value)
            .ToList();

        return PartitionEqual(ordered, r => GlobalKey(r, criterion));
    }

    private static int GlobalKey(RankableRow row, RankingCriterion criterion) =>
        criterion switch
        {
            RankingCriterion.Points => row.Points,
            RankingCriterion.GoalDifference => row.GoalDifference,
            RankingCriterion.GoalsFor => row.GoalsFor,
            RankingCriterion.GoalsAgainst => -row.GoalsAgainst,
            RankingCriterion.Wins => row.Wins,

            // Head-to-head is partitioned separately; it must not reach GlobalKey.
            RankingCriterion.HeadToHead => throw new InvalidOperationException(
                "Head-to-head ranking must use PartitionByHeadToHead, not GlobalKey."),
            _ => throw new ArgumentOutOfRangeException(nameof(criterion), criterion, null)
        };

    private static List<List<RankableRow>> PartitionByHeadToHead(
        List<RankableRow> group,
        IReadOnlyList<StandingMatch> matches,
        PointsPolicy points,
        StandingVenueFilter filter,
        HeadToHeadMode headToHeadMode)
    {
        if (headToHeadMode == HeadToHeadMode.Recursive && !AllPairsPlayed(group, matches, filter))
        {
            return [group];
        }

        var partitions = PartitionByMiniTable(group, matches, points, filter);
        if (headToHeadMode != HeadToHeadMode.Recursive || partitions.Count <= 1)
        {
            return partitions;
        }

        var recursed = new List<List<RankableRow>>();
        foreach (var partition in partitions)
        {
            if (partition.Count <= 1)
            {
                recursed.Add(partition);
                continue;
            }

            recursed.AddRange(PartitionByHeadToHead(partition, matches, points, filter, headToHeadMode));
        }

        return recursed;
    }

    private static List<List<RankableRow>> PartitionByMiniTable(
        List<RankableRow> group,
        IReadOnlyList<StandingMatch> matches,
        PointsPolicy points,
        StandingVenueFilter filter)
    {
        var tiedIds = group.Select(r => r.EntryId).ToHashSet();
        var miniStats = group.ToDictionary(r => r.EntryId, _ => new MutableStats());

        foreach (var match in matches)
        {
            if (!tiedIds.Contains(match.HomeEntryId) || !tiedIds.Contains(match.AwayEntryId))
            {
                continue;
            }

            // Same StandingVenueFilter as global stats: H2H is an internal ranking step on filtered matches.
            ApplyMatch(miniStats, tiedIds, match, filter, points);
        }

        var ordered = group
            .OrderByDescending(r => miniStats[r.EntryId].Points)
            .ThenByDescending(r => miniStats[r.EntryId].GoalsFor - miniStats[r.EntryId].GoalsAgainst)
            .ThenByDescending(r => miniStats[r.EntryId].GoalsFor)
            .ThenBy(r => r.EntryId.Value)
            .ToList();

        return PartitionEqual(
            ordered,
            r =>
            {
                var s = miniStats[r.EntryId];
                return (s.Points, s.GoalsFor - s.GoalsAgainst, s.GoalsFor);
            });
    }

    private static bool AllPairsPlayed(
        List<RankableRow> group,
        IReadOnlyList<StandingMatch> matches,
        StandingVenueFilter filter)
    {
        var tiedIds = group.Select(r => r.EntryId).ToHashSet();
        var played = new HashSet<(Guid Left, Guid Right)>();

        foreach (var match in matches)
        {
            if (!tiedIds.Contains(match.HomeEntryId) || !tiedIds.Contains(match.AwayEntryId))
            {
                continue;
            }

            if (!MatchCountsTowardMiniTable(match, tiedIds, filter))
            {
                continue;
            }

            played.Add(OrderedPair(match.HomeEntryId, match.AwayEntryId));
        }

        for (var i = 0; i < group.Count; i++)
        {
            for (var j = i + 1; j < group.Count; j++)
            {
                if (!played.Contains(OrderedPair(group[i].EntryId, group[j].EntryId)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool MatchCountsTowardMiniTable(
        StandingMatch match,
        HashSet<EntryId> tiedIds,
        StandingVenueFilter filter) =>
        (tiedIds.Contains(match.HomeEntryId) && CountsHome(filter))
        || (tiedIds.Contains(match.AwayEntryId) && CountsAway(filter));

    private static bool CountsHome(StandingVenueFilter filter) =>
        filter is StandingVenueFilter.All or StandingVenueFilter.Home;

    private static bool CountsAway(StandingVenueFilter filter) =>
        filter is StandingVenueFilter.All or StandingVenueFilter.Away;

    private static (Guid Left, Guid Right) OrderedPair(EntryId left, EntryId right) =>
        left.Value.CompareTo(right.Value) <= 0
            ? (left.Value, right.Value)
            : (right.Value, left.Value);

    private static List<List<RankableRow>> PartitionEqual<TKey>(
        List<RankableRow> ordered,
        Func<RankableRow, TKey> keySelector)
        where TKey : notnull
    {
        var result = new List<List<RankableRow>>();
        List<RankableRow>? current = null;
        TKey? currentKey = default;
        var hasKey = false;

        foreach (var row in ordered)
        {
            var key = keySelector(row);
            if (!hasKey || !EqualityComparer<TKey>.Default.Equals(currentKey, key))
            {
                current = [];
                result.Add(current);
                currentKey = key;
                hasKey = true;
            }

            current!.Add(row);
        }

        return result;
    }

    private sealed class MutableStats
    {
        public int Played { get; private set; }

        public int Wins { get; private set; }

        public int Draws { get; private set; }

        public int Losses { get; private set; }

        public int GoalsFor { get; private set; }

        public int GoalsAgainst { get; private set; }

        public int Points { get; private set; }

        public void RecordMatch(int goalsFor, int goalsAgainst, PointsPolicy points, bool isDoubleForfeit)
        {
            Played++;
            GoalsFor += goalsFor;
            GoalsAgainst += goalsAgainst;

            if (isDoubleForfeit)
            {
                Losses++;
                return;
            }

            if (goalsFor > goalsAgainst)
            {
                Wins++;
                Points += points.WinPoints;
            }
            else if (goalsFor == goalsAgainst)
            {
                Draws++;
                Points += points.DrawPoints;
            }
            else
            {
                Losses++;
                Points += points.LossPoints;
            }
        }

        public void AwardPoints(int pointsAwarded) => Points += pointsAwarded;

        public void DeductPoints(int pointsDeducted) => Points -= pointsDeducted;
    }

    private sealed record RankableRow(
        EntryId EntryId,
        int Played,
        int Wins,
        int Draws,
        int Losses,
        int GoalsFor,
        int GoalsAgainst,
        int Points)
    {
        public int GoalDifference => GoalsFor - GoalsAgainst;
    }
}
