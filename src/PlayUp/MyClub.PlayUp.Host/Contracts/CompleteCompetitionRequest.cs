// -----------------------------------------------------------------------
// <copyright file="CompleteCompetitionRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// Request body for <c>POST /api/competitions/{id}/complete</c>.
/// </summary>
/// <param name="Mode">Completion manner: Normal, Administrative, or Abandoned (member name; surrounding spaces tolerated).</param>
public sealed record CompleteCompetitionRequest([property: JsonRequired] CompletionMode Mode);
