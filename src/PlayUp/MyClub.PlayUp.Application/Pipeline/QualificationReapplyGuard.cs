// -----------------------------------------------------------------------
// <copyright file="QualificationReapplyGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Pipeline;

/// <summary>
/// Refuses a qualification reapply that would add a new team without removing the previous one.
/// Swiss form and Swiss population stay allowed when the previous team can leave.
/// </summary>
internal static class QualificationReapplyGuard
{
    /// <summary>
    /// Throws when a path was already applied and the expected team has changed on a destination
    /// that cannot replace the previous team.
    /// </summary>
    public static void EnsureAllowed(
        Competition competition,
        Stage source,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(penaltiesByStage);

        var slices = matches.Select(MatchAttentionSlice.FromMatch).ToArray();
        var paths = QualificationPathReads.Collect(
            competition,
            source,
            stages,
            slices,
            penaltiesByStage);
        foreach (var path in paths)
        {
            var classification = PathApplyClassifier.ClassifyQualification(path);
            if (classification.ReasonCode == BlockedInboundCodes.ResultChangedAfterApply)
            {
                throw new ApplicationFailureException(
                    "Qualification was already applied and the expected team has changed.",
                    ApplicationErrorCodes.QualificationAlreadyApplied);
            }
        }
    }
}
