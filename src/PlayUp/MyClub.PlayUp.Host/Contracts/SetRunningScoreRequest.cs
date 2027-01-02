// -----------------------------------------------------------------------
// <copyright file="SetRunningScoreRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for replacing the observed Live running score.
/// </summary>
/// <param name="HomeGoals">Current home goals (≥ 0).</param>
/// <param name="AwayGoals">Current away goals (≥ 0).</param>
/// <param name="ExpectedRunningScore">The running score the caller based this change on.</param>
public sealed record SetRunningScoreRequest(
    [property: JsonRequired] int HomeGoals,
    [property: JsonRequired] int AwayGoals,
    [property: JsonRequired] RunningScoreRequest ExpectedRunningScore);
