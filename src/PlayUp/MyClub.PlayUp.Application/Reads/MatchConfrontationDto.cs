// -----------------------------------------------------------------------
// <copyright file="MatchConfrontationDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Optional two-leg confrontation block on match detail (no winner).
/// </summary>
/// <param name="ViewingLegIndex">Leg index of the match being viewed.</param>
/// <param name="Legs">Both confrontation legs in order.</param>
/// <param name="Aggregate">Cumul and tie-break readout when entries are known and at least one leg is finished.</param>
public sealed record MatchConfrontationDto(
    int ViewingLegIndex,
    IReadOnlyList<MatchConfrontationLegDto> Legs,
    MatchConfrontationAggregateDto? Aggregate);

/// <summary>
/// One leg row in the confrontation block.
/// </summary>
public sealed record MatchConfrontationLegDto(
    int LegIndex,
    Guid MatchId,
    MatchScoreDto? Score,
    ResultType? ResultType,
    bool ExtraTimePlayed,
    MatchScoreDto? Shootout);

/// <summary>
/// Cumul across finished legs, in referential entry order.
/// </summary>
public sealed record MatchConfrontationAggregateDto(
    Guid FirstEntryId,
    Guid SecondEntryId,
    string? FirstEntryDisplayName,
    string? SecondEntryDisplayName,
    int FirstEntryGoals,
    int SecondEntryGoals,
    int CompletedLegCount,
    int? FirstEntryAwayGoals,
    int? SecondEntryAwayGoals,
    MatchConfrontationAggregateTieDto? Tie);

/// <summary>
/// Tie-break context when the confrontation has two finished legs and the aggregate is level.
/// </summary>
public sealed record MatchConfrontationAggregateTieDto(
    bool LevelAtAggregate,
    bool AwayGoalsRuleActive,
    Guid? AwayGoalsFavorsEntryId,
    bool DecisiveLegExtraTimePlayed,
    MatchScoreDto? DecisiveLegShootout);
