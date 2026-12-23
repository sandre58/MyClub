// -----------------------------------------------------------------------
// <copyright file="StageMatchOrder.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Sporting order of the matches of a stage. In a sequence, every match of a step must end before any match of a
/// later step starts.
/// </summary>
/// <remarks>
/// Legs of a fixture follow each other. A Swiss matchday is played before the next one, and so is a whole cup round.
/// The third-place match comes after the semi-finals and is not ordered against the final. Championship and group
/// matchdays are not ordered, so that matches can be postponed.
/// </remarks>
public static class StageMatchOrder
{
    /// <summary>
    /// Gets the ordered sequences of a stage.
    /// </summary>
    /// <param name="stage">Stage owning the attachments.</param>
    /// <returns>Sequences of steps; each step is a set of match identities.</returns>
    public static IReadOnlyList<IReadOnlyList<IReadOnlyList<MatchId>>> Sequences(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        var sequences = new List<IReadOnlyList<IReadOnlyList<MatchId>>>();
        var fixtures = stage.Rounds.SelectMany(round => round.Fixtures)
            .Concat(stage.Matchdays.SelectMany(matchday => matchday.Fixtures));
        sequences.AddRange(fixtures.Where(fixture => fixture.Attachments.Count > 1).Select(LegsOf));

        if (stage.IsSwiss)
        {
            sequences.Add([.. stage.Matchdays.OrderBy(m => m.Number).Select(m => MatchesOf(m.Fixtures))]);
        }

        var rounds = MainRounds(stage);
        if (rounds.Count == 0)
        {
            return sequences;
        }

        sequences.Add([.. rounds.Select(round => MatchesOf(round.Fixtures))]);
        foreach (var third in stage.Rounds.Where(IsThirdPlace))
        {
            sequences.Add(
            [
                .. rounds.SkipLast(1).Select(round => MatchesOf(round.Fixtures)),
                MatchesOf(third.Fixtures)
            ]);
        }

        return sequences;
    }

    /// <summary>
    /// Gets the position of each match in the sporting calendar (matchday or round, then leg), used to explore
    /// earlier matches first.
    /// </summary>
    /// <param name="stage">Stage owning the attachments.</param>
    /// <returns>Positions by match identity.</returns>
    public static IReadOnlyDictionary<MatchId, (int Unit, int Leg)> Positions(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        var rounds = MainRounds(stage);
        var units = stage.Matchdays.Select(matchday => (Unit: matchday.Number, matchday.Fixtures))
            .Concat(rounds.Select((round, index) => (Unit: index, round.Fixtures)))
            .Concat(stage.Rounds.Where(IsThirdPlace).Select(round => (Unit: rounds.Count - 1, round.Fixtures)));

        return units
            .SelectMany(unit => unit.Fixtures.SelectMany(fixture => fixture.Attachments)
                .Select(attachment => (attachment.MatchId, unit.Unit, attachment.LegIndex)))
            .ToDictionary(item => item.MatchId, item => (item.Unit, item.LegIndex));
    }

    private static IReadOnlyList<IReadOnlyList<MatchId>> LegsOf(Fixture fixture) =>
        [.. fixture.Attachments.OrderBy(a => a.LegIndex).Select(a => (IReadOnlyList<MatchId>)[a.MatchId])];

    private static bool IsThirdPlace(Round round) => round.CupTreeRoundNumber == CupShape.ThirdPlaceRoundNumber;

    // Cup-tree rounds are ordered by their number; manual rounds by their position in the stage.
    private static List<Round> MainRounds(Stage stage)
    {
        var rounds = stage.Rounds.Where(round => !IsThirdPlace(round)).ToList();
        return rounds.TrueForAll(round => round.CupTreeRoundNumber is not null)
            ? [.. rounds.OrderBy(round => round.CupTreeRoundNumber)]
            : rounds;
    }

    private static IReadOnlyList<MatchId> MatchesOf(IReadOnlyList<Fixture> fixtures) =>
        [.. fixtures.SelectMany(fixture => fixture.MatchIds)];
}
