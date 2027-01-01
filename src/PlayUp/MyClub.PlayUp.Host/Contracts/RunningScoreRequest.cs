// -----------------------------------------------------------------------
// <copyright file="RunningScoreRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// A running score as the caller last saw it.
/// </summary>
/// <param name="HomeGoals">Home goals (≥ 0).</param>
/// <param name="AwayGoals">Away goals (≥ 0).</param>
public sealed record RunningScoreRequest(
    [property: JsonRequired] int HomeGoals,
    [property: JsonRequired] int AwayGoals);
