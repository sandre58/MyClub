// -----------------------------------------------------------------------
// <copyright file="AddStageMatchdayRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP body for adding a matchday.</summary>
/// <param name="Number">Optional 1-based number; next available when omitted.</param>
public sealed record AddStageMatchdayRequest(int? Number = null);
