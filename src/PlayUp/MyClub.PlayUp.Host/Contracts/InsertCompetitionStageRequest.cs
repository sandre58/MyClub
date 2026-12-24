// -----------------------------------------------------------------------
// <copyright file="InsertCompetitionStageRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for positioned stage birth (same skeleton fields as append, plus an anchor).
/// </summary>
/// <param name="Format">Championship | Groups | Cup | Swiss (case-insensitive member name; surrounding spaces tolerated).</param>
/// <param name="Name">Stage display name.</param>
/// <param name="AnchorStageId">Existing stage the new stage is placed against.</param>
/// <param name="Position">Before | After (case-insensitive member name; surrounding spaces tolerated).</param>
/// <param name="GroupCount">Groups format group count (≥ 2).</param>
/// <param name="ParticipantsPerGroup">Groups places per group (≥ 2) — capacity, not population.</param>
/// <param name="GroupCapacities">Per-group capacities (≥ 2 each). When set, length is the group count.</param>
/// <param name="BracketSize">Cup bracket size (power of two, 2–64).</param>
/// <param name="FirstRoundConfrontations">Cup tree first-round confrontations (1–128).</param>
/// <param name="RoundCount">Cup tree competitive round count.</param>
/// <param name="ThirdPlace">Cup tree third-place match when structurally valid.</param>
/// <param name="MatchGenerationFormat">SingleRoundRobin | DoubleRoundRobin (Championship/Groups).</param>
/// <param name="SwissRoundCount">Swiss planned rounds K (≥ 1).</param>
/// <param name="SwissTeamCount">Swiss team count N (2 ≤ N ≤ entry-rules maximum).</param>
public sealed record InsertCompetitionStageRequest(
    [property: JsonRequired] StructureFormatKind Format,
    string? Name,
    [property: JsonRequired] Guid AnchorStageId,
    StageInsertPosition? Position,
    int? GroupCount = null,
    int? ParticipantsPerGroup = null,
    int[]? GroupCapacities = null,
    int? BracketSize = null,
    int? FirstRoundConfrontations = null,
    int? RoundCount = null,
    bool? ThirdPlace = null,
    [property: JsonConverter(typeof(StructureMatchGenerationFormatJsonConverter))]
    MatchGenerationFormat? MatchGenerationFormat = null,
    int? SwissRoundCount = null,
    int? SwissTeamCount = null);

/// <summary>
/// HTTP response after positioned stage birth.
/// </summary>
/// <param name="StageId">New stage identity.</param>
/// <param name="Name">Normalized stage name.</param>
/// <param name="Structure">Updated structure read model.</param>
public sealed record InsertCompetitionStageResponse(
    Guid StageId,
    string Name,
    StructureViewDto Structure);
