// -----------------------------------------------------------------------
// <copyright file="GenerateNextRound.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: generate the next Swiss round (pairings + Matchday materialization).
/// </summary>
/// <remarks>
/// Allowed while Stage is Running without globally unlocking structure
/// (<see cref="StageCapabilities.CanProduceMatches"/>). Competition may be Running.
/// Round 1 is refused: create it from the phase cases.
/// </remarks>
public static class GenerateNextRound
{
    /// <summary>
    /// Builds pairings from current standings/history and materializes one Matchday.
    /// </summary>
    /// <param name="competition">Owning competition (active entries).</param>
    /// <param name="stage">Swiss stage.</param>
    /// <param name="existingMatches">Matches already loaded for the stage.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">Competition competitionStages.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <param name="previewFingerprint">Optional preview fingerprint; when stale, nothing is written.</param>
    /// <returns>Created matches and round metadata.</returns>
    public static GenerateNextRoundResult Execute(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        string? previewFingerprint = null)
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

        if (!stage.IsSwiss)
        {
            throw new ApplicationFailureException(
                "GenerateNextRound requires a Swiss stage (SwissSettings).",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }

        var nextRound = stage.Matchdays.Count == 0
            ? 1
            : stage.Matchdays.Max(matchday => matchday.Number) + 1;

        if (nextRound == 1)
        {
            throw new ApplicationFailureException(
                "Place the teams in the phase cases, then create round 1 matches (POST /stages/{id}/matches/materialize-from-slots).",
                ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        }

        EnsureSwissOperationAllowed(competition, stage, nextRound);

        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            throw new ApplicationFailureException(
                "Swiss GenerateNextRound requires a complete phase composition.",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }

        if (nextRound >= 2)
        {
            SwissRoundOneRoster.EnsureLaterRoundDefense(competition, stage, competitionStages);
        }

        var participants = nextRound >= 2
            ? SwissRoundOneRoster.ResolveActiveCaseRoster(competition, stage, competitionStages)
            : ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);
        if (participants.Count < 2)
        {
            throw new ApplicationFailureException(
                "Swiss GenerateNextRound requires at least two active composition entries.",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }

        var settings = stage.SwissSettings!;
        if (nextRound > settings.RoundCount)
        {
            throw new ApplicationFailureException(
                $"Swiss stage already has all {settings.RoundCount} rounds.",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }

        var existingRound = stage.Matchdays.FirstOrDefault(matchday => matchday.Number == nextRound);
        var pairingPreview = SwissNextRoundPlanning.BuildPairing(
            competition,
            stage,
            existingMatches,
            participants,
            penaltiesByStage);

        if (nextRound > 1)
        {
            EnsurePreviousRoundFinished(stage, nextRound - 1, existingMatches);
        }

        if (pairingPreview.IsNoSolution)
        {
            throw new ApplicationFailureException(
                $"No complete legal Swiss pairing for round {nextRound}.",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }

        if (previewFingerprint is not null)
        {
            EnsureConfirmMatchesPreviewReadiness(
                competition,
                stage,
                existingMatches,
                competitionStages,
                penaltiesByStage);

            var expected = SwissNextRoundPlanning.ComputeFingerprint(nextRound, pairingPreview);
            if (TryReturnAlreadyCompleteRound(
                    stage,
                    existingRound,
                    participants,
                    existingMatches,
                    previewFingerprint,
                    expected,
                    pairingPreview))
            {
                return BuildAlreadyCompleteResult(stage, existingRound!, participants.Count, existingMatches);
            }

            if (!string.Equals(previewFingerprint, expected, StringComparison.Ordinal))
            {
                throw new ApplicationFailureException(
                    "Swiss round preview is stale; reload the preview before creating the round.",
                    ApplicationErrorCodes.SwissRoundPreviewStale);
            }
        }
        else if (existingRound is not null)
        {
            return TryReturnAlreadyCompleteRoundWithoutFingerprint(stage, existingRound, participants, existingMatches)
                ? BuildAlreadyCompleteResult(stage, existingRound, participants.Count, existingMatches)
                : throw new ApplicationFailureException(
                    "Swiss round already generated; reload the preview before retrying.",
                    ApplicationErrorCodes.SwissRoundAlreadyGenerated);
        }

        if (existingRound is not null)
        {
            return BuildAlreadyCompleteResult(stage, existingRound, participants.Count, existingMatches);
        }

        var nextNumber = stage.Matchdays.Count == 0
            ? 1
            : stage.Matchdays.Max(matchday => matchday.Number) + 1;
        var matchday = stage.AddMatchday(nextNumber, clock);
        var created = new List<Match>(pairingPreview.Pairings.Count);
        foreach (var pair in pairingPreview.Pairings)
        {
            var fixture = stage.AddFixture(matchday.Id, clock);
            var match = Match.Create(
                competition.Id,
                stage.Id,
                pair.HomeEntryId,
                pair.AwayEntryId,
                clock);
            stage.AttachMatch(fixture.Id, match.Id, 1, clock);
            created.Add(match);
        }

        if (pairingPreview.ByeEntryId is { } bye)
        {
            stage.RecordSwissBye(matchday.Number, bye);
        }

        return new GenerateNextRoundResult(matchday.Number, created, pairingPreview.ByeEntryId, false);
    }

    private static void EnsureConfirmMatchesPreviewReadiness(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var evaluation = SwissNextRoundPlanning.Evaluate(
            competition,
            stage,
            existingMatches,
            competitionStages,
            penaltiesByStage);
        if (evaluation.Ready)
        {
            return;
        }

        if (evaluation.BlockerCodes.Contains(SwissGenerateNextRoundBlockers.RoundOneRequiresCaseMaterialization))
        {
            throw new ApplicationFailureException(
                "Place the teams in the phase cases, then create round 1 matches (POST /stages/{id}/matches/materialize-from-slots).",
                ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        }

        throw new ApplicationFailureException(
            $"Swiss round generation blocked ({string.Join(", ", evaluation.BlockerCodes)}).",
            ApplicationErrorCodes.SwissRoundGenerationFailure);
    }

    private static void EnsureSwissOperationAllowed(Competition competition, Stage stage, int nextRound)
    {
        if (SwissRoundOperationLifecycle.TryGetGenerateBlocker(competition, stage, nextRound) is { } blocker)
        {
            throw new ApplicationFailureException(
                $"Swiss round generation blocked ({blocker}).",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }
    }

    private static bool TryReturnAlreadyCompleteRound(
        Stage stage,
        Matchday? existingRound,
        IReadOnlyList<EntryId> participants,
        IReadOnlyList<Match> existingMatches,
        string previewFingerprint,
        string expectedFingerprint,
        SwissPairingResult pairingPreview) =>
        existingRound is not null && !pairingPreview.IsNoSolution
            && string.Equals(previewFingerprint, expectedFingerprint, StringComparison.Ordinal)
              && IsRoundComplete(stage, existingRound, participants.Count, existingMatches);

    private static bool TryReturnAlreadyCompleteRoundWithoutFingerprint(
        Stage stage,
        Matchday existingRound,
        IReadOnlyList<EntryId> participants,
        IReadOnlyList<Match> existingMatches) =>
        IsRoundComplete(stage, existingRound, participants.Count, existingMatches);

    private static GenerateNextRoundResult BuildAlreadyCompleteResult(
        Stage stage,
        Matchday matchday,
        int participantCount,
        IReadOnlyList<Match> existingMatches)
    {
        if (!IsRoundComplete(stage, matchday, participantCount, existingMatches))
        {
            throw new ApplicationFailureException(
                $"Swiss round {matchday.Number} exists but is incomplete; cannot regenerate.",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }

        EntryId? byeEntryId = stage.SwissByeHistory.FirstOrDefault(swissBye => swissBye.RoundIndex == matchday.Number) is { } bye
            ? bye.EntryId
            : null;
        return new GenerateNextRoundResult(matchday.Number, [], byeEntryId, true);
    }

    private static bool IsRoundComplete(
        Stage stage,
        Matchday matchday,
        int participantCount,
        IReadOnlyList<Match> existingMatches)
    {
        var expectedPairs = participantCount / 2;
        var expectsBye = participantCount % 2 == 1;
        var attached = IndexAttachedMatches(stage, existingMatches);
        var completeFixtures = matchday.Fixtures.Count(fixture => fixture.Attachments.Count >= 1);
        var byeRecorded = stage.SwissByeHistory.Any(bye => bye.RoundIndex == matchday.Number);

        return completeFixtures == expectedPairs
               && matchday.Fixtures.Count == expectedPairs
               && expectsBye == byeRecorded
               && matchday.Fixtures.All(fixture => fixture.MatchIds.All(attached.ContainsKey));
    }

    private static void EnsurePreviousRoundFinished(
        Stage stage,
        int previousRound,
        IReadOnlyList<Match> existingMatches)
    {
        if (SwissNextRoundPlanning.IsSwissRoundFullyFinished(stage, previousRound, existingMatches))
        {
            return;
        }

        var matchday = stage.Matchdays.FirstOrDefault(candidate => candidate.Number == previousRound)
                       ?? throw new ApplicationFailureException(
                           $"Swiss previous round {previousRound} is missing.",
                           ApplicationErrorCodes.SwissRoundGenerationFailure);

        var attached = IndexAttachedMatches(stage, existingMatches);
        foreach (var fixture in matchday.Fixtures)
        {
            if (fixture.Attachments.Count == 0)
            {
                throw new ApplicationFailureException(
                    $"Swiss round {previousRound} has a fixture without a match.",
                    ApplicationErrorCodes.SwissRoundGenerationFailure);
            }

            foreach (var matchId in fixture.MatchIds)
            {
                if (!attached.TryGetValue(matchId, out var match) || match.Status != MatchStatus.Finished)
                {
                    throw new ApplicationFailureException(
                        $"Swiss round {previousRound} must be fully finished before generating the next round.",
                        ApplicationErrorCodes.SwissRoundGenerationFailure);
                }
            }
        }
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
}
