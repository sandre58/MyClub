// -----------------------------------------------------------------------
// <copyright file="AddStageMatchdayResponse.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP response after adding a matchday.</summary>
public sealed record AddStageMatchdayResponse(Guid MatchdayId, int Number);
