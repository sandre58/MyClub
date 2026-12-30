// -----------------------------------------------------------------------
// <copyright file="ProgressionReapplyGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Pipeline;

/// <summary>
/// Refuses a progression reapply that would add a new team without removing the previous one.
/// Swiss form stays allowed when the previous team can leave.
/// </summary>
internal static class ProgressionReapplyGuard
{
    /// <summary>
    /// Throws when a path was already applied and the expected team has changed on a destination
    /// that cannot replace the previous team.
    /// </summary>
    public static void EnsureAllowed(
        Stage source,
        FixtureId fixtureId,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match> matches)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matches);

        var slices = matches.Select(MatchAttentionSlice.FromMatch).ToArray();
        var confrontation = ProgressionPathReads.Collect(source, stages, slices)
            .FirstOrDefault(item => item.Fixture.Id.Equals(fixtureId));
        if (confrontation is null)
        {
            return;
        }

        foreach (var path in confrontation.Paths)
        {
            var classification = PathApplyClassifier.ClassifyProgression(path);
            if (classification.ReasonCode == BlockedInboundCodes.ResultChangedAfterApply)
            {
                throw new ApplicationFailureException(
                    "Progression was already applied and the expected team has changed.",
                    ApplicationErrorCodes.ProgressionAlreadyApplied);
            }
        }
    }
}
