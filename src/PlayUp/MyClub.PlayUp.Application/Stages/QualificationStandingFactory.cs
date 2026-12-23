// -----------------------------------------------------------------------
// <copyright file="QualificationStandingFactory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Builds overall / group standings required by <see cref="ApplyQualification"/> from loaded aggregates.
/// </summary>
public static class QualificationStandingFactory
{
    /// <summary>
    /// Assembles standings for the qualification paths of <paramref name="sourceStage" />.
    /// </summary>
    /// <param name="competition">Owning competition (withdrawn entries).</param>
    /// <param name="sourceStage">Stage owning qualification rules.</param>
    /// <param name="matches">Matches of the source stage.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Overall standing (when needed) and per-group standings.</returns>
    public static (Standing? Overall, IReadOnlyDictionary<GroupId, Standing> Groups) Build(
        Competition competition,
        Stage sourceStage,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage) =>
        PhaseStandings.From(competition, sourceStage, matches, penaltiesByStage).ForQualification();
}
