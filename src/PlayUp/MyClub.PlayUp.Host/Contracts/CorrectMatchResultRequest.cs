// -----------------------------------------------------------------------
// <copyright file="CorrectMatchResultRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for correcting the result of a finished match.
/// </summary>
/// <param name="Type">How the result was obtained.</param>
/// <param name="HomeGoals">Play goals for home (≥ 0).</param>
/// <param name="AwayGoals">Play goals for away (≥ 0).</param>
/// <param name="ExpectedResult">The result the caller based this correction on.</param>
/// <param name="ExtraTimePlayed">Whether extra time was played.</param>
/// <param name="PenaltyShootoutHomeGoals">Optional shootout home kicks; both shootout fields required together.</param>
/// <param name="PenaltyShootoutAwayGoals">Optional shootout away kicks; both shootout fields required together.</param>
public sealed record CorrectMatchResultRequest(
    [property: JsonRequired] ResultType Type,
    [property: JsonRequired] int HomeGoals,
    [property: JsonRequired] int AwayGoals,
    [property: JsonRequired] ExpectedMatchResultRequest ExpectedResult,
    bool ExtraTimePlayed = false,
    int? PenaltyShootoutHomeGoals = null,
    int? PenaltyShootoutAwayGoals = null);
