// -----------------------------------------------------------------------
// <copyright file="CupCanonicalBracketTopologyGate.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Prepare / materialize gates for canonical mono-round Cup bracket-pair maintenance.
/// </summary>
internal static class CupCanonicalBracketTopologyGate
{
    internal static void EnsureValidShape(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        if (CupBracketTopologyClassifier.Classify(stage) is CupBracketTopologyKind.InvalidCanonicalShape)
        {
            throw new ApplicationFailureException(
                $"Stage '{stage.Id}' has canonical slot naming but an invalid cup entry bracket shape.",
                ApplicationErrorCodes.CupCanonicalTopologyInvalid);
        }
    }

    internal static void EnsureBeforePrepare(Stage stage)
    {
        EnsureValidShape(stage);
        CupCanonicalBracketPairRepairer.EnsureMissing(stage);
    }

    internal static void EnsureBeforeMaterialize(Stage stage) =>
        CupCanonicalBracketPairRepairer.EnsureMissing(stage);
}
