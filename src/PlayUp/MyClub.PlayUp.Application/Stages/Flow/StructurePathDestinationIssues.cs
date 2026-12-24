// -----------------------------------------------------------------------
// <copyright file="StructurePathDestinationIssues.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Outbound path destinations that the structure cannot honour.
/// </summary>
internal static class StructurePathDestinationIssues
{
    internal const string DanglingQualificationTarget = "DanglingQualificationTarget";
    internal const string MissingQualificationDestinationSlot = "MissingQualificationDestinationSlot";
    internal const string MissingQualificationDestinationGroup = "MissingQualificationDestinationGroup";
    internal const string DanglingProgressionTarget = "DanglingProgressionTarget";
    internal const string MissingProgressionDestinationSlot = "MissingProgressionDestinationSlot";
    internal const string MissingProgressionDestinationGroup = "MissingProgressionDestinationGroup";
    internal const string DuplicateProgressionRoundOutcome = "DuplicateProgressionRoundOutcome";

    /// <summary>
    /// Outbound path destinations of <paramref name="stage" /> that the structure cannot honour.
    /// </summary>
    internal static List<string> Build(Stage stage, IReadOnlyList<Stage> competitionStages)
    {
        var issues = new List<string>();
        var byId = competitionStages.ToDictionary(candidate => candidate.Id);

        if (stage.Regulation.QualificationRules is { } qualification)
        {
            foreach (var path in qualification.Paths)
            {
                if (path.Destination.StageId.Equals(stage.Id) ||
                    !byId.TryGetValue(path.Destination.StageId, out var destination))
                {
                    issues.Add(DanglingQualificationTarget);
                    continue;
                }

                if (path.Destination.TargetsPopulation)
                {
                    continue;
                }

                if (path.Destination.TargetsForm)
                {
                    // Align with PrepareStage form gate (Champ / Swiss only).
                    if (!PrepareStage.IsFormPlacementEligible(destination))
                    {
                        issues.Add(DanglingQualificationTarget);
                    }

                    continue;
                }

                if (path.Destination.TargetsGroup)
                {
                    if (destination.FindGroup(path.Destination.GroupId!.Value) is null)
                    {
                        issues.Add(MissingQualificationDestinationGroup);
                    }

                    continue;
                }

                if (destination.FindSlot(path.Destination.SlotKey) is null)
                {
                    issues.Add(MissingQualificationDestinationSlot);
                }
            }
        }

        if (stage.Regulation.ProgressionRules is { } progression)
        {
            if (HasDuplicatePersistedProgressionRoundOutcome(progression))
            {
                issues.Add(DuplicateProgressionRoundOutcome);
            }

            foreach (var path in progression.Paths)
            {
                if (path.Destination.TargetsPopulation || path.Destination.TargetsForm)
                {
                    if (path.Destination.StageId.Equals(stage.Id) || !byId.TryGetValue(path.Destination.StageId,
                            out var formOrPopulationDestination))
                    {
                        issues.Add(DanglingProgressionTarget);
                        continue;
                    }

                    if (path.Destination.TargetsForm && !PrepareStage.IsFormPlacementEligible(formOrPopulationDestination))
                    {
                        issues.Add(DanglingProgressionTarget);
                    }

                    continue;
                }

                if (path.Destination.StageId.Equals(stage.Id))
                {
                    if (path.Destination.TargetsGroup)
                    {
                        if (stage.FindGroup(path.Destination.GroupId!.Value) is null)
                        {
                            issues.Add(MissingProgressionDestinationGroup);
                        }
                    }
                    else if (stage.FindSlot(path.Destination.SlotKey) is null)
                    {
                        issues.Add(MissingProgressionDestinationSlot);
                    }

                    continue;
                }

                if (!byId.TryGetValue(path.Destination.StageId, out var destination))
                {
                    issues.Add(DanglingProgressionTarget);
                    continue;
                }

                if (path.Destination.TargetsGroup)
                {
                    if (destination.FindGroup(path.Destination.GroupId!.Value) is null)
                    {
                        issues.Add(MissingProgressionDestinationGroup);
                    }
                }
                else if (destination.FindSlot(path.Destination.SlotKey) is null)
                {
                    issues.Add(MissingProgressionDestinationSlot);
                }
            }
        }

        return issues;
    }

    /// <summary>
    /// True when persisted intents repeat a round × outcome. Empty intents (path-list authoring) are ignored.
    /// </summary>
    private static bool HasDuplicatePersistedProgressionRoundOutcome(ProgressionRules progression) =>
        progression.Intents.Count > 0
        && progression.Intents
            .GroupBy(intent => (intent.RoundId, intent.Outcome))
            .Any(group => group.Count() > 1);
}
