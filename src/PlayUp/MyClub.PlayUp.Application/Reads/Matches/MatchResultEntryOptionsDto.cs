// -----------------------------------------------------------------------
// <copyright file="MatchResultEntryOptionsDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// What the deciding leg of a round confrontation may record beyond its goals.
/// </summary>
/// <param name="ExtraTimeAllowed">The tie format allows extra time.</param>
/// <param name="PenaltyShootoutAllowed">The tie format allows a penalty shootout.</param>
/// <param name="ShootoutWhen">
/// Play score that leaves the confrontation level; <see langword="null" /> when no shootout can be offered.
/// </param>
public sealed record MatchResultEntryOptionsDto(
    bool ExtraTimeAllowed,
    bool PenaltyShootoutAllowed,
    MatchShootoutConditionDto? ShootoutWhen);

/// <summary>
/// Deciding-leg play score that calls for a shootout.
/// </summary>
/// <param name="GoalDifference">Home goals minus away goals.</param>
/// <param name="ExactScore">Required score when away goals break ties; otherwise <see langword="null" />.</param>
public sealed record MatchShootoutConditionDto(int GoalDifference, MatchScoreDto? ExactScore);
