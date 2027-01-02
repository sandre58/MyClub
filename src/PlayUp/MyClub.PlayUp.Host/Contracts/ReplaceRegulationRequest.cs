// -----------------------------------------------------------------------
// <copyright file="ReplaceRegulationRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for replacing the full competition regulation (defaults), then propagating bound stage parts.
/// <see cref="AllowedTypes"/>: omit/<see langword="null" /> = preserve existing
/// <see cref="DisciplinaryRules"/>; empty = <see cref="DisciplinaryRules.None"/>;
/// non-empty = replace catalogue.
/// Extra time / shootout: omit or null = disabled; send values when enabled.
/// <see cref="ExpectedVersion"/>: <c>regulation.version</c> of the structure view the change is based on.
/// Entry bounds: minimum teams ≥ 1; maximum teams 1–256 (≥ minimum).
/// </summary>
public sealed record ReplaceRegulationRequest(
    [property: JsonRequired] int MinimumTeams,
    [property: JsonRequired] int MaximumTeams,
    [property: JsonRequired] int DurationPerPeriod,
    [property: JsonRequired] int NumberOfPeriods,
    [property: JsonRequired] int HalfTimeDuration,
    [property: JsonRequired] int WinPoints,
    [property: JsonRequired] int DrawPoints,
    [property: JsonRequired] int LossPoints,
    [property: JsonRequired] string ExpectedVersion,
    int ForfeitWinnerGoals = 3,
    int ForfeitLoserGoals = 0,
    IReadOnlyList<DisciplinaryType>? AllowedTypes = null,
    IReadOnlyList<RankingCriterion>? RankingCriteria = null,
    bool HasExtraTime = false,
    int? ExtraTimeDurationPerPeriod = null,
    int? ExtraTimeNumberOfPeriods = null,
    bool HasPenaltyShootout = false,
    int? PenaltyInitialKicksPerTeam = null,
    HeadToHeadMode? HeadToHeadMode = null);
