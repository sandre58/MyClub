// -----------------------------------------------------------------------
// <copyright file="StandingRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Standing calculation: points scale, ordered ranking criteria, and head-to-head mode.
/// </summary>
public sealed record StandingRules
{
    private readonly RankingCriterion[] _rankingCriteria;

    /// <summary>
    /// Initializes a new instance of the <see cref="StandingRules"/> class.
    /// </summary>
    /// <param name="points">Points awarded for win / draw / loss.</param>
    /// <param name="rankingCriteria">Ordered ranking criteria (non-empty, no duplicates).</param>
    /// <param name="headToHeadMode">
    /// Head-to-head application mode. Defaults to <see cref="HeadToHeadMode.SinglePass"/> so
    /// omitted values keep the historical ranking behaviour.
    /// </param>
    public StandingRules(
        PointsPolicy points,
        IReadOnlyList<RankingCriterion> rankingCriteria,
        HeadToHeadMode headToHeadMode = HeadToHeadMode.SinglePass)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(rankingCriteria);

        if (rankingCriteria.Count == 0)
        {
            throw new DomainException(
                "Ranking criteria cannot be empty.",
                RulesErrorCodes.RankingCriteriaInvalid);
        }

        if (rankingCriteria.Any(c => !Enum.IsDefined(c)))
        {
            throw new DomainException(
                "Ranking criteria contain an unknown value.",
                RulesErrorCodes.RankingCriteriaInvalid);
        }

        if (rankingCriteria.Distinct().Count() != rankingCriteria.Count)
        {
            throw new DomainException(
                "Ranking criteria cannot contain duplicates.",
                RulesErrorCodes.RankingCriteriaInvalid);
        }

        if (!Enum.IsDefined(headToHeadMode))
        {
            throw new DomainException(
                "Head-to-head mode is unknown.",
                RulesErrorCodes.HeadToHeadModeInvalid);
        }

        Points = points;
        _rankingCriteria = [.. rankingCriteria];
        HeadToHeadMode = headToHeadMode;
    }

    /// <summary>
    /// Gets the default standing rules for new competitions (3/1/0, classic criteria, recursive head-to-head).
    /// </summary>
    public static StandingRules Default { get; } =
        new(
            new PointsPolicy(3, 1, 0),
            [
                RankingCriterion.Points,
                RankingCriterion.GoalDifference,
                RankingCriterion.GoalsFor,
                RankingCriterion.HeadToHead
            ],
            HeadToHeadMode.Recursive);

    /// <summary>
    /// Gets the points policy.
    /// </summary>
    public PointsPolicy Points { get; }

    /// <summary>
    /// Gets the ordered ranking criteria.
    /// </summary>
    public IReadOnlyList<RankingCriterion> RankingCriteria => _rankingCriteria;

    /// <summary>
    /// Gets how head-to-head ranking is applied among tied teams.
    /// </summary>
    public HeadToHeadMode HeadToHeadMode { get; }

    /// <inheritdoc />
    public bool Equals(StandingRules? other) =>
        other is not null
        && Points.Equals(other.Points)
        && HeadToHeadMode == other.HeadToHeadMode
        && _rankingCriteria.SequenceEqual(other._rankingCriteria);

    /// <inheritdoc />
    public override int GetHashCode() =>
        _rankingCriteria.Aggregate(
            HashCode.Combine(Points.GetHashCode(), HeadToHeadMode),
            HashCode.Combine);
}
