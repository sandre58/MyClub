// -----------------------------------------------------------------------
// <copyright file="ReplaceStageSwissSettings.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: set Swiss planned round count K (locale).
/// </summary>
public static class ReplaceStageSwissSettings
{
    /// <summary>
    /// Sets the planned round count. A different team count is refused; omitting it keeps the stored N.
    /// </summary>
    public static void Execute(Stage stage, Competition competition, int roundCount, int? teamCount = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);

        StageStructureEditGuard.EnsureEditable(stage, competition);

        if (roundCount < 1)
        {
            throw new ApplicationFailureException(
                "Swiss round count must be at least 1.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        if (teamCount is < SwissEntryRound.MinimumTeamCount or > EntryRules.MaxMaximumTeams)
        {
            throw new ApplicationFailureException(
                $"Swiss team count must be between {SwissEntryRound.MinimumTeamCount} and {EntryRules.MaxMaximumTeams}.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        var settings = teamCount is null
            ? new SwissSettings(roundCount)
            : new SwissSettings(roundCount, teamCount);
        stage.SetSwissSettings(settings, competition.Regulation.EntryRules);
    }
}
