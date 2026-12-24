// -----------------------------------------------------------------------
// <copyright file="StagePrepareAttributionGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Prepare refusal when placement award paths are unreachable on a non-classifying (Cup/KO) phase.
/// </summary>
internal static class StagePrepareAttributionGuard
{
    internal static void Ensure(Stage stage)
    {
        if (!StageClassification.IsNonClassifyingPhase(stage))
        {
            return;
        }

        var hasUnreachable = CompetitionFlowAnalyzer.AnalyzeResult([stage])
            .Any(diagnostic =>
                diagnostic.StageId == stage.Id.Value
                && diagnostic.Code == CompetitionFlowAnalyzer.AuthoredAwardUnreachable);

        if (!hasUnreachable)
        {
            return;
        }

        throw new ApplicationFailureException(
            $"Stage '{stage.Id}' prepare refused: placement award paths are unreachable.",
            ApplicationErrorCodes.AttributionUnreachable);
    }
}
