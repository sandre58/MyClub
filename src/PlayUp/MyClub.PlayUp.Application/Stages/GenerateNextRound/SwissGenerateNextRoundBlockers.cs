// -----------------------------------------------------------------------
// <copyright file="SwissGenerateNextRoundBlockers.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Stable blocker codes for Swiss <see cref="GenerateNextRound"/> readiness (Overview / Structure / preview).
/// </summary>
public static class SwissGenerateNextRoundBlockers
{
    /// <summary>Swiss stage is not Running yet (or competition blocks generation).</summary>
    public const string StageNotRunning = "SwissStageNotRunning";

    /// <summary>Previous Swiss round matches are not all Finished.</summary>
    public const string AwaitingRoundResults = "SwissAwaitingRoundResults";

    /// <summary>All planned Swiss rounds already generated.</summary>
    public const string RoundsComplete = "SwissRoundsComplete";

    /// <summary>Fewer than two composition entries on the phase.</summary>
    public const string InsufficientParticipants = "SwissInsufficientParticipants";

    /// <summary>Phase composition roster is incomplete.</summary>
    public const string PhaseRosterIncomplete = "SwissPhaseRosterIncomplete";

    /// <summary>No complete legal pairing exists for the next round.</summary>
    public const string NoLegalPairing = "SwissNoLegalPairing";
}
