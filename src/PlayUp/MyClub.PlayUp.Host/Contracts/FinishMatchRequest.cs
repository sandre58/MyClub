// -----------------------------------------------------------------------
// <copyright file="FinishMatchRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for finishing a match. Mapped to Application <c>MatchResultEntry</c> at the Host boundary.
/// </summary>
/// <param name="Type">How the result was obtained.</param>
/// <param name="HomeGoals">Play goals for home (≥ 0).</param>
/// <param name="AwayGoals">Play goals for away (≥ 0).</param>
/// <param name="ExtraTimePlayed">Whether extra time was played.</param>
/// <param name="PenaltyShootoutHomeGoals">Optional shootout home kicks; both shootout fields required together.</param>
/// <param name="PenaltyShootoutAwayGoals">Optional shootout away kicks; both shootout fields required together.</param>
/// <param name="ExpectedRunningScore">
/// Read when finishing only: the running score the caller saw, or <see langword="null"/> when it saw none.
/// A result correction ignores it.
/// </param>
public sealed record FinishMatchRequest(
    [property: JsonRequired] ResultType Type,
    [property: JsonRequired] int HomeGoals,
    [property: JsonRequired] int AwayGoals,
    bool ExtraTimePlayed = false,
    int? PenaltyShootoutHomeGoals = null,
    int? PenaltyShootoutAwayGoals = null,
    RunningScoreRequest? ExpectedRunningScore = null);
