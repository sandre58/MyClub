// -----------------------------------------------------------------------
// <copyright file="ParallelRootChampionshipGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// V1 policy: at most one root championship may draw teams from competition entries.
/// </summary>
internal static class ParallelRootChampionshipGuard
{
    internal const string RefusalMessage =
        "V1 does not support multiple parallel root championship phases that both draw teams from competition entries. "
        + "Use qualification or progression feeds into the second phase, or choose a different format.";

    /// <summary>
    /// Refuses a new root championship when the competition already has one.
    /// </summary>
    internal static void EnsureChampionshipBirthAllowed(IReadOnlyList<Stage> existingStages)
    {
        ArgumentNullException.ThrowIfNull(existingStages);

        if (CountRootChampionships(existingStages) >= 1)
        {
            throw new ApplicationFailureException(RefusalMessage, ApplicationErrorCodes.InvalidStructureIntent);
        }
    }

    internal static void EnsureAllowed(IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (!HasViolation(competitionStages))
        {
            return;
        }

        throw new ApplicationFailureException(RefusalMessage, ApplicationErrorCodes.InvalidStructureIntent);
    }

    internal static bool HasViolation(IReadOnlyList<Stage> competitionStages) =>
        CountRootChampionships(competitionStages) >= 2;

    internal static int CountRootChampionships(IReadOnlyList<Stage> competitionStages) =>
        competitionStages.Count(stage => IsRootChampionship(stage, competitionStages));

    private static bool IsRootChampionship(Stage stage, IReadOnlyList<Stage> competitionStages) =>
        StructureSkeleton.InferFormat(stage) is StructureFormatKind.Championship
        && StructureStageInboundTopology.IsRootComposition(stage, competitionStages);
}
