// -----------------------------------------------------------------------
// <copyright file="QualificationApplyReadiness.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Shared apply-qualification readiness consulted by Overview, Structure, and the apply command.
/// A source is incomplete while a match is still open, or while a planned match is not created yet.
/// </summary>
internal static class QualificationApplyReadiness
{
    /// <summary>
    /// Whether <paramref name="source"/> still has an open match or a planned match that is not created.
    /// </summary>
    internal static bool HasIncompleteMatches(
        Competition competition,
        Stage source,
        IReadOnlyList<MatchAttentionSlice> matches)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(matches);

        if (matches.Any(match => match.Status is not (MatchStatus.Finished or MatchStatus.Cancelled)))
        {
            return true;
        }

        return HasMissingPlannedMatches(competition, source, matches);
    }

    /// <summary>
    /// Whether <paramref name="source"/> still has an open match or a planned match that is not created.
    /// </summary>
    internal static bool HasIncompleteMatches(
        Competition competition,
        Stage source,
        IReadOnlyList<Match> matches)
    {
        ArgumentNullException.ThrowIfNull(matches);
        return HasIncompleteMatches(
            competition,
            source,
            [.. matches.Select(MatchAttentionSlice.FromMatch)]);
    }

    /// <summary>
    /// Kept for callers that only inspect already loaded matches. Prefer
    /// <see cref="HasIncompleteMatches(Competition, Stage, IReadOnlyList{MatchAttentionSlice})"/>.
    /// </summary>
    internal static bool HasOpenCountingMatch(
        Stage source,
        IReadOnlyList<MatchAttentionSlice> matches)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(matches);
        return matches.Any(match => match.Status is not (MatchStatus.Finished or MatchStatus.Cancelled));
    }

    private static bool HasMissingPlannedMatches(
        Competition competition,
        Stage source,
        IReadOnlyList<MatchAttentionSlice> matches)
    {
        var format = StructureSkeleton.InferFormat(source);
        return format switch
        {
            StructureFormatKind.Championship => CountMissingRoundRobinPairs(
                source,
                ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, source),
                matches) > 0,
            StructureFormatKind.Groups => source.Groups.Any(group =>
                group.EntryIds.Count >= 2
                && CountMissingRoundRobinPairs(source, [.. group.EntryIds], matches) > 0),
            StructureFormatKind.Swiss => HasMissingSwissRounds(competition, source),
            _ => false
        };
    }

    private static bool HasMissingSwissRounds(Competition competition, Stage source)
    {
        var roster = ChampionshipSwissPhasePlaces.ResolveOccupyingRoster(competition, source);
        var plannedRounds = source.SwissSettings?.RoundCount ?? 0;
        if (roster.Count < 2 || plannedRounds <= 0)
        {
            return false;
        }

        if (source.Matchdays.Count < plannedRounds)
        {
            return true;
        }

        var pairsPerRound = roster.Count / 2;
        return source.Matchdays.Any(matchday =>
            matchday.Fixtures.Sum(fixture => fixture.Attachments.Count) < pairsPerRound);
    }

    private static int CountMissingRoundRobinPairs(
        Stage stage,
        IReadOnlyList<EntryId> entries,
        IReadOnlyList<MatchAttentionSlice> matches)
    {
        if (entries.Count < 2)
        {
            return 0;
        }

        var expected = MaterializeMatches.BuildRoundRobinRounds(entries, stage.MatchGenerationFormat)
            .SelectMany(round => round)
            .GroupBy(pair => UnorderedPair(pair.Home, pair.Away))
            .ToDictionary(group => group.Key, group => group.Count());
        var actual = matches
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

    private static (Guid Left, Guid Right) UnorderedPair(EntryId first, EntryId second) =>
        first.Value.CompareTo(second.Value) <= 0
            ? (first.Value, second.Value)
            : (second.Value, first.Value);
}
