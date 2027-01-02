// -----------------------------------------------------------------------
// <copyright file="RecordGoalRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for recording a nominative goal attribution.
/// </summary>
/// <param name="ScorerMemberId">Scorer member identity on the match sheet.</param>
/// <param name="CreditedSide">Side credited with the goal.</param>
/// <param name="KnownGoalIds">
/// Goals the caller saw on the match. The goal is refused when the match holds another one.
/// </param>
/// <param name="AssisterMemberId">Optional assister member identity.</param>
public sealed record RecordGoalRequest(
    [property: JsonRequired] Guid ScorerMemberId,
    [property: JsonRequired] Side CreditedSide,
    [property: JsonRequired] IReadOnlyList<Guid> KnownGoalIds,
    Guid? AssisterMemberId = null);
