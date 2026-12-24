// -----------------------------------------------------------------------
// <copyright file="RebuildStageStructureRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Reads;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for same-kind skeleton rebuild of a stage.
/// </summary>
/// <param name="Format">Must match the stage's current format kind.</param>
/// <param name="StageName">Optional rename; null keeps current name via mapper fallback.</param>
/// <param name="GroupCount">Groups group count.</param>
/// <param name="ParticipantsPerGroup">Groups places per group.</param>
/// <param name="GroupCapacities">Per-group capacities (≥ 2 each). When set, length is the group count.</param>
/// <param name="BracketSize">Cup mono-round bracket size.</param>
/// <param name="FirstRoundConfrontations">Cup tree first-round confrontations (1–128).</param>
/// <param name="RoundCount">Cup tree competitive rounds.</param>
/// <param name="ThirdPlace">Cup tree third-place option.</param>
/// <param name="MatchGenerationFormat">Championship/Groups RR mode.</param>
/// <param name="SwissRoundCount">Swiss K.</param>
/// <param name="SwissTeamCount">Swiss team count N (2 ≤ N ≤ entry-rules maximum).</param>
public sealed record RebuildStageStructureRequest(
    [property: JsonRequired] string Format,
    string? StageName = null,
    int? GroupCount = null,
    int? ParticipantsPerGroup = null,
    int[]? GroupCapacities = null,
    int? BracketSize = null,
    int? FirstRoundConfrontations = null,
    int? RoundCount = null,
    bool? ThirdPlace = null,
    string? MatchGenerationFormat = null,
    int? SwissRoundCount = null,
    int? SwissTeamCount = null);

/// <summary>
/// HTTP response after skeleton rebuild.
/// </summary>
public sealed record RebuildStageStructureResponse(
    StructureRebuildImpactDto Impact,
    StructureViewDto Structure);
