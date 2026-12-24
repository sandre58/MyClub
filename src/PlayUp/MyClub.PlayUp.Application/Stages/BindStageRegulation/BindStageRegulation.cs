// -----------------------------------------------------------------------
// <copyright file="BindStageRegulation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: rebind Match or Standing heritable parts to Competition defaults.
/// </summary>
public static class BindStageRegulation
{
    /// <summary>
    /// Rebinds the requested bundle from competition regulation into the stage.
    /// </summary>
    public static void Execute(
        Stage stage,
        Competition competition,
        BindStageRegulationScope scope,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(clock);

        StageStructureEditGuard.EnsureDraftHeavyStructureAllowed(stage, competition, stage.Capabilities.CanEditStructure);

        var parts = ResolveParts(scope);
        foreach (var part in parts)
        {
            stage.BindToCompetition(part, competition.Regulation, clock);
        }
    }

    private static IReadOnlyList<HeritableRegulationPart> ResolveParts(BindStageRegulationScope scope) =>
        scope switch
        {
            BindStageRegulationScope.Match =>
            [
                HeritableRegulationPart.MatchDuration,
                HeritableRegulationPart.ExtraTime,
                HeritableRegulationPart.PenaltyShootout,
                HeritableRegulationPart.AdministrativeResult
            ],
            BindStageRegulationScope.Standing =>
            [
                HeritableRegulationPart.Points,
                HeritableRegulationPart.RankingCriteria
            ],
            _ => throw new ApplicationFailureException(
                $"Unknown bind scope '{scope}'. Expected '{BindStageRegulationScope.Match}' or '{BindStageRegulationScope.Standing}'.",
                ApplicationErrorCodes.InvalidStructureIntent)
        };
}
