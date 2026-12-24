// -----------------------------------------------------------------------
// <copyright file="MatchRulesAssembly.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Builds <see cref="MatchRules"/> from HTTP match-rule fields (competition regulation or stage override).
/// </summary>
public static class MatchRulesAssembly
{
    /// <summary>
    /// Builds match rules from wire timing, forfeit, extra-time, and penalty-shootout fields.
    /// </summary>
    public static MatchRules Build(
        int durationPerPeriod,
        int numberOfPeriods,
        int halfTimeDuration,
        int forfeitWinnerGoals,
        int forfeitLoserGoals,
        bool hasExtraTime,
        int? extraTimeDurationPerPeriod,
        int? extraTimeNumberOfPeriods,
        bool hasPenaltyShootout,
        int? penaltyInitialKicksPerTeam)
    {
        ExtraTimePolicy? extraTime = null;
        if (hasExtraTime)
        {
            if (extraTimeDurationPerPeriod is null || extraTimeNumberOfPeriods is null)
            {
                throw new ApplicationFailureException(
                    "HasExtraTime requires ExtraTimeDurationPerPeriod and ExtraTimeNumberOfPeriods.",
                    ApplicationErrorCodes.InvalidStructureIntent);
            }

            extraTime = new ExtraTimePolicy(
                extraTimeDurationPerPeriod.Value,
                extraTimeNumberOfPeriods.Value);
        }

        PenaltyShootoutPolicy? shootout = null;
        if (!hasPenaltyShootout)
        {
            return new MatchRules(
                new MatchDuration(durationPerPeriod, numberOfPeriods, halfTimeDuration),
                new AdministrativeResultPolicy(forfeitWinnerGoals, forfeitLoserGoals),
                extraTime,
                shootout);
        }

        if (penaltyInitialKicksPerTeam is null)
        {
            throw new ApplicationFailureException(
                "HasPenaltyShootout requires PenaltyInitialKicksPerTeam.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        shootout = new PenaltyShootoutPolicy(penaltyInitialKicksPerTeam.Value);

        return new MatchRules(
            new MatchDuration(durationPerPeriod, numberOfPeriods, halfTimeDuration),
            new AdministrativeResultPolicy(forfeitWinnerGoals, forfeitLoserGoals),
            extraTime,
            shootout);
    }
}
