// -----------------------------------------------------------------------
// <copyright file="MatchdayPlacement.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Chooses the matchday of each new Championship or Groups match from the matches already on the stage.
/// </summary>
/// <remarks>
/// The round a pair has in the circle method is not its matchday: a change of roster reshuffles the rounds,
/// while existing matches stay where they are. A new match takes the first matchday where both teams are free,
/// and a new matchday when there is none. A match whose reverse already exists goes after it, so a return leg
/// follows its first leg.
/// </remarks>
internal sealed class MatchdayPlacement
{
    private readonly Stage _stage;
    private readonly IClock _clock;
    private readonly HashSet<(int Number, EntryId Team)> _busy = [];
    private readonly Dictionary<(EntryId Home, EntryId Away), int> _latestByPair = [];

    public MatchdayPlacement(Stage stage, IReadOnlyList<Match> existingMatches, IClock clock)
    {
        _stage = stage;
        _clock = clock;

        var matchesById = existingMatches.ToDictionary(match => match.Id);
        foreach (var matchday in stage.Matchdays)
        {
            foreach (var matchId in matchday.Fixtures.SelectMany(fixture => fixture.MatchIds))
            {
                if (matchesById.TryGetValue(matchId, out var match))
                {
                    Record(matchday.Number, match.HomeEntryId, match.AwayEntryId);
                }
            }
        }
    }

    /// <summary>
    /// Reserves and returns the matchday of a new match, adding the matchday when none fits.
    /// </summary>
    public Matchday Book(EntryId home, EntryId away)
    {
        var after = _latestByPair.GetValueOrDefault((away, home));
        var matchday = _stage.Matchdays
                           .Where(candidate => candidate.Number > after
                                               && !_busy.Contains((candidate.Number, home))
                                               && !_busy.Contains((candidate.Number, away)))
                           .MinBy(candidate => candidate.Number)
                       ?? _stage.AddMatchday(_stage.Matchdays.Max(candidate => candidate.Number) + 1, _clock);

        Record(matchday.Number, home, away);
        return matchday;
    }

    private void Record(int number, EntryId? home, EntryId? away)
    {
        if (home is { } homeTeam)
        {
            _busy.Add((number, homeTeam));
        }

        if (away is { } awayTeam)
        {
            _busy.Add((number, awayTeam));
        }

        if (home is { } first && away is { } second)
        {
            _latestByPair[(first, second)] = Math.Max(number, _latestByPair.GetValueOrDefault((first, second)));
        }
    }
}
