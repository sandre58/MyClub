// -----------------------------------------------------------------------
// <copyright file="ContentVersion.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Security.Cryptography;
using System.Text.Json;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Application;

/// <summary>
/// Opaque fingerprint of a stored content, sent with reads and required back by the write that replaces it.
/// It depends only on the stored values, so it is stable across reloads and processes.
/// </summary>
public static class ContentVersion
{
    /// <summary>
    /// Gets the version of a competition regulation.
    /// </summary>
    /// <param name="regulation">Stored or candidate regulation.</param>
    public static string Of(Regulation regulation)
    {
        ArgumentNullException.ThrowIfNull(regulation);

        var entries = regulation.EntryRules;
        var match = regulation.MatchRules;
        var standing = regulation.StandingRules;
        return Hash(
            new
            {
                entries.MinimumTeams,
                entries.MaximumTeams,
                match.Duration,
                match.AdministrativeResultPolicy,
                match.ExtraTimePolicy,
                match.PenaltyShootoutPolicy,
                standing.Points,
                standing.RankingCriteria,
                standing.HeadToHeadMode,
                AllowedTypes = regulation.DisciplinaryRules.AllowedTypes.Order()
            });
    }

    /// <summary>
    /// Gets the version of a stage's qualification rules.
    /// </summary>
    /// <param name="rules">Stored rules, or <see langword="null"/> when the stage has none.</param>
    public static string Of(QualificationRules? rules) =>
        Hash(new { rules?.Intents, rules?.Paths });

    /// <summary>
    /// Gets the version of a stage's progression rules.
    /// </summary>
    /// <param name="rules">Stored rules, or <see langword="null"/> when the stage has none.</param>
    public static string Of(ProgressionRules? rules) =>
        Hash(new { rules?.Intents, rules?.Paths });

    /// <summary>
    /// Gets the version of a stage's final ranking rules.
    /// </summary>
    /// <param name="rules">Stored rules, or <see langword="null"/> when the stage has none.</param>
    public static string Of(FinalRankingRules? rules) =>
        Hash(new { rules?.Paths });

    private static string Hash<TContent>(TContent content) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content)));
}
