// -----------------------------------------------------------------------
// <copyright file="UnfillableCupMatches.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Finds the cup matches that can never be played: every missing side is fed by a confrontation that can no longer
/// name a team.
/// </summary>
/// <remarks>
/// A confrontation names no team when forfeits leave it without a winner, or when its own matches are cancelled or
/// unfillable. A place fed by qualification is never considered lost.
/// </remarks>
internal static class UnfillableCupMatches
{
    /// <summary>
    /// Returns whether an open match still misses a participant, so that <see cref="Find"/> may return something.
    /// </summary>
    public static bool HasCandidate(IEnumerable<MatchSummaryRow> matches) =>
        matches.Any(match => IsOpen(match) && (match.HomeEntryId is null || match.AwayEntryId is null));

    /// <summary>
    /// Returns the unfillable matches of <paramref name="stage" />.
    /// </summary>
    /// <param name="stage">Stage whose matches are examined.</param>
    /// <param name="competitionStages">Stages that may feed the places of <paramref name="stage" />.</param>
    /// <param name="matchesByStage">Matches of <paramref name="stage" /> and of its source stages.</param>
    public static IReadOnlySet<MatchId> Find(
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage)
    {
        var search = new Search(stage, competitionStages, matchesByStage);
        return stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Where(search.IsUnfillable)
            .SelectMany(fixture => fixture.MatchIds)
            .ToHashSet();
    }

    private static bool IsOpen(MatchSummaryRow match) =>
        match.Status is MatchStatus.Scheduled or MatchStatus.Postponed;

    private sealed class Search(
        Stage target,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage)
    {
        private readonly HashSet<FixtureId> _visiting = [];

        // Leg 1 keeps SlotA as home. Leg 2 mirrors home and away.
        private static List<string?> MissingPlaces(Fixture fixture, IReadOnlyList<MatchSummaryRow> legs)
        {
            var places = new List<string?>();
            foreach (var attachment in fixture.Attachments)
            {
                var leg = legs.First(match => match.Id.Equals(attachment.MatchId));
                var mirrored = attachment.LegIndex == 2;
                if (leg.HomeEntryId is null)
                {
                    places.Add(mirrored ? fixture.SlotBKey : fixture.SlotAKey);
                }

                if (leg.AwayEntryId is null)
                {
                    places.Add(mirrored ? fixture.SlotAKey : fixture.SlotBKey);
                }
            }

            return [.. places.Distinct(StringComparer.Ordinal)];
        }

        private static bool IsLeftWithoutWinnerByForfeits(
            Stage source,
            Fixture fixture,
            IReadOnlyList<MatchSummaryRow> legs)
        {
            if (!legs.Any(leg => leg.Result?.Type is ResultType.Forfeit or ResultType.WalkOver)
                || source.Rounds.FirstOrDefault(round => round.Fixtures.Any(f => f.Id.Equals(fixture.Id)))
                    is not { } round)
            {
                return false;
            }

            try
            {
                _ = FixtureOutcomeResolver.Resolve(
                    Stage.ResolveEffectiveTieFormat(round, source.Regulation),
                    FixtureConfrontationSnapshotAssembler.Assemble(fixture, legs));
                return false;
            }
            catch (DomainException exception) when (exception.Code == StageErrorCodes.FixtureOutcomeUndecided)
            {
                return true;
            }
            catch (DomainException exception) when (exception.Code is StageErrorCodes.FixtureOutcomeNotFinished
                                                        or StageErrorCodes.FixtureOutcomeInvalid)
            {
                return false;
            }
        }

        public bool IsUnfillable(Fixture fixture)
        {
            var legs = LegsOf(target, fixture);
            if (legs.Count == 0 || !legs.All(IsOpen) || !_visiting.Add(fixture.Id))
            {
                return false;
            }

            var missingPlaces = MissingPlaces(fixture, legs);
            var unfillable = missingPlaces.Count > 0 && missingPlaces.All(IsLost);
            _visiting.Remove(fixture.Id);
            return unfillable;
        }

        private bool IsLost(string? slotKey)
        {
            if (slotKey is null || target.FindSlot(slotKey) is not { EntryId: null } || IsFedByQualification(slotKey))
            {
                return false;
            }

            var sources = SourcesOf(slotKey).ToArray();
            return sources.Length > 0 && sources.All(source => NamesNoTeam(source.Stage, source.PairKey));
        }

        private bool IsFedByQualification(string slotKey) =>
            competitionStages.Any(stage => stage.Regulation.QualificationRules?.Paths.Any(path =>
                path.Destination.StageId.Equals(target.Id)
                && string.Equals(path.Destination.SlotKey, slotKey, StringComparison.Ordinal)) == true);

        private IEnumerable<(Stage Stage, string PairKey)> SourcesOf(string slotKey)
        {
            foreach (var pair in target.BracketPairs)
            {
                if (pair.SlotAFeed is { } feedA && string.Equals(pair.SlotAKey, slotKey, StringComparison.Ordinal))
                {
                    yield return (target, feedA.SourcePairKey);
                }

                if (pair.SlotBFeed is { } feedB && string.Equals(pair.SlotBKey, slotKey, StringComparison.Ordinal))
                {
                    yield return (target, feedB.SourcePairKey);
                }
            }

            foreach (var stage in competitionStages)
            {
                foreach (var path in stage.Regulation.ProgressionRules?.Paths ?? [])
                {
                    if (path.Destination.StageId.Equals(target.Id)
                        && string.Equals(path.Destination.SlotKey, slotKey, StringComparison.Ordinal))
                    {
                        yield return (stage, path.SourcePairKey);
                    }
                }
            }
        }

        private bool NamesNoTeam(Stage source, string pairKey)
        {
            if (source.FindFixtureByBracketPairKey(PairKey.Create(pairKey)) is not { } fixture)
            {
                return false;
            }

            var legs = LegsOf(source, fixture);
            if (legs.Count == 0)
            {
                return false;
            }

            // Only the matches of the examined stage are cancelled with this one.
            return legs.All(leg => leg.Status == MatchStatus.Cancelled)
                   || (source.Id.Equals(target.Id) && IsUnfillable(fixture))
                   || IsLeftWithoutWinnerByForfeits(source, fixture, legs);
        }

        // Empty when a leg is not supplied: an unknown confrontation is never treated as lost.
        private List<MatchSummaryRow> LegsOf(Stage stage, Fixture fixture)
        {
            var rows = matchesByStage.GetValueOrDefault(stage.Id) ?? [];
            var legs = rows.Where(row => fixture.MatchIds.Contains(row.Id)).ToList();
            return legs.Count == fixture.Attachments.Count ? legs : [];
        }
    }
}
