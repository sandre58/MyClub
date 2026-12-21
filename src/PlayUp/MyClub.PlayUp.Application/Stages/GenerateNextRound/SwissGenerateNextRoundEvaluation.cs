// -----------------------------------------------------------------------
// <copyright file="SwissGenerateNextRoundEvaluation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Read-only evaluation of whether the next Swiss round can be generated for one stage.
/// </summary>
/// <param name="Ready">True when generation can proceed (same preconditions as <see cref="GenerateNextRound"/>).</param>
/// <param name="BlockerCodes">Stable blocker codes when <paramref name="Ready" /> is false.</param>
/// <param name="NextRoundIndex">1-based round number that would be generated next.</param>
/// <param name="GeneratedRoundCount">Matchdays already present on the stage.</param>
/// <param name="PlannedRoundCount"><see cref="Domain.Stages.SwissSettings.RoundCount"/>.</param>
public sealed record SwissGenerateNextRoundEvaluation(
    bool Ready,
    IReadOnlyList<string> BlockerCodes,
    int NextRoundIndex,
    int GeneratedRoundCount,
    int PlannedRoundCount);
