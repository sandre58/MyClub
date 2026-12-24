// -----------------------------------------------------------------------
// <copyright file="ConfigureStructureRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for typed structure configuration (not a Domain Format).
/// </summary>
/// <param name="Format">Championship | Groups | Cup | Swiss (case-insensitive member name; surrounding spaces tolerated).</param>
/// <param name="StageName">Optional primary stage name.</param>
/// <param name="GroupCount">Groups format group count.</param>
/// <param name="ParticipantsPerGroup">Uniform Groups capacity. Ignored when <paramref name="GroupCapacities" /> is set.</param>
/// <param name="GroupCapacities">Per-group capacities (≥ 2 each). When set, length is the group count.</param>
/// <param name="BracketSize">Cup bracket size (power of two, 2–64) for mono-round cups.</param>
/// <param name="FirstRoundConfrontations">Cup tree: confrontations at tour 1 (1–128).</param>
/// <param name="RoundCount">Cup tree: competitive round count (defaults to maximum halving prefix).</param>
/// <param name="ThirdPlace">Cup tree: include third-place match when structurally valid.</param>
/// <param name="MatchGenerationFormat">SingleRoundRobin | DoubleRoundRobin (Championship/Groups; default Single).</param>
/// <param name="SwissRoundCount">Swiss planned rounds K (≥ 1). Round 1 matches are created from the cases.</param>
/// <param name="SwissTeamCount">Swiss team count N (2 ≤ N ≤ entry-rules maximum).</param>
public sealed record ConfigureStructureRequest(
    [property: JsonRequired] StructureFormatKind Format,
    string? StageName = null,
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
