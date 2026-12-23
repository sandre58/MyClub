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
/// Finishes unfinished matches as administrative forfeit, then marks the entry Withdrawn.
/// </summary>
public static class WithdrawEntry
{
    /// <summary>
    /// Finishes remaining matches involving the entry as forfeit, then withdraws the entry.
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
        FinishRemainingMatchesAsForfeit(entryId, competitionStages, competitionMatches, clock);
        competition.WithdrawEntry(entryId, clock);
    }

    internal static void FinishRemainingMatchesAsForfeit(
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

            if (match.Status is MatchStatus.Cancelled)
            {
                continue;
            }

            if (match.Status is MatchStatus.Finished)
            {
                ConvertBeneficiaryWithdrawalToDoubleForfeit(match, entryId, clock);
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

    private static void ConvertBeneficiaryWithdrawalToDoubleForfeit(
        Match match,
        EntryId withdrawingEntryId,
        IClock clock)
    {
        if (match.Result is not { } result
            || result.Type is not (ResultType.Forfeit or ResultType.WalkOver)
            || result.Score.HomeGoals == result.Score.AwayGoals)
        {
            return;
        }

        var beneficiaryIsHome = result.Score.HomeGoals > result.Score.AwayGoals;
        var beneficiary = beneficiaryIsHome ? match.HomeEntryId : match.AwayEntryId;
        if (beneficiary is not { } beneficiaryId || !beneficiaryId.Equals(withdrawingEntryId))
        {
            return;
        }

        match.CorrectMatchResult(new MatchResult(ResultType.Forfeit, new Score(0, 0)), clock);
    }
}
