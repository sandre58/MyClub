// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessDetector.Caches.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

public static partial class ResolutionFreshnessDetector
{
    private static Round? ResolveCupOutcomeRound(Stage source, BracketPair? pair, Fixture fixture)
    {
        if (pair is null)
        {
            return source.Rounds.FirstOrDefault(candidate =>
                candidate.Fixtures.Any(item => item.Id.Equals(fixture.Id)));
        }

        {
            var byTreeRound = source.Rounds.FirstOrDefault(candidate =>
                candidate.CupTreeRoundNumber == pair.RoundNumber);
            if (byTreeRound is not null)
            {
                return byTreeRound;
            }
        }

        return source.Rounds.FirstOrDefault(candidate =>
            candidate.Fixtures.Any(item => item.Id.Equals(fixture.Id)));
    }

    /// <summary>
    /// A standing read for one qualification path.
    /// <see cref="ConfigurationInvalid"/> is set when the cache swallowed a configuration exception.
    /// </summary>
    private readonly record struct StandingRead(Standing? Standing)
    {
        public static StandingRead Invalid => new(null);

        public IReadOnlyList<Guid> ConsultedEntries { get; init; } = [];

        public bool ConfigurationInvalid => Standing is null;
    }

    /// <summary>
    /// Standings built during this evaluation only. Discarded when the call returns.
    /// Not a cache from one Structure read to the next.
    /// </summary>
    private sealed class StandingCache(
        Competition competition,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> summaries,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        private readonly Dictionary<Guid, PhaseStandings?> _built = [];

        public StandingRead Resolve(Stage source, QualificationPath path)
        {
            try
            {
                var standings = Built(source);
                return standings is null
                    ? StandingRead.Invalid
                    : new StandingRead(standings.Resolve(path))
                    {
                        ConsultedEntries = [.. standings.ConsultedEntries(path).Select(entryId => entryId.Value)]
                    };
            }
            catch (Exception ex) when (ex is DomainException or ApplicationFailureException)
            {
                return StandingRead.Invalid;
            }
        }

        private PhaseStandings? Built(Stage source)
        {
            if (_built.TryGetValue(source.Id.Value, out var cached))
            {
                return cached;
            }

            try
            {
                var rows = summaries.TryGetValue(source.Id, out var found) ? found : [];
                return _built[source.Id.Value] = PhaseStandings.From(competition, source, rows, penaltiesByStage);
            }
            catch (Exception ex) when (ex is DomainException or ApplicationFailureException)
            {
                return _built[source.Id.Value] = null;
            }
        }
    }

    /// <summary>
    /// Fixture outcomes built during this evaluation only. Discarded when the call returns.
    /// Not a cache from one Structure read to the next.
    /// </summary>
    private sealed class OutcomeCache(
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> summaries,
        IReadOnlyDictionary<Guid, string> entryNames)
    {
        private readonly Dictionary<(Guid StageId, PairKey PairKey), OutcomeRead> _outcomes = [];

        private static FixtureLegSnapshot? GuidanceLeg(FixtureConfrontationSnapshot snapshot, DomainException exception)
        {
            if (snapshot.Legs.Count == 0)
            {
                return null;
            }

            var legs = snapshot.Legs.OrderBy(leg => leg.LegIndex).ToArray();
            return exception.Code == StageErrorCodes.FixtureOutcomeNotFinished
                ? legs.FirstOrDefault(leg => leg.Status != MatchStatus.Finished) ?? legs[0]
                : legs[^1];
        }

        public OutcomeRead Resolve(Stage source, ProgressionPath path) =>
            ResolvePair(source, path.SourcePairKey);

        public OutcomeRead ResolvePair(Stage source, PairKey sourcePairKey)
        {
            var key = (source.Id.Value, PairKey.Create(sourcePairKey).Value);
            if (_outcomes.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var read = ReadPair(source, key.Item2);
            _outcomes[key] = read;
            return read;
        }

        private OutcomeRead ReadPair(Stage source, PairKey sourcePairKey)
        {
            var fixture = source.FindFixtureByBracketPairKey(sourcePairKey);
            if (fixture is null)
            {
                return OutcomeRead.Failed(
                    StructureResolutionIndeterminacyCause.SourceAbsente,
                    absence: ResolutionSourceAbsence.PathGone);
            }

            var pair = source.FindBracketPair(sourcePairKey);
            var round = ResolveCupOutcomeRound(source, pair, fixture);
            if (round is null)
            {
                return OutcomeRead.Failed(
                    StructureResolutionIndeterminacyCause.SourceAbsente,
                    absence: ResolutionSourceAbsence.PathGone);
            }

            FixtureConfrontationSnapshot snapshot;
            try
            {
                var rows = summaries.TryGetValue(source.Id, out var found) ? found : [];
                snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, rows);
            }
            catch (Exception ex) when (ex is DomainException or ApplicationFailureException)
            {
                return OutcomeRead.Failed(Classify(ex));
            }

            var format = Stage.ResolveEffectiveTieFormat(round, source.Regulation);
            if (snapshot.Legs.Count != format.NumberOfLegs)
            {
                var missing = snapshot.Legs.OrderBy(leg => leg.LegIndex).FirstOrDefault();
                return OutcomeRead.Failed(
                    StructureResolutionIndeterminacyCause.MatchNonJoue,
                    missing?.MatchId.Value,
                    MatchLabel(missing));
            }

            try
            {
                var outcome = FixtureOutcomeResolver.Resolve(format, snapshot);
                return OutcomeRead.Resolved(outcome);
            }
            catch (DomainException ex)
            {
                var leg = GuidanceLeg(snapshot, ex);
                return OutcomeRead.Failed(Classify(ex), leg?.MatchId.Value, MatchLabel(leg));
            }
        }

        private string? MatchLabel(FixtureLegSnapshot? leg) =>
            leg?.HomeEntryId is not { } home || leg.AwayEntryId is not { } away
                ? null
                : !entryNames.TryGetValue(home.Value, out var homeName)
                  || !entryNames.TryGetValue(away.Value, out var awayName)
                    ? null
                    : $"{homeName} – {awayName}";
    }

    private readonly record struct OutcomeRead(
        FixtureOutcome? Outcome,
        StructureResolutionIndeterminacyCause? Failure,
        Guid? MatchId,
        string? MatchLabel,
        ResolutionSourceAbsence? Absence = null)
    {
        public static OutcomeRead Resolved(FixtureOutcome outcome) => new(outcome, null, null, null);

        public static OutcomeRead Failed(
            StructureResolutionIndeterminacyCause cause,
            Guid? matchId = null,
            string? matchLabel = null,
            ResolutionSourceAbsence? absence = null) =>
            new(null, cause, matchId, matchLabel, absence);
    }
}
