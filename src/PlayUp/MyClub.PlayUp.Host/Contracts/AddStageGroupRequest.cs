// -----------------------------------------------------------------------
// <copyright file="AddStageGroupRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP body for adding a group.</summary>
/// <param name="Name">Optional group name; A/B/… when omitted.</param>
/// <param name="Capacity">Declared seat capacity (≥ 2). When omitted, reuses the shared capacity of existing groups.</param>
public sealed record AddStageGroupRequest(string? Name = null, int? Capacity = null);
