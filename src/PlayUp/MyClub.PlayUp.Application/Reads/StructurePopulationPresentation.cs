// -----------------------------------------------------------------------
// <copyright file="StructurePopulationPresentation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Population volume helpers over the Structure read DTOs (domain volumes:
/// <see cref="StructurePopulationVolume"/>).
/// </summary>
public static class StructurePopulationPresentation
{
    /// <summary>
    /// Volume promised by one qualification intent on the Structure read DTO (SPA parity).
    /// </summary>
    public static int QualificationIntentVolume(StructureQualificationIntentDto intent)
    {
        ArgumentNullException.ThrowIfNull(intent);

        return Math.Max(1, intent.DestinationCount);
    }

    /// <summary>
    /// Volume promised by one progression intent on the Structure read DTO (SPA parity).
    /// </summary>
    public static int ProgressionIntentVolume(StructureProgressionIntentDto intent)
    {
        ArgumentNullException.ThrowIfNull(intent);

        return Math.Max(1, intent.ExpandedPathCount);
    }

    /// <summary>
    /// Inbound configured volume toward a destination (Structure view — SPA <c>inboundPopulationConfiguredVolume</c>).
    /// </summary>
    public static int InboundConfiguredVolume(StructureViewDto view, Guid destinationStageId)
    {
        ArgumentNullException.ThrowIfNull(view);

        var volume = 0;
        foreach (var source in view.Stages)
        {
            if (source.QualificationIntents is { } qualificationIntents)
            {
                volume += qualificationIntents
                    .Where(intent => intent.DestinationStageId == destinationStageId)
                    .Sum(QualificationIntentVolume);
            }

            if (source.ProgressionIntents is { } progressionIntents)
            {
                volume += progressionIntents
                    .Where(intent => intent.DestinationStageId == destinationStageId)
                    .Sum(ProgressionIntentVolume);
            }
        }

        return volume;
    }

    /// <summary>
    /// Expected Places N occupancy for the population meter (affectation + inbound qual/prog).
    /// </summary>
    public static int ExpectedOccupancy(StructureViewDto view, StructureStageHubSummaryDto destination)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(destination);

        return destination.ManualEntryCount
               + InboundConfiguredVolume(view, destination.StageId);
    }

    /// <summary>
    /// Places N for presentation (SPA <c>resolvePlacesN</c>) — prefers hub
    /// <see cref="StructureStageHubSummaryDto.CompositionCapacity"/>.
    /// </summary>
    public static int? ResolvePlacesN(StructureStageHubSummaryDto hub)
    {
        ArgumentNullException.ThrowIfNull(hub);

        if (hub.CompositionCapacity is > 0)
        {
            return hub.CompositionCapacity;
        }

        var kind = hub.FormatKind;
        if (kind == StructureFormatKind.Cup || (kind is null && hub.SlotCount > 0))
        {
            return ResolveCupEntryPlacesFromHub(hub);
        }

        if (kind != StructureFormatKind.Groups && hub.GroupCount <= 0) return null;
        if (hub.GroupCapacities is { Count: > 0 })
        {
            return hub.GroupCapacities.Sum();
        }

        var groups = hub.GroupCount;
        var perGroup = hub.NumberOfPots;
        return groups > 0 && perGroup is >= 2 ? groups * perGroup.Value : null;
    }

    /// <summary>
    /// SPA: synthesize <see cref="CompetitionFlowAnalyzer.PopulationShortfall"/> when occupancy &lt; Places N.
    /// </summary>
    public static bool ShouldSynthesizePopulationShortfall(
        StructureViewDto view,
        StructureStageHubSummaryDto stage,
        IReadOnlyList<string> rawIssueCodes)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(rawIssueCodes);

        if (rawIssueCodes.Contains(CompetitionFlowAnalyzer.PopulationShortfall, StringComparer.Ordinal))
        {
            return false;
        }

        var places = ResolvePlacesN(stage);
        return places is not (null or <= 0) && ExpectedOccupancy(view, stage) < places.Value;
    }

    private static int? ResolveCupEntryPlacesFromHub(StructureStageHubSummaryDto hub)
    {
        if (hub.CupShape is { } shape)
        {
            return shape.FirstRoundConfrontations * 2;
        }

        var slotCount = hub.SlotCount;
        if (slotCount <= 0)
        {
            return null;
        }

        var roundCount = hub.RoundCount;
        if (roundCount <= 1)
        {
            return slotCount;
        }

        var fullTreeSlots = (1 << (roundCount + 1)) - 2;
        if (slotCount == fullTreeSlots)
        {
            return 1 << roundCount;
        }

        var firstRoundSlots = 1 << roundCount;
        if (slotCount == firstRoundSlots)
        {
            return firstRoundSlots;
        }

        if (slotCount < 2 || (slotCount + 2) % 2 != 0)
        {
            return null;
        }

        var entryPlaces = (slotCount + 2) / 2;
        return IsPowerOfTwo(entryPlaces) && entryPlaces >= 2 ? entryPlaces : null;
    }

    private static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;
}
