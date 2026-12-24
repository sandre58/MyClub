// -----------------------------------------------------------------------
// <copyright file="CreateDrawRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for creating a Draw.
/// </summary>
/// <param name="Kind">Slot | Group (case-insensitive member name; surrounding spaces tolerated).</param>
/// <param name="Intent">
/// Default | Rerun | Partial (case-insensitive). Product intent for the following inputs step.
/// Rerun = full redraw (Fixed* empty). Partial = unplaced teams into free slots only.
/// Omitted → Default.
/// </param>
public sealed record CreateDrawRequest([property: JsonRequired] DrawResolutionKind Kind, DrawInputsIntent? Intent = null);
