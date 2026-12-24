// -----------------------------------------------------------------------
// <copyright file="ResolveFinalRankingsTestSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.TestKit;

/// <summary>
/// Test helper: resolve final rankings for a single fixture using the production batch resolver.
/// </summary>
public static class ResolveFinalRankingsTestSupport
{
    /// <summary>
    /// Resolves awards for one fixture when the confrontation is decided.
    /// </summary>
    public static IReadOnlyList<FinalRankingInstruction> ExecuteForFixture(
        Stage stage,
        FixtureId fixtureId,
        IReadOnlyList<Match> matches)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(matches);

        var rules = stage.Regulation.FinalRankingRules;
        if (rules is null)
        {
            return [];
        }

        Fixture fixture;
        try
        {
            fixture = stage.GetFixture(fixtureId);
        }
        catch (DomainException)
        {
            return [];
        }

        if (string.IsNullOrWhiteSpace(fixture.BracketPairKey))
        {
            return [];
        }

        var sourcePairKey = PairKey.Create(fixture.BracketPairKey).Value;
        var ranksForSource = rules.Paths
            .Where(path => string.Equals(path.SourcePairKey, sourcePairKey, StringComparison.Ordinal))
            .Select(path => path.Rank)
            .ToHashSet();
        if (ranksForSource.Count == 0)
        {
            return [];
        }

        var all = ResolveFinalRankings.Execute(
            [stage],
            new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = matches });

        return [.. all.Where(instruction => ranksForSource.Contains(instruction.Rank))];
    }
}
