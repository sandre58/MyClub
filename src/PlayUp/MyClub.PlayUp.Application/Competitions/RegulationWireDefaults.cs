// -----------------------------------------------------------------------
// <copyright file="RegulationWireDefaults.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application defaults applied when HTTP regulation bodies omit optional standing fields.
/// </summary>
public static class RegulationWireDefaults
{
    /// <summary>
    /// Gets the ranking criteria used when a full regulation replace omits <c>RankingCriteria</c>.
    /// </summary>
    public static IReadOnlyList<RankingCriterion> RankingCriteriaWhenOmitted { get; } =
        StandingRules.Default.RankingCriteria;

    /// <summary>
    /// Gets the head-to-head mode for stage standing replace when neither the body nor an existing binding supplies one.
    /// </summary>
    public static HeadToHeadMode StageHeadToHeadModeWhenUnset { get; } = HeadToHeadMode.SinglePass;

    /// <summary>
    /// Resolves head-to-head mode from an HTTP body, optional existing stage rules, or
    /// <see cref="StageHeadToHeadModeWhenUnset"/>.
    /// </summary>
    public static HeadToHeadMode ResolveStageHeadToHeadMode(
        HeadToHeadMode? requested,
        StandingRules? existingStandingRules) =>
        requested ?? existingStandingRules?.HeadToHeadMode ?? StageHeadToHeadModeWhenUnset;
}
