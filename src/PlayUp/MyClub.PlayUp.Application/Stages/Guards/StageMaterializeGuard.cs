// -----------------------------------------------------------------------
// <copyright file="StageMaterializeGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application guard for match materialization lifecycle.
/// The competition must be Draft, Ready, or Running.
/// Championship and Groups stages must be <see cref="StageStatus.Ready"/>.
/// Registered cup trees (<see cref="Stage.CupShape"/>) may also materialize while Running.
/// </summary>
internal static class StageMaterializeGuard
{
    internal static void EnsureStageReadyForMaterialize(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        if (stage.Status is not StageStatus.Ready)
        {
            throw new ApplicationFailureException(
                $"Matches can only be materialized while stage status is Ready (current: '{stage.Status}').",
                ApplicationErrorCodes.StructureNotMutable);
        }
    }

    internal static void EnsureCupStageMaterializable(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        if (stage.CupShape is not null)
        {
            if (stage.Status is StageStatus.Ready or StageStatus.Running)
            {
                return;
            }

            throw new ApplicationFailureException(
                $"Cup tree matches can only be materialized while stage status is Ready or Running (current: '{stage.Status}').",
                ApplicationErrorCodes.StructureNotMutable);
        }

        EnsureStageReadyForMaterialize(stage);
    }

    internal static void EnsureCompetitionCanProduce(Competition competition)
    {
        ArgumentNullException.ThrowIfNull(competition);

        if (!competition.Capabilities.CanProgress)
        {
            throw new ApplicationFailureException(
                $"Matches cannot be materialized while competition status is '{competition.Status}'.",
                ApplicationErrorCodes.StructureNotMutable);
        }
    }
}
