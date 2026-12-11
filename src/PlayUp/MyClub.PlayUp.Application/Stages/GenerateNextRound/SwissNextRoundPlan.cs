// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPlan.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Pairing plan and standings snapshot from a single Swiss next-round calculation.
/// </summary>
public sealed record SwissNextRoundPlan(
    SwissPairingResult Pairing,
    IReadOnlyList<SwissParticipantStanding> Standings,
    bool HasFinishedMatches);
