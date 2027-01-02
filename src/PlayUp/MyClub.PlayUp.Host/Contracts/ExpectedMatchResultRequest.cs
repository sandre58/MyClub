// -----------------------------------------------------------------------
// <copyright file="ExpectedMatchResultRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// The result of a finished match, and the teams it applies to, as the caller last saw them.
/// </summary>
/// <param name="Type">How the result was obtained.</param>
/// <param name="HomeGoals">Play goals for home.</param>
/// <param name="AwayGoals">Play goals for away.</param>
/// <param name="ExtraTimePlayed">Whether extra time was played.</param>
/// <param name="Shootout">Shootout score, or <see langword="null"/> when there was none.</param>
/// <param name="HomeEntryId">Home team entry.</param>
/// <param name="AwayEntryId">Away team entry.</param>
public sealed record ExpectedMatchResultRequest(
    [property: JsonRequired] ResultType Type,
    [property: JsonRequired] int HomeGoals,
    [property: JsonRequired] int AwayGoals,
    [property: JsonRequired] bool ExtraTimePlayed,
    [property: JsonRequired] ExpectedShootoutRequest? Shootout,
    [property: JsonRequired] Guid HomeEntryId,
    [property: JsonRequired] Guid AwayEntryId);
