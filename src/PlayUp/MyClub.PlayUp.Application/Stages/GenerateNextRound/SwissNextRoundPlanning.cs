// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPlanning.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Pure Swiss next-round planning: evaluation, pairing calculation, and preview fingerprint.
/// </summary>
public static class SwissNextRoundPlanning
{
    /// <summary>
    /// Evaluates readiness for the next Swiss round on <paramref name="stage"/>.
    /// </summary>
    public static SwissGenerateNextRoundEvaluation Evaluate(
        Competition competition,
        Stage stage,
        IReadOnlyList<MatchSummaryRow> existingMatches,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(existingMatches);
        var generated = stage.Matchdays.Count;
        var nextRound = generated == 0 ? 1 : stage.Matchdays.Max(matchday => matchday.Number) + 1;
        return EvaluateCore(
            competition,
            stage,
            competitionStages,
            previous => IsPreviousRoundFinished(stage, previous, existingMatches),
            participants => BuildPairingForNextRound(
                competition,
                stage,
                existingMatches,
                participants,
                competitionStages,
                nextRound),
            extraRoundOneBlockers: () => CollectRoundOneDrawBlockers(competition, stage, competitionStages, nextRound));
    }

    /// <summary>
    /// Evaluates readiness for the next Swiss round on <paramref name="stage"/>.
    /// </summary>
    public static SwissGenerateNextRoundEvaluation Evaluate(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(existingMatches);
        var generated = stage.Matchdays.Count;
        var nextRound = generated == 0 ? 1 : stage.Matchdays.Max(matchday => matchday.Number) + 1;
        return EvaluateCore(
            competition,
            stage,
            competitionStages,
            previous => IsPreviousRoundFinished(stage, previous, existingMatches),
            participants => BuildPairingForNextRound(
                competition,
                stage,
                existingMatches,
                participants,
                competitionStages,
                nextRound),
            extraRoundOneBlockers: () => CollectRoundOneDrawBlockers(competition, stage, competitionStages, nextRound));
    }

    private static SwissGenerateNextRoundEvaluation EvaluateCore(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        Func<int, bool> isPreviousRoundFinished,
        Func<IReadOnlyList<EntryId>, SwissPairingResult> buildPairing,
        Func<IReadOnlyList<string>>? extraRoundOneBlockers = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (!stage.IsSwiss || stage.SwissSettings is null)
        {
            return new SwissGenerateNextRoundEvaluation(
                false,
                [],
                NextRoundIndex: 0,
                GeneratedRoundCount: 0,
                PlannedRoundCount: 0);
        }

        var settings = stage.SwissSettings;
        var planned = settings.RoundCount;
        var generated = stage.Matchdays.Count;
        var nextRound = generated == 0 ? 1 : stage.Matchdays.Max(matchday => matchday.Number) + 1;

        var codes = new List<string>();
        var participants = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);

