// -----------------------------------------------------------------------
// <copyright file="PathOccupantSelector.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Domain.Qualification;

/// <summary>
/// Shared pure selector for qualification and progression paths (Apply, provenance backfill, freshness detection).
/// </summary>
public static class PathOccupantSelector
{
    /// <summary>
    /// Selects the occupant for a qualification path from a standing view.
    /// </summary>
    public static PathOccupantSelectionResult SelectQualification(QualificationPath path, Standing standing)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(standing);

        return SelectQualification(path, standing, QualificationApplier.SelectEntries(standing, path.Selection));
    }

    /// <summary>
    /// Selects the occupant for a qualification path from entries already selected by its selection rule.
    /// </summary>
    /// <param name="path">The qualification path.</param>
    /// <param name="standing">The standing the selection was computed from.</param>
    /// <param name="selected">Entries returned by <see cref="QualificationApplier.SelectEntries"/> for this path.</param>
    /// <returns>The occupant resolution.</returns>
    internal static PathOccupantSelectionResult SelectQualification(
        QualificationPath path,
        Standing standing,
        IReadOnlyList<EntryId> selected)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(standing);
        ArgumentNullException.ThrowIfNull(selected);

        return selected.Count switch
        {
            0 => PathOccupantSelectionResult.Indeterminate(PathOccupantIndeterminacyReason.Empty),
            > 1 => PathOccupantSelectionResult.Indeterminate(PathOccupantIndeterminacyReason.Ambiguous),
            _ => ResolveQualificationCondition(path, standing, selected[0])
        };
    }

    /// <summary>
    /// Selects the occupant for a progression path from a decided fixture outcome.
    /// </summary>
    public static PathOccupantSelectionResult SelectProgression(ProgressionPath path, FixtureOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(outcome);

        return PathOccupantSelectionResult.Resolved(outcome.EntryFor(path.Outcome));
    }

    private static PathOccupantSelectionResult ResolveQualificationCondition(
        QualificationPath path,
        Standing standing,
        EntryId entryId)
    {
        if (path.Condition is null)
        {
            return PathOccupantSelectionResult.Resolved(entryId);
        }

        var row = standing.Find(entryId);
        return row is null
            ? PathOccupantSelectionResult.Indeterminate()
            : path.Condition.IsSatisfiedBy(row)
                ? PathOccupantSelectionResult.Resolved(entryId)
                : PathOccupantSelectionResult.Skipped();
    }
}
