// -----------------------------------------------------------------------
// <copyright file="UnfillableCupMatches.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Finds the cup matches that can never be played: every missing side is fed by a confrontation or a qualification
/// path that can no longer name a team.
/// </summary>
/// <remarks>
/// A confrontation names no team when forfeits leave it without a winner, when it is level without a decider in a
/// completed stage, or when its own matches are cancelled or unfillable. A qualification path names no team when its
/// source stage is completed and withdrawals or its points condition leave it without one. Anything that cannot be
/// evaluated is not considered lost.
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
    /// <param name="competition">
    /// Owning competition. When <see langword="null" />, no place fed by qualification is considered lost.
    /// </param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    public static IReadOnlySet<MatchId> Find(
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        Competition? competition,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var search = new Search(stage, competitionStages, matchesByStage, competition, penaltiesByStage);
        return stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Where(search.IsUnfillable)
            .SelectMany(fixture => fixture.MatchIds)
            .ToHashSet();
    }

    /// <summary>
    /// True when a planned cup confrontation can never receive its teams, whether or not a match exists.
    /// </summary>
    public static bool PairCanNeverBePlayed(
        Stage stage,
        BracketPair pair,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        Competition? competition,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var search = new Search(stage, competitionStages, matchesByStage, competition, penaltiesByStage);
        return search.IsPairNeverPlayable(pair);
    }

    private static bool IsOpen(MatchSummaryRow match) =>
        match.Status is MatchStatus.Scheduled or MatchStatus.Postponed;

    private sealed class Search(
        Stage target,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        Competition? competition,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        private readonly HashSet<FixtureId> _visiting = [];
        private readonly HashSet<string> _visitingPairs = new(StringComparer.Ordinal);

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

        private static bool IsLeftWithoutWinner(
            Stage source,
            Fixture fixture,
            IReadOnlyList<MatchSummaryRow> legs)
        {
            // A level tie can still be corrected until its stage is completed.
            var decidedForGood = source.Status == StageStatus.Completed
                                 || legs.Any(leg => leg.Result?.Type is ResultType.Forfeit or ResultType.WalkOver);
            if (!decidedForGood
                || source.Rounds.FirstOrDefault(round1 => round1.Fixtures.Any(f => f.Id.Equals(fixture.Id)))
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

        public bool IsPairNeverPlayable(BracketPair pair)
        {
            if (!_visitingPairs.Add(pair.PairKey))
            {
                return false;
            }

            var fixture = target.FindFixtureByBracketPairKey(pair.PairKey);
            bool neverPlayable;
            if (fixture is not null && fixture.Attachments.Count > 0)
            {
                neverPlayable = IsUnfillable(fixture)
                                || (LegsOf(target, fixture) is { Count: > 0 } legs
                                    && legs.All(leg => leg.Status == MatchStatus.Cancelled));
            }
            else
            {
                neverPlayable = (SlotCannotReceiveTeam(pair.SlotAKey) && SlotCannotReceiveTeam(pair.SlotBKey))
                                || OccupiedAndOtherLost(pair.SlotAKey, pair.SlotBKey)
                                || OccupiedAndOtherLost(pair.SlotBKey, pair.SlotAKey);
            }

            _visitingPairs.Remove(pair.PairKey);
            return neverPlayable;
        }

        private bool OccupiedAndOtherLost(string occupiedKey, string otherKey) =>
            target.FindSlot(occupiedKey) is { EntryId: not null } && SlotCannotReceiveTeam(otherKey);

        private bool SlotCannotReceiveTeam(string slotKey)
        {
            if (target.FindSlot(slotKey) is { EntryId: not null })
            {
                return false;
            }

            return IsLost(slotKey);
        }

        private bool IsLost(string? slotKey)
        {
            if (slotKey is null || target.FindSlot(slotKey) is not { EntryId: null })
            {
                return false;
            }

            var paths = QualificationsInto(slotKey).ToArray();
            var confrontations = SourcesOf(slotKey).ToArray();
            return paths.Length + confrontations.Length > 0
                   && paths.All(source => NamesNoTeam(source.Stage, source.Path))
                   && confrontations.All(source => NamesNoTeam(source.Stage, source.PairKey));
        }

        private IEnumerable<(Stage Stage, QualificationPath Path)> QualificationsInto(string slotKey) =>
            competitionStages.SelectMany(stage => (stage.Regulation.QualificationRules?.Paths ?? [])
                .Where(path => path.Destination.StageId.Equals(target.Id)
                               && string.Equals(path.Destination.SlotKey, slotKey, StringComparison.Ordinal))
                .Select(path => (stage, path)));

        // Same tables as the qualification apply. A selection that is empty without any withdrawal is not evaluated.
        private bool NamesNoTeam(Stage source, QualificationPath path)
        {
            if (competition is null || source.Status != StageStatus.Completed)
            {
                return false;
            }

            try
            {
                var standings = PhaseStandings.From(
                    competition,
                    source,
                    matchesByStage.GetValueOrDefault(source.Id) ?? [],
                    penaltiesByStage);
                return standings.VacatedPathOrders().Contains(path.Order)
                       || PathOccupantSelector.SelectQualification(path, standings.Resolve(path)).Status
                       == PathOccupantSelectionStatus.Skipped;
            }
            catch (ApplicationFailureException)
            {
                return false;
            }
        }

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
                var pair = source.FindBracketPair(PairKey.Create(pairKey));
                if (pair is null)
                {
                    return false;
                }

                var sourceSearch = source.Id.Equals(target.Id)
                    ? this
                    : new Search(source, competitionStages, matchesByStage, competition, penaltiesByStage);
                return sourceSearch.IsPairNeverPlayable(pair);
            }

            var legs = LegsOf(source, fixture);
            if (legs.Count == 0)
            {
                var pair = source.FindBracketPair(PairKey.Create(pairKey));
                return pair is not null
                       && (source.Id.Equals(target.Id)
                           ? IsPairNeverPlayable(pair)
                           : new Search(source, competitionStages, matchesByStage, competition, penaltiesByStage)
                               .IsPairNeverPlayable(pair));
            }

            // Only the matches of the examined stage are cancelled with this one.
            return legs.All(leg => leg.Status == MatchStatus.Cancelled)
                   || (source.Id.Equals(target.Id) && IsUnfillable(fixture))
                   || IsLeftWithoutWinner(source, fixture, legs);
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
