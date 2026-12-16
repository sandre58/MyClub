// -----------------------------------------------------------------------
// <copyright file="SwissSettings.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Configuration for a Swiss Kind stage (planned round count K, optional team count N).
/// Presence of settings marks the stage as Swiss — not a Championship RR variant.
/// </summary>
public sealed record SwissSettings
{
    /// <summary>
    /// Minimum planned Swiss rounds.
    /// </summary>
    public const int MinRoundCount = 1;

    /// <summary>
    /// Initializes a new instance of the <see cref="SwissSettings"/> class.
    /// </summary>
    /// <param name="roundCount">Planned number of Swiss rounds (K).</param>
    /// <param name="teamCount">
    /// Team count N stored on the stage, or <see langword="null"/> when only the round count is set.
    /// </param>
    public SwissSettings(int roundCount, int? teamCount = null)
    {
        if (roundCount < MinRoundCount)
        {
            throw new DomainException(
                $"Swiss round count must be at least {MinRoundCount}.",
                StageErrorCodes.SwissSettingsInvalid);
        }

        if (teamCount is { } count
            && (count < SwissEntryRound.MinimumTeamCount || count > EntryRules.MaxMaximumTeams))
        {
            throw new DomainException(
                $"Swiss team count must be between {SwissEntryRound.MinimumTeamCount} and {EntryRules.MaxMaximumTeams}.",
                StageErrorCodes.SwissSettingsInvalid);
        }

        RoundCount = roundCount;
        TeamCount = teamCount;
    }

    /// <summary>
    /// Gets the planned number of Swiss rounds (K).
    /// </summary>
    public int RoundCount { get; }

    /// <summary>
    /// Gets the team count N stored on the stage, when the entry round has been built.
    /// </summary>
    public int? TeamCount { get; }
}