        if (participants.Count < 2)
        {
            codes.Add(SwissGenerateNextRoundBlockers.InsufficientParticipants);
        }

        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            codes.Add(SwissGenerateNextRoundBlockers.PhaseRosterIncomplete);
        }

        if (SwissRoundOperationLifecycle.TryGetGenerateBlocker(competition, stage, nextRound) is { } lifecycleBlocker)
        {
            codes.Add(lifecycleBlocker);
        }

        if (extraRoundOneBlockers is not null)
        {
            codes.AddRange(extraRoundOneBlockers());
        }

        if (generated >= planned)
        {
            codes.Add(SwissGenerateNextRoundBlockers.RoundsComplete);
        }
        else if (nextRound > 1 && stage.Status is StageStatus.Running)
        {
            var previous = nextRound - 1;
            if (!isPreviousRoundFinished(previous))
            {
                codes.Add(SwissGenerateNextRoundBlockers.AwaitingRoundResults);
            }
        }

        if (codes.Count == 0)
        {
            var pairing = buildPairing(participants);
            if (pairing.IsNoSolution)
            {
                codes.Add(SwissGenerateNextRoundBlockers.NoLegalPairing);
            }
        }

        return new SwissGenerateNextRoundEvaluation(
            codes.Count == 0,
            codes,
            nextRound,
            generated,
            planned);
    }

    /// <summary>
    /// Builds pairing and standings from the same calculation after structural preconditions hold.
    /// </summary>
    public static SwissNextRoundPlan BuildPlan(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<EntryId> participants)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(existingMatches);
        ArgumentNullException.ThrowIfNull(participants);

        return TryBuildPlan(competition, stage, existingMatches, participants);
    }

    /// <summary>
    /// Builds the pairing plan after structural preconditions hold.
    /// </summary>
    public static SwissPairingResult BuildPairing(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<EntryId> participants) =>
        BuildPlan(competition, stage, existingMatches, participants).Pairing;

    /// <summary>
    /// Builds pairing for the next round index, using the published draw for round 1 when required.
    /// </summary>
    public static SwissPairingResult BuildPairingForNextRound(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<EntryId> participants,
        IReadOnlyList<Stage> competitionStages,
        int nextRound)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        var fromDraw = TryBuildRoundOnePairingFromPublishedDraw(
            competition,
            stage,
            competitionStages,
            nextRound);
        if (fromDraw is not null)
        {
            return fromDraw;
        }

        return BuildPairing(competition, stage, existingMatches, participants);
    }

    /// <summary>
    /// Builds pairing for the next round index from summary matches.
    /// </summary>
    public static SwissPairingResult BuildPairingForNextRound(
        Competition competition,
        Stage stage,
        IReadOnlyList<MatchSummaryRow> existingMatches,
        IReadOnlyList<EntryId> participants,
        IReadOnlyList<Stage> competitionStages,
        int nextRound)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        var fromDraw = TryBuildRoundOnePairingFromPublishedDraw(
            competition,
            stage,
            competitionStages,
            nextRound);
        if (fromDraw is not null)
        {
            return fromDraw;
        }

        return TryBuildPlan(competition, stage, existingMatches, participants).Pairing;
    }

    private static IReadOnlyList<string> CollectRoundOneDrawBlockers(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        int nextRound)
    {
        if (nextRound != 1 || !SwissRoundOneDrawSupport.RequiresPublishedDrawForNewRoundOne(stage))
        {
            return [];
        }

        var draw = SwissRoundOneDrawSupport.TryGetPublishedSwissDraw(stage);
        if (draw is null)
        {
            return [ApplicationErrorCodes.SwissRoundOneDrawRequired];
        }

        if (!SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(draw, competition, stage, competitionStages))
        {
            return [ApplicationErrorCodes.DrawObsoleteForConsumption];
        }

        return [];
    }

    private static SwissPairingResult? TryBuildRoundOnePairingFromPublishedDraw(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        int nextRound)
    {
        if (nextRound != 1 || !SwissRoundOneDrawSupport.RequiresPublishedDrawForNewRoundOne(stage))
        {
            return null;
        }

        var draw = SwissRoundOneDrawSupport.TryGetPublishedSwissDraw(stage);
        if (draw is null
            || !SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(draw, competition, stage, competitionStages))
        {
            return SwissPairingResult.NoSolution();
        }

        return SwissRoundOneDrawSupport.BuildRoundOnePairingFromDraw(draw);
    }

    /// <summary>
    /// Computes a deterministic fingerprint from round index and pairing content.
    /// </summary>
    public static string ComputeFingerprint(int roundIndex, SwissPairingResult pairing)
    {
        ArgumentNullException.ThrowIfNull(pairing);
        if (pairing.IsNoSolution)
        {
            throw new ArgumentException("Cannot fingerprint a no-solution pairing.", nameof(pairing));
        }

        var builder = new StringBuilder();
        builder.Append(roundIndex.ToString(CultureInfo.InvariantCulture));
        builder.Append('\n');
        foreach (var pair in pairing.Pairings)
        {
            builder.Append(pair.HomeEntryId.Value.ToString("D", CultureInfo.InvariantCulture));
            builder.Append(':');
            builder.Append(pair.AwayEntryId.Value.ToString("D", CultureInfo.InvariantCulture));
            builder.Append('\n');
        }

        if (pairing.ByeEntryId is { } bye)
        {
            builder.Append("bye:");
            builder.Append(bye.Value.ToString("D", CultureInfo.InvariantCulture));
            builder.Append('\n');
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash);
    }

    internal static bool IsSwissRoundFullyFinished(
        Stage stage,
        int roundIndex,
        IReadOnlyList<Match> existingMatches)
    {
        var matchday = stage.Matchdays.FirstOrDefault(candidate => candidate.Number == roundIndex);
        if (matchday is null)
        {
            return false;
        }

        var attached = IndexAttachedMatches(stage, existingMatches);
        foreach (var fixture in matchday.Fixtures)
        {
            if (fixture.Attachments.Count == 0)
            {
                return false;
            }

            foreach (var matchId in fixture.MatchIds)
            {
                if (!attached.TryGetValue(matchId, out var match) || match.Status != MatchStatus.Finished)
                {
                    return false;
                }
            }
        }

        return true;
    }

    internal static bool IsSwissRoundFullyFinished(
        Stage stage,
        int roundIndex,
        IReadOnlyDictionary<MatchId, MatchSummaryRow> matchesById)
    {
        var matchday = stage.Matchdays.FirstOrDefault(candidate => candidate.Number == roundIndex);
        if (matchday is null)
        {
            return false;
        }

        foreach (var fixture in matchday.Fixtures)
        {
            if (fixture.Attachments.Count == 0)
            {
                return false;
            }

            foreach (var matchId in fixture.MatchIds)
            {
                if (!matchesById.TryGetValue(matchId, out var match) || match.Status != MatchStatus.Finished)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsPreviousRoundFinished(
        Stage stage,
        int previousRound,
        IReadOnlyList<Match> existingMatches) =>
        IsSwissRoundFullyFinished(stage, previousRound, existingMatches);

    private static bool IsPreviousRoundFinished(
        Stage stage,
        int previousRound,
        IReadOnlyList<MatchSummaryRow> existingMatches)
    {
        var attached = IndexAttachedSummaryRows(stage, existingMatches);
        return IsSwissRoundFullyFinished(stage, previousRound, attached);
    }

    private static SwissNextRoundPlan TryBuildPlan(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<EntryId> participants)
    {
        var attached = IndexAttachedMatches(stage, existingMatches);
        var standingRules = stage.Regulation.StandingRules
            ?? throw new ApplicationFailureException(
                "Standing rules are required to generate a Swiss round.",
                StandingErrorCodes.RulesRequired);
        var standing = CalculateStanding.Execute(
            participants,
            attached.Values,
            standingRules,
            penalties: CalculateStanding.ToStandingPenalties(stage.Penalties));

        var swissStandings = standing.Rows
            .Select(row => new SwissParticipantStanding(row.EntryId, row.Points, row.Position))
            .ToArray();

        var hasFinishedMatches = attached.Values.Any(match => match.Status == MatchStatus.Finished);

        var playedPairs = CollectPlayedPairs(attached);
        var byeCounts = participants.ToDictionary(id => id, stage.CountSwissByes);
        var homeCounts = CollectHomeCounts(attached);

        var pairing = SwissPairingEngine.BuildPairings(
            new SwissPairingRequest(swissStandings, playedPairs, byeCounts, homeCounts));

        return new SwissNextRoundPlan(pairing, swissStandings, hasFinishedMatches);
    }

    private static SwissNextRoundPlan TryBuildPlan(
        Competition competition,
        Stage stage,
        IReadOnlyList<MatchSummaryRow> existingMatches,
        IReadOnlyList<EntryId> participants)
    {
        var attached = IndexAttachedSummaryRows(stage, existingMatches);
        var standingRules = stage.Regulation.StandingRules
            ?? throw new ApplicationFailureException(
                "Standing rules are required to generate a Swiss round.",
                StandingErrorCodes.RulesRequired);
        var standing = CalculateStanding.Execute(
            participants,
            attached.Values,
            standingRules,
            penalties: CalculateStanding.ToStandingPenalties(stage.Penalties));

        var swissStandings = standing.Rows
            .Select(row => new SwissParticipantStanding(row.EntryId, row.Points, row.Position))
            .ToArray();

        var hasFinishedMatches = attached.Values.Any(match => match.Status == MatchStatus.Finished);

        var playedPairs = CollectPlayedPairs(attached);
        var byeCounts = participants.ToDictionary(id => id, stage.CountSwissByes);
        var homeCounts = CollectHomeCounts(attached);

        var pairing = SwissPairingEngine.BuildPairings(
            new SwissPairingRequest(swissStandings, playedPairs, byeCounts, homeCounts));

        return new SwissNextRoundPlan(pairing, swissStandings, hasFinishedMatches);
    }

    private static Dictionary<MatchId, Match> IndexAttachedMatches(
        Stage stage,
        IReadOnlyList<Match> existingMatches)
    {
        var attachedIds = stage.Matchdays
            .SelectMany(matchday => matchday.Fixtures)
            .SelectMany(fixture => fixture.MatchIds)
            .ToHashSet();

        return existingMatches
            .Where(match => attachedIds.Contains(match.Id))
            .ToDictionary(match => match.Id);
    }

    private static Dictionary<MatchId, MatchSummaryRow> IndexAttachedSummaryRows(
        Stage stage,
        IReadOnlyList<MatchSummaryRow> existingMatches)
    {
        var attachedIds = stage.Matchdays
            .SelectMany(matchday => matchday.Fixtures)
            .SelectMany(fixture => fixture.MatchIds)
            .ToHashSet();

        return existingMatches
            .Where(match => attachedIds.Contains(match.Id))
            .ToDictionary(match => match.Id);
    }

    private static List<(EntryId First, EntryId Second)> CollectPlayedPairs(
        IReadOnlyDictionary<MatchId, Match> attached) =>
    [
        .. attached.Values
            .Where(match => match.HomeEntryId is not null && match.AwayEntryId is not null)
            .Select(match => (match.HomeEntryId!.Value, match.AwayEntryId!.Value))
    ];

    private static List<(EntryId First, EntryId Second)> CollectPlayedPairs(
        IReadOnlyDictionary<MatchId, MatchSummaryRow> attached) =>
    [
        .. attached.Values
            .Where(match => match.HomeEntryId is not null && match.AwayEntryId is not null)
            .Select(match => (match.HomeEntryId!.Value, match.AwayEntryId!.Value))
    ];

    private static Dictionary<EntryId, int> CollectHomeCounts(IReadOnlyDictionary<MatchId, Match> attached)
    {
        var counts = new Dictionary<EntryId, int>();
        foreach (var match in attached.Values)
        {
            if (match.HomeEntryId is not { } home)
            {
                continue;
            }

            counts[home] = counts.GetValueOrDefault(home) + 1;
        }

        return counts;
    }

    private static Dictionary<EntryId, int> CollectHomeCounts(IReadOnlyDictionary<MatchId, MatchSummaryRow> attached)
    {
        var counts = new Dictionary<EntryId, int>();
        foreach (var match in attached.Values)
        {
            if (match.HomeEntryId is not { } home)
            {
                continue;
            }

            counts[home] = counts.GetValueOrDefault(home) + 1;
        }

        return counts;
    }
}
