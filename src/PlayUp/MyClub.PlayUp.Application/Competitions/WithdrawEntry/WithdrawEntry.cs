// -----------------------------------------------------------------------
// <copyright file="WithdrawEntry.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application use case: forfait (withdraw) an entry during Running/Suspended.
/// Finishes unfinished matches with a known opponent as administrative forfeit, then marks the entry Withdrawn.
/// </summary>
public static class WithdrawEntry
{
    /// <summary>
    /// Finishes remaining matches with a known opponent as forfeit, then withdraws the entry.
    /// </summary>
    public static void Execute(
        Competition competition,
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> competitionMatches,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(competitionMatches);
        ArgumentNullException.ThrowIfNull(clock);

        _ = competition.GetEntry(entryId);
        FinishRemainingMatchesAsForfeit(competition, entryId, competitionStages, competitionMatches, clock);
        competition.WithdrawEntry(entryId, clock);
    }

    internal static void FinishRemainingMatchesAsForfeit(
        Competition competition,
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> competitionMatches,
        IClock clock)
    {
        var stagesById = competitionStages.ToDictionary(stage => stage.Id);
        foreach (var match in competitionMatches)
        {
            if (!match.Involves(entryId))
            {
                continue;
            }

            switch (match.Status)
            {
                case MatchStatus.Cancelled:
                    continue;
                case MatchStatus.Finished:
                    ConvertWithdrawalToDoubleForfeit(competition, match, entryId, stagesById, clock);
                    continue;
            }

            // The forfeit is recorded when the opponent is placed.
            if (!match.ParticipantsResolved)
            {
                continue;
            }

            if (!stagesById.TryGetValue(match.StageId, out var stage))
            {
                throw new ApplicationFailureException(
                    $"Stage '{match.StageId}' was not loaded for match '{match.Id}'.",
                    ApplicationErrorCodes.StageNotFound);
            }

            var policy = stage.Regulation.MatchRules.AdministrativeResultPolicy;
            var result = ForfeitMatchResult.ForWithdrawnSide(match, entryId, policy);
            match.Finish(result, clock);
        }
    }

    private static void ConvertWithdrawalToDoubleForfeit(
        Competition competition,
        Match match,
        EntryId withdrawingEntryId,
        Dictionary<StageId, Stage> stagesById,
        IClock clock)
    {
        if (match.Result is not { Type: ResultType.Forfeit or ResultType.WalkOver } result
            || result.Score.HomeGoals == result.Score.AwayGoals)
        {
            return;
        }

        if (!stagesById.TryGetValue(match.StageId, out var stage))
        {
            throw new ApplicationFailureException(
                $"Stage '{match.StageId}' was not loaded for match '{match.Id}'.",
                ApplicationErrorCodes.StageNotFound);
        }

        if (stage.Status == StageStatus.Completed)
        {
            return;
        }

        var other = OtherParticipant(match, withdrawingEntryId);
        if (other is not { } otherId
            || competition.GetEntry(otherId).Status != EntryStatus.Withdrawn)
        {
            return;
        }

        match.CorrectMatchResult(ForfeitMatchResult.ForBothSides(), clock);
    }

    private static EntryId? OtherParticipant(Match match, EntryId withdrawingEntryId)
    {
        if (match.HomeEntryId is { } home && home.Equals(withdrawingEntryId))
        {
            return match.AwayEntryId;
        }

        if (match.AwayEntryId is { } away && away.Equals(withdrawingEntryId))
        {
            return match.HomeEntryId;
        }

        return null;
    }
}
