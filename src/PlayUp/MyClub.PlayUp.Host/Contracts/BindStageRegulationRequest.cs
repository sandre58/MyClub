// -----------------------------------------------------------------------
// <copyright file="BindStageRegulationRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Stages;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for rebinding Match or Standing heritable parts to Competition defaults.
/// <see cref="Scope"/>: <c>Match</c> or <c>Standing</c> (member name; surrounding spaces tolerated).
/// </summary>
public sealed record BindStageRegulationRequest([property: JsonRequired] BindStageRegulationScope Scope);
