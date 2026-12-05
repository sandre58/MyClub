// -----------------------------------------------------------------------
// <copyright file="CupPlaceableSlotDestinationGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Ensures cross-phase qualification and progression feeds target placeable cup slots only.
/// </summary>
internal static class CupPlaceableSlotDestinationGuard
{
    public static void EnsureQualificationDestinations(
        QualificationRules rules,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(competitionStages);

        foreach (var path in rules.Paths)
        {
            if (!path.Destination.TargetsSlot)
            {
                continue;
            }

            var destination = competitionStages.FirstOrDefault(stage =>
                stage.Id.Equals(path.Destination.StageId));
            if (destination is null)
            {
                continue;
            }

            EnsureSlotDestination(destination, path.Destination.SlotKey!);
        }
    }

    public static void EnsureSlotDestination(Stage destination, string slotKey) =>
        destination.EnsurePlaceableSlotTarget(slotKey);
}
