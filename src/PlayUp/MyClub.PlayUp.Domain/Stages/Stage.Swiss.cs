// -----------------------------------------------------------------------
// <copyright file="Stage.Swiss.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Enables or updates Swiss Kind settings. Pass <see langword="null"/> to clear when history is empty.
    /// </summary>
    /// <param name="settings">Swiss settings, or <see langword="null"/> to clear.</param>
    public void SetSwissSettings(SwissSettings? settings)
    {
        EnsureStructureMutable();

        if (Equals(SwissSettings, settings))
        {
            return;
        }

        if (settings is null)
        {
            if (_swissByeHistory.Count > 0)
            {
                throw new DomainException(
                    "Swiss settings cannot be cleared while bye history exists.",
                    StageErrorCodes.SwissSettingsInvalid);
            }

            SwissSettings = null;
            return;
        }

        EnsureSwissCompositionAllowed();
        var maxByeRound = _swissByeHistory.Count == 0
            ? 0
            : _swissByeHistory.Max(bye => bye.RoundIndex);
        if (settings.RoundCount < maxByeRound)
        {
            throw new DomainException(
                $"Swiss round count cannot be less than highest recorded bye round ({maxByeRound}).",
                StageErrorCodes.SwissSettingsInvalid);
        }

        SwissSettings = settings;
    }

    /// <summary>
    /// Records a Swiss bye for a round. Allowed while Running (GenerateNextRound); not a Fixture/Match.
    /// </summary>
    /// <param name="roundIndex">1-based Swiss round index.</param>
    /// <param name="entryId">Entry receiving the bye.</param>
    public void RecordSwissBye(int roundIndex, EntryId entryId)
    {
        EnsureSwissByeMutable();

        var settings = SwissSettings
                       ?? throw new DomainException(
                           "Swiss bye can only be recorded on a Swiss stage.",
                           StageErrorCodes.SwissByeInvalid);

        if (roundIndex < 1 || roundIndex > settings.RoundCount)
        {
            throw new DomainException(
                $"Swiss bye round index must be between 1 and {settings.RoundCount}.",
                StageErrorCodes.SwissByeInvalid);
        }

        if (_swissByeHistory.Any(bye => bye.RoundIndex == roundIndex))
        {
            throw new DomainException(
                $"Swiss bye already recorded for round {roundIndex}.",
                StageErrorCodes.SwissByeInvalid);
        }

        _swissByeHistory.Add(new SwissBye(roundIndex, entryId));
    }

    /// <summary>
    /// Counts recorded byes for an entry (I6 pairing input).
    /// </summary>
    /// <param name="entryId">Entry identity.</param>
    /// <returns>Number of byes in history.</returns>
    public int CountSwissByes(EntryId entryId) =>
        _swissByeHistory.Count(bye => bye.EntryId.Equals(entryId));

    /// <summary>
    /// Adds the next Swiss Matchday (progressive round). Allowed while Running — does not unlock global structure.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created matchday (number = previous max + 1).</returns>
    public Matchday AddSwissRoundMatchday(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureSwissProgressiveMutable();
        EnsureCanAddMatchday();

        var settings = SwissSettings!;
        var nextNumber = _matchdays.Count == 0 ? 1 : _matchdays.Max(matchday => matchday.Number) + 1;
        if (nextNumber > settings.RoundCount)
        {
            throw new DomainException(
                $"Swiss stage already reached RoundCount {settings.RoundCount}.",
                StageErrorCodes.SwissSettingsInvalid);
        }

        var matchday = new Matchday(MatchdayId.New(), nextNumber);
        _matchdays.Add(matchday);
        Raise(new StageMatchdayAdded(Id, matchday.Id, clock));
        return matchday;
    }

    /// <summary>
    /// Adds a Fixture under a Swiss Matchday while Running (GenerateNextRound).
    /// </summary>
    /// <param name="matchdayId">Target Swiss matchday.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created fixture.</returns>
    public Fixture AddSwissRoundFixture(MatchdayId matchdayId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureSwissProgressiveMutable();

        var matchday = _matchdays.FirstOrDefault(candidate => candidate.Id.Equals(matchdayId))
                       ?? throw new DomainException(
                           $"Matchday '{matchdayId}' was not found.",
                           StageErrorCodes.MatchdayNotFound);

        var fixture = new Fixture(FixtureId.New(), slotAKey: null, slotBKey: null);
        matchday.AddFixture(fixture);
        Raise(new StageFixtureAdded(Id, fixture.Id, clock));
        return fixture;
    }

    /// <summary>
    /// Attaches a Match to a Swiss Fixture while Running (GenerateNextRound). LegIndex 1 only.
    /// </summary>
    /// <param name="fixtureId">Fixture identity.</param>
    /// <param name="matchId">Match identity.</param>
    /// <param name="legIndex">1-based leg index.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void AttachSwissRoundMatch(FixtureId fixtureId, MatchId matchId, int legIndex, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureSwissProgressiveMutable();

        var fixture = GetFixture(fixtureId);
        if (fixture.Contains(matchId))
        {
            return;
        }

        if (HasMatch(matchId))
        {
            throw new DomainException(
                $"Match '{matchId}' is already attached to another fixture.",
                StageErrorCodes.MatchAlreadyAttached);
        }

        fixture.AttachMatch(matchId, legIndex);
        Raise(new StageMatchAttached(Id, fixtureId, matchId, legIndex, clock));
    }

    /// <summary>
    /// Removes one Swiss round (fixtures, matchday, optional bye) while Running.
    /// Does not remove Match aggregates — Application deletes those.
    /// </summary>
    /// <param name="roundNumber">1-based Swiss round / matchday number.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>Distinct match identities that were attached on the removed round.</returns>
    public IReadOnlyList<MatchId> RemoveSwissRoundMaterialization(int roundNumber, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureSwissProgressiveMutable();

        var matchday = _matchdays.FirstOrDefault(candidate => candidate.Number == roundNumber)
                       ?? throw new DomainException(
                           $"Matchday for Swiss round {roundNumber} was not found.",
                           StageErrorCodes.MatchdayNotFound);

        var fixtureIds = matchday.Fixtures.Select(fixture => fixture.Id).ToArray();
        var matchIds = matchday.Fixtures.SelectMany(fixture => fixture.MatchIds).Distinct().ToArray();

        foreach (var fixtureId in fixtureIds)
        {
            RemoveSwissRoundFixture(fixtureId, clock);
        }

        _matchdays.Remove(matchday);
        Raise(new StageMatchdayRemoved(Id, matchday.Id, clock));
        RemoveSwissByeForRound(roundNumber);

        return matchIds;
    }

    /// <summary>
    /// Clears Swiss Kind settings and bye history (Structure reconfigure). Draft/Ready only.
    /// </summary>
    public void ClearSwissConfiguration()
    {
        EnsureStructureMutable();
        _swissByeHistory.Clear();
        SwissSettings = null;
    }

    private void EnsureSwissCompositionAllowed()
    {
        if (_groups.Count > 0 || _rounds.Count > 0 || _slots.Count > 0)
        {
            throw new DomainException(
                "Swiss settings require Matchdays-only composition (no Groups, Rounds, or Slots).",
                StageErrorCodes.InvalidComposition);
        }
    }

    private void EnsureNotSwiss(string composition)
    {
        if (!IsSwiss)
        {
            return;
        }

        throw new DomainException(
            $"{composition} cannot be combined with Swiss settings.",
            StageErrorCodes.InvalidComposition);
    }

    private void EnsureSwissByeMutable()
    {
        if (Status is StageStatus.Completed)
        {
            throw new DomainException(
                $"Swiss bye cannot be recorded when status is '{Status}'.",
                StageErrorCodes.InvalidTransition);
        }
    }

    private void RemoveSwissRoundFixture(FixtureId fixtureId, IClock clock)
    {
        EnsureSwissProgressiveMutable();

        var fixture = GetFixture(fixtureId);
        var matchIds = fixture.MatchIds.ToArray();
        ClearMatchPlacements(matchIds);

        if (!_matchdays.Any(matchday => matchday.RemoveFixture(fixtureId)))
        {
            throw new DomainException(
                $"Fixture '{fixtureId}' was not found on a matchday.",
                StageErrorCodes.FixtureNotFound);
        }

        Raise(new StageFixtureRemoved(Id, fixtureId, clock));
    }

    private void RemoveSwissByeForRound(int roundNumber)
    {
        EnsureSwissProgressiveMutable();
        var index = _swissByeHistory.FindIndex(bye => bye.RoundIndex == roundNumber);
        if (index >= 0)
        {
            _swissByeHistory.RemoveAt(index);
        }
    }

    /// <summary>
    /// Swiss progressive round materialization: Draft/Ready/Running, not Suspended/Completed.
    /// Does not call <see cref="EnsureStructureMutable"/> (StructureLocked stays for non-Swiss ops).
    /// </summary>
    private void EnsureSwissProgressiveMutable()
    {
        if (!IsSwiss)
        {
            throw new DomainException(
                "Swiss progressive round APIs require Swiss settings.",
                StageErrorCodes.SwissSettingsInvalid);
        }

        if (Status is StageStatus.Suspended or StageStatus.Completed)
        {
            throw new DomainException(
                $"Swiss round cannot be materialized when status is '{Status}'.",
                StageErrorCodes.InvalidTransition);
        }
    }
}
