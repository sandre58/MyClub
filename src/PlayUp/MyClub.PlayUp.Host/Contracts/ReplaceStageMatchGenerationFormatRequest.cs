// -----------------------------------------------------------------------
// <copyright file="ReplaceStageMatchGenerationFormatRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP body for match generation format.</summary>
/// <param name="Format">SingleRoundRobin | DoubleRoundRobin.</param>
public sealed record ReplaceStageMatchGenerationFormatRequest(string? Format);
