// -----------------------------------------------------------------------
// <copyright file="ReplaceStageMatchGenerationFormatRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP body for match generation format.</summary>
/// <param name="Format">SingleRoundRobin | DoubleRoundRobin (member name; surrounding spaces tolerated).</param>
public sealed record ReplaceStageMatchGenerationFormatRequest(MatchGenerationFormat? Format);
