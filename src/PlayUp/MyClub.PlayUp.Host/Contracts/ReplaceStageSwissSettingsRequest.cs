// -----------------------------------------------------------------------
// <copyright file="ReplaceStageSwissSettingsRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP body for Swiss planned rounds.</summary>
/// <param name="RoundCount">Planned Swiss rounds K (≥ 1).</param>
/// <param name="TeamCount">When set and different from the stored N, the change is refused.</param>
public sealed record ReplaceStageSwissSettingsRequest([property: JsonRequired] int RoundCount, int? TeamCount = null);
