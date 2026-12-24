// -----------------------------------------------------------------------
// <copyright file="ReplaceCupShapeRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body to change competitive round count and third-place on a cup tree stage (Draft, no matches).
/// </summary>
/// <param name="RoundCount">Competitive round count (first-round confrontations unchanged).</param>
/// <param name="ThirdPlace">Whether to include the third-place match when structurally valid.</param>
public sealed record ReplaceCupShapeRequest(
    [property: JsonRequired] int RoundCount,
    [property: JsonRequired] bool ThirdPlace);
