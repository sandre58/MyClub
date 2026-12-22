// -----------------------------------------------------------------------
// <copyright file="Stage.Fixtures.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Adds a fixture under a round.
    /// Governed by <see cref="StageCapabilities.CanProduceMatches"/>.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="slotAKey">Optional bracket slot A.</param>
    /// <param name="slotBKey">Optional bracket slot B.</param>
    /// <param name="bracketPairKey">Optional structural bracket pair key.</param>
    /// <returns>The created fixture.</returns>
    public Fixture AddFixture(
        RoundId roundId,
        IClock clock,
        string? slotAKey = null,
        string? slotBKey = null,
        string? bracketPairKey = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureMatchProductionAddAllowed();

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);

        BindNewFixtureKeys(slotAKey, slotBKey, bracketPairKey);
        var fixture = new Fixture(FixtureId.New(), slotAKey, slotBKey, bracketPairKey);
        round.AddFixture(fixture);
        InvalidateLookupCaches();
        Raise(new StageFixtureAdded(Id, fixture.Id, clock));
        return fixture;
    }

    /// <summary>
    /// Adds a fixture under a matchday.
    /// Governed by <see cref="StageCapabilities.CanProduceMatches"/>.
    /// </summary>
    /// <param name="matchdayId">The matchday identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="slotAKey">Optional bracket slot A.</param>
    /// <param name="slotBKey">Optional bracket slot B.</param>
    /// <param name="bracketPairKey">Optional structural bracket pair key.</param>
    /// <returns>The created fixture.</returns>
    public Fixture AddFixture(
        MatchdayId matchdayId,
        IClock clock,
        string? slotAKey = null,
        string? slotBKey = null,
        string? bracketPairKey = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureMatchProductionAddAllowed();

        var matchday = _matchdays.FirstOrDefault(m => m.Id.Equals(matchdayId))
                       ?? throw new DomainException(
                           $"Matchday '{matchdayId}' was not found.",
                           StageErrorCodes.MatchdayNotFound);

        BindNewFixtureKeys(slotAKey, slotBKey, bracketPairKey);
        var fixture = new Fixture(FixtureId.New(), slotAKey, slotBKey, bracketPairKey);
        matchday.AddFixture(fixture);
        InvalidateLookupCaches();
        Raise(new StageFixtureAdded(Id, fixture.Id, clock));
        return fixture;
    }

    /// <summary>
    /// Binds or clears bracket slot keys on a fixture.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="slotAKey">Optional bracket slot A.</param>
    /// <param name="slotBKey">Optional bracket slot B.</param>
    public void ReplaceFixtureSlots(FixtureId fixtureId, string? slotAKey, string? slotBKey)
    {
        EnsureStructureMutable();

        var fixture = GetFixture(fixtureId);
        EnsureSlotKeysExist(slotAKey, slotBKey);
        fixture.BindSlots(slotAKey, slotBKey);
    }

    /// <summary>
    /// Removes a fixture from the stage.
    /// Governed by <see cref="StageCapabilities.CanRemoveMatchProduction"/>.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>Match identities attached to the removed fixture; the caller clears their placements.</returns>
    public IReadOnlyList<MatchId> RemoveFixture(FixtureId fixtureId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureMatchProductionRemoveAllowed();

        var fixture = GetFixture(fixtureId);
        var matchIds = fixture.MatchIds.ToArray();

        if (_rounds.Any(round => round.RemoveFixture(fixtureId)))
        {
            InvalidateLookupCaches();
            Raise(new StageFixtureRemoved(Id, fixtureId, clock));
            return matchIds;
        }

        if (!_matchdays.Any(matchday => matchday.RemoveFixture(fixtureId))) return [];
        InvalidateLookupCaches();
        Raise(new StageFixtureRemoved(Id, fixtureId, clock));
        return matchIds;
    }

    /// <summary>
    /// Attaches a match identity to a fixture with an explicit leg index.
    /// No-op when already on that fixture.
    /// Application validates that the match belongs to this stage (<c>Match.StageId</c>).
    /// Governed by <see cref="StageCapabilities.CanProduceMatches"/>.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="matchId">The match identity.</param>
    /// <param name="legIndex">1-based confrontation leg index.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void AttachMatch(FixtureId fixtureId, MatchId matchId, int legIndex, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureMatchProductionAddAllowed();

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
        InvalidateLookupCaches();
        Raise(new StageMatchAttached(Id, fixtureId, matchId, legIndex, clock));
    }

    /// <summary>
    /// Detaches a match identity from a fixture.
    /// Governed by <see cref="StageCapabilities.CanRemoveMatchProduction"/>.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="matchId">The match identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void DetachMatch(FixtureId fixtureId, MatchId matchId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureMatchProductionRemoveAllowed();

        var fixture = GetFixture(fixtureId);
        if (!fixture.Contains(matchId))
        {
            throw new DomainException(
                $"Match '{matchId}' is not attached to fixture '{fixtureId}'.",
                StageErrorCodes.MatchNotAttached);
        }

        fixture.DetachMatch(matchId);
        InvalidateLookupCaches();
        Raise(new StageMatchDetached(Id, fixtureId, matchId, clock));
    }

    /// <summary>
    /// Swiss fixtures may omit slot and pair keys when the pairing is not an entry-round bracket pair.
    /// </summary>
    private void BindNewFixtureKeys(string? slotAKey, string? slotBKey, string? bracketPairKey)
    {
        if (IsSwiss && slotAKey is null && slotBKey is null && bracketPairKey is null)
        {
            return;
        }

        EnsureSlotKeysExist(slotAKey, slotBKey);
        EnsureFixtureBracketPairBinding(slotAKey, slotBKey, bracketPairKey);
    }
}
