// -----------------------------------------------------------------------
// <copyright file="GenerateNextRound.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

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
                "Place the teams in the phase cases, then create round 1 matches (POST /api/stages/{id}/matches/materialize-from-slots).",
                ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        }

        EnsureSwissOperationAllowed(competition, stage, nextRound);

        if (!ChampionshipSwissPhasePlaces.IsRosterComplete(competition, stage, competitionStages))
        {
            throw new ApplicationFailureException(
                "Swiss GenerateNextRound requires a complete phase composition.",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }

        SwissRoundOneRoster.EnsureLaterRoundDefense(competition, stage, competitionStages);

        var participants = SwissRoundOneRoster.ResolveActiveCaseRoster(competition, stage, competitionStages);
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

        var pairingPreview = SwissNextRoundPlanning.BuildPairing(
            competition,
            stage,
            existingMatches,
            participants,
            penaltiesByStage);

        EnsurePreviousRoundFinished(stage, nextRound - 1, existingMatches);

        if (pairingPreview.IsNoSolution)
        {
            throw new ApplicationFailureException(
                $"No complete legal Swiss pairing for round {nextRound}.",
                ApplicationErrorCodes.SwissRoundGenerationFailure);
        }

        if (previewFingerprint is not null
            && !string.Equals(
                previewFingerprint,
                SwissNextRoundPlanning.ComputeFingerprint(nextRound, pairingPreview),
                StringComparison.Ordinal))
        {
            throw new ApplicationFailureException(
                "Swiss round preview is stale; reload the preview before creating the round.",
                ApplicationErrorCodes.SwissRoundPreviewStale);
        }

        var matchday = stage.AddMatchday(nextRound, clock);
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

        return new GenerateNextRoundResult(matchday.Number, created, pairingPreview.ByeEntryId);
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

    private static void EnsurePreviousRoundFinished(
        Stage stage,
        int previousRound,
        IReadOnlyList<Match> existingMatches)
    {
        if (SwissNextRoundPlanning.IsSwissRoundFullyFinished(stage, previousRound, existingMatches))
        {
            return;
        }

        var matchday = stage.Matchdays.First(candidate => candidate.Number == previousRound);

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
