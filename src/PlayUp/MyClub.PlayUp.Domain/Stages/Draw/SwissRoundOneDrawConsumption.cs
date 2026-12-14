// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneDrawConsumption.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Predicates for Swiss round 1 draw consumption against materialized round 1.
/// </summary>
public static class SwissRoundOneDrawConsumption
{
    /// <summary>
    /// Returns whether round 1 materialization matches the published draw pairings.
    /// </summary>
    public static bool IsConsumedByRoundOne(Stage stage, Draw draw, IReadOnlyList<Match> attachedRoundOneMatches)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentNullException.ThrowIfNull(attachedRoundOneMatches);
        if (draw is not { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Published })
        {
            return false;
        }

        var matchday = stage.Matchdays.FirstOrDefault(matchday => matchday.Number == 1);
        if (matchday is null)
        {
            return false;
        }

        var drawPairing = SwissDrawGenerator.ToPairingResult(draw.Resolution.SwissCases);
        if (drawPairing.IsNoSolution)
        {
            return false;
        }

        var bye = stage.SwissByeHistory.FirstOrDefault(candidate => candidate.RoundIndex == 1);
        if (drawPairing.ByeEntryId != bye?.EntryId)
        {
            return false;
        }

        var matches = attachedRoundOneMatches
            .Where(match => matchday.Fixtures.Any(fixture => fixture.MatchIds.Contains(match.Id)))
            .ToList();

        if (matches.Count != drawPairing.Pairings.Count)
        {
            return false;
        }

        var expected = drawPairing.Pairings
            .Select(pair => (pair.HomeEntryId, pair.AwayEntryId))
            .OrderBy(pair => pair.HomeEntryId.Value)
            .ThenBy(pair => pair.AwayEntryId.Value)
            .ToList();
        var actual = matches
            .Where(match => match.HomeEntryId is not null && match.AwayEntryId is not null)
            .Select(match => (Home: match.HomeEntryId!.Value, Away: match.AwayEntryId!.Value))
            .OrderBy(pair => pair.Home.Value)
            .ThenBy(pair => pair.Away.Value)
            .ToList();

        return expected.Count == actual.Count && expected.Zip(actual).All(pair =>
            pair.First.HomeEntryId.Equals(pair.Second.Home)
            && pair.First.AwayEntryId.Equals(pair.Second.Away));
    }

    /// <summary>
    /// Returns whether the stage currently has a round 1 matchday.
    /// </summary>
    public static bool HasRoundOneMaterialization(Stage stage) =>
        stage.Matchdays.Any(matchday => matchday.Number == 1);
}
