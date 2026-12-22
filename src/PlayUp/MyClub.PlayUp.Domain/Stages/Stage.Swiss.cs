// -----------------------------------------------------------------------
// <copyright file="Stage.Swiss.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Enables or updates Swiss Kind settings. Pass <see langword="null" /> to clear when history is empty.
    /// A team count that differs from one already stored is refused: only structure rebuild may change it.
    /// A null incoming team count keeps the stored one. The first stored team count builds cases S1–SN and pairs P1–Pk.
    /// </summary>
    /// <param name="settings">Swiss settings, or <see langword="null" /> to clear.</param>
    /// <param name="entryRules">When set, N must fit the competition maximum.</param>
    public void SetSwissSettings(SwissSettings? settings, EntryRules? entryRules = null)
    {
        EnsureStructureMutable();

        if (settings?.TeamCount is { } requested && entryRules is not null)
        {
            entryRules.EnsureSwissTeamCountFits(requested);
        }

        if (settings is not null && settings.TeamCount is null && SwissSettings?.TeamCount is { } kept)
        {
            settings = new SwissSettings(settings.RoundCount, kept);
        }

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

            ClearSwissEntryRoundStorage();
            SwissSettings = null;
            return;
        }

        if (SwissSettings?.TeamCount is { } current && settings.TeamCount != current)
        {
            throw new DomainException(
                "Swiss team count can only change by rebuilding the structure.",
                StageErrorCodes.StructureLocked);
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

        if (settings.TeamCount is { } teamCount)
        {
            EnsureSwissEntryRoundAccepts(teamCount);
        }

        SwissSettings = settings;
        if (settings.TeamCount is { } installed)
        {
            InstallSwissEntryRound(installed, null, null);
        }
    }

    /// <summary>
    /// Stores N and builds cases S1–SN and pairs P1–Pk on a stage that is already Swiss.
    /// Draft or Ready. A different stored N is refused.
    /// </summary>
    /// <param name="teamCount">Team count N.</param>
    /// <param name="occupants">Case key to entry. Omitted keys stay empty. Null leaves every occupant untouched.</param>
    /// <param name="fixtureLinks">Fixtures to bind to pair keys. Null leaves fixture keys untouched.</param>
    public void InstallSwissEntryRound(
        int teamCount,
        IReadOnlyDictionary<string, EntryId>? occupants,
        IReadOnlyList<SwissEntryRoundFixtureLink>? fixtureLinks)
    {
        if (SwissSettings is null)
        {
            throw new DomainException(
                "Swiss entry round requires Swiss settings.",
                StageErrorCodes.SwissSettingsInvalid);
        }

        EnsureOperationalExitRulesMutable();
        InstallSwissEntryRoundCore(teamCount, occupants, fixtureLinks);
    }

    /// <summary>
    /// Fills the entry round on a Swiss phase that already exists, in any status.
    /// Startup repair only. Organizer edits use <see cref="InstallSwissEntryRound"/>.
    /// </summary>
    /// <param name="teamCount">Team count N.</param>
    /// <param name="occupants">Case key to entry. Omitted keys stay empty. Null leaves every occupant untouched.</param>
    /// <param name="fixtureLinks">Fixtures to bind to pair keys. Null leaves fixture keys untouched.</param>
    internal void InstallSwissEntryRoundForExistingPhase(
        int teamCount,
        IReadOnlyDictionary<string, EntryId>? occupants,
        IReadOnlyList<SwissEntryRoundFixtureLink>? fixtureLinks) =>
        InstallSwissEntryRoundCore(teamCount, occupants, fixtureLinks);

    private void InstallSwissEntryRoundCore(
        int teamCount,
        IReadOnlyDictionary<string, EntryId>? occupants,
        IReadOnlyList<SwissEntryRoundFixtureLink>? fixtureLinks)
    {
        var settings = SwissSettings
                       ?? throw new DomainException(
                           "Swiss entry round requires Swiss settings.",
                           StageErrorCodes.SwissSettingsInvalid);

        _ = new SwissSettings(settings.RoundCount, teamCount);
        if (settings.TeamCount is { } current && current != teamCount)
        {
            throw new DomainException(
                "Swiss team count can only change by rebuilding the structure.",
                StageErrorCodes.StructureLocked);
        }

        var plan = SwissEntryRoundMaterializer.Plan(teamCount);
        EnsureSwissEntryRoundInstallAllowed(plan, occupants, fixtureLinks);
        ApplySwissEntryRoundInstall(plan, settings, teamCount, occupants, fixtureLinks);
    }

    /// <summary>
    /// Copies the persisted team-count column onto <see cref="SwissSettings"/> after load.
    /// </summary>
    /// <param name="teamCount">Column value. Null leaves a round-count-only setting unchanged.</param>
    internal void RehydrateSwissTeamCount(int? teamCount)
    {
        if (SwissSettings is null || SwissSettings.TeamCount == teamCount)
        {
            return;
        }

        SwissSettings = new SwissSettings(SwissSettings.RoundCount, teamCount);
    }

    /// <summary>
    /// Records the round-1 bye from the orphan case once every entry-round pair has a match
    /// and that case is occupied. No-op when N is even, the bye already exists, or a pair is still open.
    /// </summary>
    public void TryRecordSwissRoundOneBye()
    {
        if (!IsSwiss || SwissSettings?.TeamCount is not { } teamCount || teamCount % 2 == 0)
        {
            return;
        }

        var shape = GetEntryRoundShape();
        if (shape.OrphanSlotKey is not { } orphan
            || _swissByeHistory.Any(bye => bye.RoundIndex == 1)
            || shape.Pairs.Count == 0
            || shape.Pairs.Any(pair =>
                FindFixtureByBracketPairKey(pair.PairKey) is not { Attachments.Count: > 0 }))
        {
            return;
        }

        if (FindSlot(orphan)?.EntryId is not { } entryId)
        {
            return;
        }

        RecordSwissBye(1, entryId);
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

        var fixture = new Fixture(FixtureId.New());
        matchday.AddFixture(fixture);
        InvalidateLookupCaches();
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
        InvalidateLookupCaches();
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
    /// Clears Swiss Kind settings and bye history during structure reconfigure.
    /// Draft only (<see cref="StageCapabilities.CanEditStructure"/>).
    /// </summary>
    public void ClearSwissConfiguration()
    {
        EnsureStructureMutable();
        _swissByeHistory.Clear();
        ClearSwissEntryRoundStorage();
        SwissSettings = null;
    }

    private void EnsureSwissCompositionAllowed()
    {
        if (_groups.Count > 0 || _rounds.Count > 0)
        {
            throw new DomainException(
                "Swiss settings require Matchdays-only composition (no Groups or Rounds).",
                StageErrorCodes.InvalidComposition);
        }
    }

    private void EnsureSwissEntryRoundInstallAllowed(
        SwissEntryRoundTopology plan,
        IReadOnlyDictionary<string, EntryId>? occupants,
        IReadOnlyList<SwissEntryRoundFixtureLink>? fixtureLinks)
    {
        EnsureSwissEntryRoundAccepts(plan.SlotKeys, plan.BracketPairs);

        if (occupants is not null)
        {
            var seen = new HashSet<EntryId>();
            foreach (var (slotKey, entryId) in occupants)
            {
                if (!plan.SlotKeys.Contains(slotKey, StringComparer.Ordinal))
                {
                    throw StageErrors.SlotNotFound(slotKey);
                }

                if (!seen.Add(entryId))
                {
                    throw new DomainException(
                        "An entry cannot occupy two Swiss cases.",
                        StageErrorCodes.DuplicateEntry);
                }

                if (FindSlot(slotKey)?.EntryId is { } existing && !existing.Equals(entryId))
                {
                    throw new DomainException(
                        $"Slot '{slotKey}' is occupied by '{existing}' and cannot receive '{entryId}'.",
                        StageErrorCodes.SlotFeedConflict);
                }
            }
        }

        if (fixtureLinks is null)
        {
            return;
        }

        foreach (var link in fixtureLinks)
        {
            var fixture = GetFixture(link.FixtureId);
            var pairKey = PairKey.Create(link.PairKey).Value;
            if (fixture.BracketPairKey is not null
                && !string.Equals(fixture.BracketPairKey, pairKey, StringComparison.Ordinal))
            {
                throw new DomainException(
                    $"Fixture '{link.FixtureId}' is already bound to pair '{fixture.BracketPairKey}'.",
                    StageErrorCodes.SwissSettingsInvalid);
            }
        }
    }

    private void ApplySwissEntryRoundInstall(
        SwissEntryRoundTopology plan,
        SwissSettings settings,
        int teamCount,
        IReadOnlyDictionary<string, EntryId>? occupants,
        IReadOnlyList<SwissEntryRoundFixtureLink>? fixtureLinks)
    {
        if (settings.TeamCount is null)
        {
            SwissSettings = new SwissSettings(settings.RoundCount, teamCount);
        }

        var structureMutated = false;
        foreach (var slotKey in plan.SlotKeys)
        {
            var slot = FindSlot(slotKey);
            if (slot is null)
            {
                slot = new Slot(slotKey);
                _slots.Add(slot);
                structureMutated = true;
            }

            if (occupants is null || !occupants.TryGetValue(slotKey, out var entryId))
            {
                continue;
            }

            if (slot.EntryId is null || !slot.EntryId.Value.Equals(entryId))
            {
                slot.SetEntry(entryId);
                structureMutated = true;
            }
        }

        if (_bracketPairs.Count == 0)
        {
            _bracketPairs.AddRange(plan.BracketPairs);
            structureMutated = true;
        }

        if (fixtureLinks is not null)
        {
            foreach (var link in fixtureLinks)
            {
                var fixture = GetFixture(link.FixtureId);
                var pairKey = PairKey.Create(link.PairKey).Value;
                if (fixture.BracketPairKey is null)
                {
                    fixture.BindBracketPair(pairKey);
                    structureMutated = true;
                }
            }
        }

        if (structureMutated)
        {
            InvalidateLookupCaches();
        }
    }

    private void EnsureSwissEntryRoundAccepts(int teamCount)
    {
        var slotKeys = Enumerable.Range(1, teamCount).Select(SwissEntryRound.SlotKey).ToArray();
        var expectedPairs = _bracketPairs.Count == 0
            ? BracketPair.CreateEntryRoundPairs(
                Enumerable.Range(1, SwissEntryRound.PairCount(teamCount) * 2)
                    .Select(SwissEntryRound.SlotKey)
                    .ToArray())
            : _bracketPairs;
        EnsureSwissEntryRoundAccepts(slotKeys, expectedPairs);
    }

    private void EnsureSwissEntryRoundAccepts(
        IReadOnlyList<string> slotKeys,
        IReadOnlyList<BracketPair> expectedWhenEmpty)
    {
        var slotKeySet = slotKeys.ToHashSet(StringComparer.Ordinal);
        if (_slots.Any(slot => !slotKeySet.Contains(slot.SlotKey)))
        {
            throw new DomainException(
                "Swiss entry-round cases cannot be built while other slots exist.",
                StageErrorCodes.InvalidComposition);
        }

        var pairCount = slotKeys.Count / 2;
        if (_bracketPairs.Count == 0)
        {
            return;
        }

        if (_bracketPairs.Count != pairCount)
        {
            throw new DomainException(
                "Swiss entry-round pairs do not match the team count.",
                StageErrorCodes.InvalidComposition);
        }

        for (var index = 0; index < expectedWhenEmpty.Count; index++)
        {
            var actual = _bracketPairs[index];
            var pair = expectedWhenEmpty[index];
            if (!string.Equals(actual.PairKey, pair.PairKey, StringComparison.Ordinal)
                || !string.Equals(actual.SlotAKey, pair.SlotAKey, StringComparison.Ordinal)
                || !string.Equals(actual.SlotBKey, pair.SlotBKey, StringComparison.Ordinal))
            {
                throw new DomainException(
                    "Swiss entry-round pairs do not match the team count.",
                    StageErrorCodes.InvalidComposition);
            }
        }
    }

    private void ClearSwissEntryRoundStorage()
    {
        _slots.Clear();
        _bracketPairs.Clear();
        _directAssignments.Clear();
        InvalidateLookupCaches();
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
        if (Capabilities.CanRecordSwissBye)
        {
            return;
        }

        // A non-Swiss stage that is not completed reports SwissByeInvalid from the caller.
        // Completed refuses with SwissByeLocked whether or not the stage is Swiss.
        if (!IsSwiss && Status is not StageStatus.Completed)
        {
            return;
        }

        throw new DomainException(
            $"Swiss bye cannot be recorded when status is '{Status}'.",
            StageErrorCodes.SwissByeLocked);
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

        InvalidateLookupCaches();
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
    /// Swiss progressive round materialization: Draft, Ready, or Running.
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

        if (Capabilities.CanMaterializeSwissRound)
        {
            return;
        }

        throw new DomainException(
            $"Swiss round cannot be materialized when status is '{Status}'.",
            StageErrorCodes.SwissRoundLocked);
    }
}
