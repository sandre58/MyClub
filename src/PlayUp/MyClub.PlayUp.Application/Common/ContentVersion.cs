// -----------------------------------------------------------------------
// <copyright file="ContentVersion.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Security.Cryptography;
using System.Text.Json;
using MyClub.PlayUp.Domain.Competitions;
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
    /// Gets the version of an entry presentation. The display name is not part of it.
    /// </summary>
    /// <param name="shortName">Abbreviated name.</param>
    /// <param name="logoMediaId">Logo Media reference.</param>
    /// <param name="primaryColor">Primary color.</param>
    /// <param name="secondaryColor">Secondary color.</param>
    public static string Of(
        ShortName? shortName,
        LogoMediaId? logoMediaId,
        TeamColor? primaryColor,
        TeamColor? secondaryColor) =>
        Hash(
            new
            {
                ShortName = shortName?.Value,
                LogoMediaId = logoMediaId?.Value,
                PrimaryColor = primaryColor?.Value,
                SecondaryColor = secondaryColor?.Value
            });

    private static string Hash<TContent>(TContent content) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content)));
}
