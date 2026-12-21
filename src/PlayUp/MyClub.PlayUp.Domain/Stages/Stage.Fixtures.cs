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
        string? bracketPairKey = null) =>
        AddFixtureOnRoundInternal(roundId, clock, slotAKey, slotBKey, bracketPairKey, false);

    /// <inheritdoc cref="AddFixture(RoundId, IClock, string?, string?, string?)" />
    public Fixture AddFixtureForMatchProduction(
        RoundId roundId,
        IClock clock,
        string? slotAKey = null,
        string? slotBKey = null,
        string? bracketPairKey = null) =>
        AddFixtureOnRoundInternal(roundId, clock, slotAKey, slotBKey, bracketPairKey, true);

    private Fixture AddFixtureOnRoundInternal(
        RoundId roundId,
        IClock clock,
        string? slotAKey,
        string? slotBKey,
        string? bracketPairKey,
        bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionAddAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);

        EnsureSlotKeysExist(slotAKey, slotBKey);
        EnsureFixtureBracketPairBinding(slotAKey, slotBKey, bracketPairKey);
        var fixture = new Fixture(FixtureId.New(), slotAKey, slotBKey, bracketPairKey);
        round.AddFixture(fixture);
        InvalidateLookupCaches();
        Raise(new StageFixtureAdded(Id, fixture.Id, clock));
        return fixture;
    }

    /// <summary>
    /// Adds a fixture under a matchday.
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
        string? bracketPairKey = null) =>
        AddFixtureOnMatchdayInternal(matchdayId, clock, slotAKey, slotBKey, bracketPairKey, false);

    /// <inheritdoc cref="AddFixture(MatchdayId, IClock, string?, string?, string?)" />
    public Fixture AddFixtureForMatchProduction(
        MatchdayId matchdayId,
        IClock clock,
        string? slotAKey = null,
        string? slotBKey = null,
        string? bracketPairKey = null) =>
        AddFixtureOnMatchdayInternal(matchdayId, clock, slotAKey, slotBKey, bracketPairKey, true);

    private Fixture AddFixtureOnMatchdayInternal(
        MatchdayId matchdayId,
        IClock clock,
        string? slotAKey,
        string? slotBKey,
        string? bracketPairKey,
        bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionAddAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var matchday = _matchdays.FirstOrDefault(m => m.Id.Equals(matchdayId))
                       ?? throw new DomainException(
                           $"Matchday '{matchdayId}' was not found.",
                           StageErrorCodes.MatchdayNotFound);

        EnsureSlotKeysExist(slotAKey, slotBKey);
        EnsureFixtureBracketPairBinding(slotAKey, slotBKey, bracketPairKey);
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
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveFixture(FixtureId fixtureId, IClock clock) =>
        RemoveFixtureInternal(fixtureId, clock, false);

    /// <summary>
    /// Removes a fixture while dematerializing matches (Ready or Draft).
    /// </summary>
    public void RemoveFixtureForMatchProduction(FixtureId fixtureId, IClock clock) =>
        RemoveFixtureInternal(fixtureId, clock, true);

    private void RemoveFixtureInternal(FixtureId fixtureId, IClock clock, bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionRemoveAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var fixture = GetFixture(fixtureId);
        var matchIds = fixture.MatchIds.ToArray();

        if (_rounds.Any(round => round.RemoveFixture(fixtureId)))
        {
            ClearMatchPlacements(matchIds);
            InvalidateLookupCaches();
            Raise(new StageFixtureRemoved(Id, fixtureId, clock));
            return;
        }

        if (!_matchdays.Any(matchday => matchday.RemoveFixture(fixtureId))) return;
        ClearMatchPlacements(matchIds);
        InvalidateLookupCaches();
        Raise(new StageFixtureRemoved(Id, fixtureId, clock));
    }

    /// <summary>
    /// Attaches a match identity to a fixture with an explicit leg index.
    /// No-op when already on that fixture.
    /// Application validates that the match belongs to this stage (<c>Match.StageId</c>).
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="matchId">The match identity.</param>
    /// <param name="legIndex">1-based confrontation leg index.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void AttachMatch(FixtureId fixtureId, MatchId matchId, int legIndex, IClock clock) =>
        AttachMatchInternal(fixtureId, matchId, legIndex, clock, false);

    /// <summary>
    /// Attaches a match while materializing (Ready or Draft).
    /// </summary>
    public void AttachMatchForMatchProduction(
        FixtureId fixtureId,
        MatchId matchId,
        int legIndex,
        IClock clock) =>
        AttachMatchInternal(fixtureId, matchId, legIndex, clock, true);

    private void AttachMatchInternal(
        FixtureId fixtureId,
        MatchId matchId,
        int legIndex,
        IClock clock,
        bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionAddAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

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
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="matchId">The match identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void DetachMatch(FixtureId fixtureId, MatchId matchId, IClock clock) =>
        DetachMatchInternal(fixtureId, matchId, clock, false);

    /// <summary>
    /// Detaches a match while adjusting materialization (Ready or Draft).
    /// </summary>
    public void DetachMatchForMatchProduction(FixtureId fixtureId, MatchId matchId, IClock clock) =>
        DetachMatchInternal(fixtureId, matchId, clock, true);

    private void DetachMatchInternal(
        FixtureId fixtureId,
        MatchId matchId,
        IClock clock,
        bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionRemoveAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var fixture = GetFixture(fixtureId);
        if (!fixture.Contains(matchId))
        {
            throw new DomainException(
                $"Match '{matchId}' is not attached to fixture '{fixtureId}'.",
                StageErrorCodes.MatchNotAttached);
        }

        fixture.DetachMatch(matchId);
        ClearMatchPlacement(matchId);
        InvalidateLookupCaches();
        Raise(new StageMatchDetached(Id, fixtureId, matchId, clock));
    }

    /// <summary>
    /// Materializes calendar placements from a successful schedule resolution.
    /// Prefights all invariants, then upserts <paramref name="targets" /> atomically.
    /// Placements outside <paramref name="targets" /> (Fixed) are left unchanged;
    /// if present in <paramref name="placements" /> they must match the current Stage state.
    /// Idempotent when the same target placements are reapplied.
    /// Does not re-run scheduling constraints (authority remains <c>ScheduleGenerator</c>).
    /// </summary>
    /// <param name="placements">Assignments from a Success schedule (typically Fixed ∪ Targets).</param>
    /// <param name="targets">Match identities authorized for write/replace.</param>
    public void ApplyMatchPlacements(
        IReadOnlyList<MatchPlacement> placements,
        IReadOnlyList<MatchId> targets)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(targets);

        if (targets.Distinct().Count() != targets.Count)
        {
            throw new DomainException(
                "Target match identities cannot contain duplicates.",
                StageErrorCodes.MatchPlacementInvalid);
        }

        if (placements.Select(p => p.MatchId).Distinct().Count() != placements.Count)
        {
            throw new DomainException(
                "Schedule placements must have unique match identities.",
                StageErrorCodes.MatchPlacementInvalid);
        }

        var byMatchId = placements.ToDictionary(p => p.MatchId);
        var targetSet = targets.ToHashSet();

        foreach (var targetId in targets)
        {
            if (!byMatchId.ContainsKey(targetId))
            {
                throw new DomainException(
                    $"Target match '{targetId}' is missing from the schedule placements.",
                    StageErrorCodes.MatchPlacementInvalid);
            }

            if (!HasMatch(targetId))
            {
                throw new DomainException(
                    $"Match '{targetId}' is not attached to this stage.",
                    StageErrorCodes.MatchPlacementInvalid);
            }
        }

        foreach (var placement in placements)
        {
            if (targetSet.Contains(placement.MatchId))
            {
                continue;
            }

            // Fixed claim inside the schedule payload.
            if (!HasMatch(placement.MatchId))
            {
                throw new DomainException(
                    $"Fixed match '{placement.MatchId}' is not attached to this stage.",
                    StageErrorCodes.MatchPlacementInvalid);
            }

            var current = FindMatchPlacement(placement.MatchId);
            if (current is null
                || current.Start != placement.Start
                || !current.ResourceId.Equals(placement.ResourceId))
            {
                throw new DomainException(
                    $"Fixed placement for match '{placement.MatchId}' diverges from the stage.",
                    StageErrorCodes.MatchPlacementInvalid);
            }
        }

        foreach (var targetId in targets)
        {
            UpsertMatchPlacement(byMatchId[targetId]);
        }
    }

    /// <summary>
    /// Tries to get the materialized placement for a match.
    /// </summary>
    public bool TryGetMatchPlacement(MatchId matchId, out MatchPlacement placement)
    {
        var found = FindMatchPlacement(matchId);
        if (found is null)
        {
            placement = null!;
            return false;
        }

        placement = found;
        return true;
    }

    private MatchPlacement? FindMatchPlacement(MatchId matchId) =>
        MatchPlacementByMatchId.TryGetValue(matchId, out var placement) ? placement : null;

    private void UpsertMatchPlacement(MatchPlacement placement)
    {
        var index = _matchPlacements.FindIndex(p => p.MatchId.Equals(placement.MatchId));
        if (index < 0)
        {
            _matchPlacements.Add(placement);
        }
        else
        {
            _matchPlacements[index] = placement;
        }

        InvalidateLookupCaches();
    }

    private void ClearMatchPlacement(MatchId matchId)
    {
        var index = _matchPlacements.FindIndex(p => p.MatchId.Equals(matchId));
        if (index >= 0)
        {
            _matchPlacements.RemoveAt(index);
            InvalidateLookupCaches();
        }
    }

    private void ClearMatchPlacements(IEnumerable<MatchId> matchIds)
    {
        foreach (var matchId in matchIds)
        {
            ClearMatchPlacement(matchId);
        }
    }
}
