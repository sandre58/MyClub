// -----------------------------------------------------------------------
// <copyright file="Draw.Swiss.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Draw
{
    /// <summary>
    /// Gets the entry assigned to a Swiss case when resolved; otherwise <see langword="null"/>.
    /// </summary>
    public EntryId? TryGetSwissCaseEntry(string caseKey)
    {
        if (Kind != DrawResolutionKind.Swiss || Resolution.State != DrawResolutionState.Resolved)
        {
            return null;
        }

        return Resolution.SwissCases.FirstOrDefault(assignment =>
            string.Equals(assignment.CaseKey, caseKey, StringComparison.OrdinalIgnoreCase))
            ?.EntryId;
    }

    /// <summary>
    /// Replaces Swiss case assignments on a Draft draw.
    /// </summary>
    internal void ReplaceSwissResolution(
        IReadOnlyList<SwissDrawCaseAssignment> cases,
        SwissDrawResolutionMetadata metadata)
    {
        EnsureDraftMutable();
        if (Kind != DrawResolutionKind.Swiss)
        {
            throw new DomainException(
                "Swiss resolution can only be recorded on a Swiss draw.",
                StageErrorCodes.DrawResolutionKindMismatch);
        }

        RecordResolution(DrawResolution.ResolvedSwiss(cases, metadata));
    }
}
