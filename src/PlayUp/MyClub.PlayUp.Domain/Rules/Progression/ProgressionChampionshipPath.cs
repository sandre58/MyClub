// -----------------------------------------------------------------------
// <copyright file="ProgressionChampionshipPath.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Resolves the championship-path terminal round for Winner Sorties.
/// Business meaning: Winner = championship exit of the form — not
/// <c>max(round list order)</c> (Finale + Match 3ᵉ must not confuse that).
/// </summary>
/// <remarks>
/// Mono-round scope: a single round is always the championship-path terminal
/// without requiring fixtures. Multi-round cup (halving fixture counts, bronze match, …)
/// without fixtures: <see cref="TerminalRound"/> may return null when several rounds
/// exist; that is expected until fixtures are present.
/// Multi-round interim (when fixtures exist): longest classic KO prefix among rounds that
/// have fixtures (halving counts). Remaining rounds (e.g. 3rd place after Final) excluded.
/// </remarks>
public static class ProgressionChampionshipPath
{
    /// <summary>
    /// Returns the championship-path terminal round, or <see langword="null"/>
    /// when the form cannot resolve a terminal.
    /// </summary>
    /// <param name="rounds">Stage rounds in Structure / storage order.</param>
    /// <param name="cupShape">Optional persisted cup tree; competitive terminal is round <see cref="CupShape.RoundCount"/>.</param>
    public static Round? TerminalRound(IReadOnlyList<Round> rounds, CupShape? cupShape = null)
    {
        ArgumentNullException.ThrowIfNull(rounds);

        if (cupShape is not null)
        {
            if (rounds.Count == 0)
            {
                return null;
            }

            Round? terminal = null;
            foreach (var round in rounds)
            {
                if (!TryGetCupCompetitiveRoundOrder(round, out var order))
                {
                    continue;
                }

                if (order == cupShape.RoundCount)
                {
                    terminal = round;
                }
            }

            return terminal;
        }

        switch (rounds.Count)
        {
            case 0:
                return null;

            // Structural mono-round — no fixtures required.
            case 1:
                return rounds[0];

            default:
                break;
        }

        // Multi-round: no structural terminal without fixtures.
        var withFixtures = rounds.Where(static r => r.Fixtures.Count > 0).ToList();
        switch (withFixtures.Count)
        {
            case 0:
                return null;
            case 1:
                return withFixtures[0];

            default:
                break;
        }

        var prefix = new List<Round> { withFixtures[0] };
        for (var i = 1; i < withFixtures.Count; i++)
        {
            var previousCount = prefix[^1].Fixtures.Count;
            var currentCount = withFixtures[i].Fixtures.Count;
            if (previousCount > 1 && currentCount == previousCount / 2)
            {
                prefix.Add(withFixtures[i]);
                continue;
            }

            break;
        }

        return prefix[^1];
    }

    private static bool TryGetCupCompetitiveRoundOrder(Round round, out int order)
    {
        order = 0;
        var roundName = round.Name;
        if (string.Equals(roundName, "Petite finale", StringComparison.Ordinal))
        {
            return false;
        }

        if (string.Equals(roundName, "Tour 1", StringComparison.Ordinal))
        {
            order = 1;
            return true;
        }

        const string prefix = "Tour ";
        if (!roundName.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        return int.TryParse(roundName[prefix.Length..], out order) && order > 0;
    }

    /// <summary>
    /// Returns whether <paramref name="roundId"/> is the championship-path terminal.
    /// </summary>
    public static bool IsChampionshipTerminal(
        IReadOnlyList<Round> rounds,
        RoundId roundId,
        CupShape? cupShape = null)
    {
        var terminal = TerminalRound(rounds, cupShape);
        return terminal?.Id.Equals(roundId) == true;
    }
}
