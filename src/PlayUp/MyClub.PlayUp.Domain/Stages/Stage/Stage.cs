// -----------------------------------------------------------------------
// <copyright file="Stage.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Aggregate root for a competition phase: lifecycle, structure, and materialized regulation.
/// </summary>
[DebuggerDisplay("{Name} ({Status})")]
public sealed partial class Stage : AggregateRoot<StageId>
{
    private static readonly IReadOnlyDictionary<RoundId, TieFormat?> EmptyRoundTieEdits =
        new Dictionary<RoundId, TieFormat?>();

    private readonly List<CompositionEntry> _manualEntries = [];
    private readonly List<BracketPair> _bracketPairs = [];
    private readonly List<CompositionEntry> _compositionEntries = [];
    private readonly List<DirectAssignment> _directAssignments = [];
    private readonly List<FormPathResolution> _formPathResolutions = [];
    private readonly List<GroupResolutionProvenance> _groupResolutionProvenances = [];
    private readonly List<Group> _groups = [];

    private readonly List<Matchday> _matchdays = [];
    private readonly List<Round> _rounds = [];
    private readonly List<Slot> _slots = [];
    private readonly List<SwissBye> _swissByeHistory = [];

    private Stage(
        StageId id,
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        DefaultsBinding defaultsBinding)
        : base(id)
    {
        CompetitionId = competitionId;
        Name = name;
        Regulation = regulation;
        DefaultsBinding = defaultsBinding;
        Status = StageStatus.Draft;
        MatchGenerationFormat = MatchGenerationFormat.SingleRoundRobin;
    }

    /// <summary>
    /// Gets the owning competition identity (immutable).
    /// </summary>
    public CompetitionId CompetitionId { get; }

    /// <summary>
    /// Gets the stage name.
    /// </summary>
    public StageName Name { get; private set; }

    /// <summary>
    /// Gets the materialized stage regulation (independent from the competition regulation).
    /// </summary>
    public StageRegulation Regulation { get; private set; }

    /// <summary>
    /// Gets which heritable regulation parts still follow Competition defaults.
    /// </summary>
    public DefaultsBinding DefaultsBinding { get; private set; }

    /// <summary>
    /// Gets the stage lifecycle status.
    /// </summary>
    public StageStatus Status { get; private set; }

    /// <summary>
    /// Gets the lifecycle capabilities for the current status and topology.
    /// Pure query; does not throw.
    /// </summary>
    public StageCapabilities Capabilities =>
        StageCapabilities.For(Status, CupShape is not null || IsSwiss, IsSwiss);

    /// <summary>
    /// Gets how Championship / Groups matches are generated for this stage.
    /// </summary>
    /// <remarks>
    /// Cup and Swiss materialization ignore this value. Default is
    /// <see cref="MatchGenerationFormat.SingleRoundRobin"/>.
    /// </remarks>
    public MatchGenerationFormat MatchGenerationFormat { get; private set; }

    /// <summary>
    /// Gets Swiss Kind settings when this stage is Swiss; otherwise <see langword="null" />.
    /// </summary>
    public SwissSettings? SwissSettings { get; private set; }

    /// <summary>
    /// Gets the persisted multi-round cup tree definition when this cup phase was born as a tree; otherwise
    /// <see langword="null" />.
    /// </summary>
    public CupShape? CupShape { get; private set; }

    /// <summary>
    /// Gets a value indicating whether this cup phase carries a persisted multi-round tree shape.
    /// </summary>
    public bool HasCupShape => CupShape is not null;

    /// <summary>
    /// Gets the shared group capacity when every group has the same <see cref="Group.Capacity"/>;
    /// otherwise <see langword="null" /> (no groups, or heterogeneous capacities).
    /// </summary>
    public int? UniformGroupCapacity
    {
        get
        {
            if (_groups.Count == 0)
            {
                return null;
            }

            var first = _groups[0].Capacity;
            return _groups.TrueForAll(group => group.Capacity == first) ? first : null;
        }
    }

    /// <summary>
    /// Gets Places N for a Groups stage: the sum of each group's <see cref="Group.Capacity"/>.
    /// </summary>
    public int TotalGroupCapacity => _groups.Sum(group => group.Capacity);

    /// <summary>
    /// Gets a value indicating whether this stage is configured as Swiss Kind.
    /// </summary>
    public bool IsSwiss => SwissSettings is not null;

    /// <summary>
    /// Gets the groups in this stage.
    /// </summary>
    public IReadOnlyList<Group> Groups => _groups.AsReadOnly();

    /// <summary>
    /// Gets the rounds in this stage.
    /// </summary>
    public IReadOnlyList<Round> Rounds => _rounds.AsReadOnly();

    /// <summary>
    /// Gets the matchdays in this stage.
    /// </summary>
    public IReadOnlyList<Matchday> Matchdays => _matchdays.AsReadOnly();

    /// <summary>
    /// Gets the positional slots in this stage.
    /// </summary>
    public IReadOnlyList<Slot> Slots => _slots.AsReadOnly();

    /// <summary>
    /// Gets the structural Cup confrontation potentials (distinct from materialized fixtures).
    /// </summary>
    public IReadOnlyList<BracketPair> BracketPairs => _bracketPairs.AsReadOnly();

    /// <summary>
    /// Gets the direct slot assignments (configuration feeds).
    /// </summary>
    public IReadOnlyList<DirectAssignment> DirectAssignments => _directAssignments.AsReadOnly();

    /// <summary>
    /// Gets the manual entries set (manual population producers). Not runtime membership.
    /// </summary>
    public IReadOnlyList<CompositionEntry> ManualEntries => _manualEntries.AsReadOnly();

    /// <summary>
    /// Gets the runtime population membership (draw / live pool). Union of manual entries and Apply resolutions.
    /// </summary>
    public IReadOnlyList<CompositionEntry> CompositionEntries => _compositionEntries.AsReadOnly();

    /// <summary>
    /// Gets ForForm Apply provenances (path fingerprint → entry). Execution detail for Structure reads.
    /// </summary>
    public IReadOnlyList<FormPathResolution> FormPathResolutions => _formPathResolutions.AsReadOnly();

    /// <summary>
    /// Gets Qual/Prog Apply provenances for group memberships.
    /// </summary>
    public IReadOnlyList<GroupResolutionProvenance> GroupResolutionProvenances =>
        _groupResolutionProvenances.AsReadOnly();

    /// <summary>
    /// Gets recorded Swiss byes (pairing events — no Fixture/Match).
    /// </summary>
    public IReadOnlyList<SwissBye> SwissByeHistory => _swissByeHistory.AsReadOnly();

    private bool HasStructure => _groups.Count > 0 || _rounds.Count > 0 || _matchdays.Count > 0;

    /// <summary>
    /// Gets a value indicating whether this stage is a persisted multi-round cup tree.
    /// </summary>
    public bool IsMultiRoundCupTree => CupShape is { RoundCount: > 1 };

    /// <summary>
    /// Gets slot keys that accept draw, manual, or cross-phase placement (entry round only on multi-round trees).
    /// </summary>
    public IReadOnlyList<string> PlaceableSlotKeys =>
        !IsMultiRoundCupTree ? [.. Slots.Select(slot => slot.SlotKey)] : [.. Slots.Where(slot => IsCupEntryRoundSlot(slot.SlotKey)).Select(slot => slot.SlotKey)];

    /// <summary>
    /// Gets the structural place count exposed for hubs and draw metrics (entry round on multi-round trees).
    /// </summary>
    public int PlaceableSlotCount => !IsMultiRoundCupTree ? Slots.Count : CupShape!.EntrySlotCount;

    /// <summary>
    /// Creates a new stage in Draft status with a regulation materialized from the competition.
    /// </summary>
    /// <param name="competitionId">The owning competition identity.</param>
    /// <param name="name">The stage name.</param>
    /// <param name="competitionRegulation">The competition regulation to materialize from.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created stage.</returns>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        Regulation competitionRegulation,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        const bool classifying = true;
        return Create(
            competitionId,
            name,
            StageRegulation.MaterializeFrom(competitionRegulation),
            DefaultsBinding.AllBound(classifying),
            clock);
    }

    /// <summary>
    /// Creates a new stage in Draft status with a generated identity, materializing regulation from the competition.
    /// </summary>
    /// <param name="competitionId">The owning competition identity.</param>
    /// <param name="name">The stage name.</param>
    /// <param name="competitionRegulation">The competition regulation to materialize from.</param>
    /// <param name="id">The stage identity (must not be empty).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created stage.</returns>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        Regulation competitionRegulation,
        StageId id,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        const bool classifying = true;
        return Create(
            competitionId,
            name,
            StageRegulation.MaterializeFrom(competitionRegulation),
            DefaultsBinding.AllBound(classifying),
            id,
            clock);
    }

    /// <summary>
    /// Creates a new stage in Draft status with the given stage regulation (immutable, shared by reference).
    /// Binding defaults to all-bound for classifying capacity when standing is present.
    /// </summary>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        IClock clock) =>
        Create(
            competitionId,
            name,
            regulation,
            DefaultsBinding.AllBound(regulation.StandingRules is not null),
            StageId.New(),
            clock);

    /// <summary>
    /// Creates a new stage with an explicit defaults binding (MaterializeFrom + AllBound path).
    /// </summary>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        DefaultsBinding defaultsBinding,
        IClock clock) =>
        Create(competitionId, name, regulation, defaultsBinding, StageId.New(), clock);

    /// <summary>
    /// Creates a new stage in Draft status with an explicit identity and the given stage regulation.
    /// </summary>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        StageId id,
        IClock clock) =>
        Create(
            competitionId,
            name,
            regulation,
            DefaultsBinding.AllBound(regulation.StandingRules is not null),
            id,
            clock);

    /// <summary>
    /// Creates a new stage in Draft with explicit regulation and defaults binding.
    /// </summary>
    private static Stage Create(
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        DefaultsBinding defaultsBinding,
        StageId id,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(regulation);
        ArgumentNullException.ThrowIfNull(defaultsBinding);
        ArgumentNullException.ThrowIfNull(clock);

        var stage = new Stage(id, competitionId, name, regulation, defaultsBinding);
        stage.Raise(new StageCreated(stage.Id, competitionId, name.Value, clock));
        return stage;
    }

    /// <summary>
    /// Determines whether a round is present.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <returns><see langword="true" /> if present; otherwise, <see langword="false" />.</returns>
    public bool HasRound(RoundId roundId) => _rounds.Any(r => r.Id.Equals(roundId));

    /// <summary>
    /// Determines whether a matchday is present.
    /// </summary>
    /// <param name="matchdayId">The matchday identity.</param>
    /// <returns><see langword="true" /> if present; otherwise, <see langword="false" />.</returns>
    public bool HasMatchday(MatchdayId matchdayId) => _matchdays.Any(m => m.Id.Equals(matchdayId));

    /// <summary>
    /// Gets a fixture by identity.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <returns>The fixture.</returns>
    public Fixture GetFixture(FixtureId fixtureId) =>
        FindFixture(fixtureId)
        ?? throw new DomainException($"Fixture '{fixtureId}' was not found.", StageErrorCodes.FixtureNotFound);

    /// <summary>
    /// Finds a fixture by identity, if any.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <returns>The fixture, or <see langword="null" />.</returns>
    public Fixture? FindFixture(FixtureId fixtureId) =>
        _rounds.Select(r => r.FindFixture(fixtureId)).FirstOrDefault(f => f is not null)
        ?? _matchdays.Select(m => m.FindFixture(fixtureId)).FirstOrDefault(f => f is not null);

    /// <summary>
    /// Finds a fixture bound to the given structural <see cref="BracketPair"/> key, if any.
    /// </summary>
    /// <param name="pairKey">The persistent pair key (e.g. P1).</param>
    /// <returns>The fixture, or <see langword="null" />.</returns>
    public Fixture? FindFixtureByBracketPairKey(PairKey pairKey)
    {
        var key = PairKey.Create(pairKey).Value;
        return FixtureByBracketPairKey.GetValueOrDefault(key);
    }

    /// <summary>
    /// Finds the fixture that currently attaches <paramref name="matchId" />, if any.
    /// </summary>
    /// <param name="matchId">The match identity.</param>
    /// <returns>The fixture identity, or <see langword="null" />.</returns>
    public FixtureId? FindFixtureIdContainingMatch(MatchId matchId)
    {
        foreach (var fixture in EnumerateFixtures())
        {
            if (fixture.Contains(matchId))
            {
                return fixture.Id;
            }
        }

        return null;
    }

    /// <summary>
    /// Determines whether a fixture is present.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <returns><see langword="true" /> if present; otherwise, <see langword="false" />.</returns>
    public bool HasFixture(FixtureId fixtureId) => FindFixture(fixtureId) is not null;

    /// <summary>
    /// Determines whether a match identity is attached to any fixture in this stage.
    /// </summary>
    /// <param name="matchId">The match identity.</param>
    /// <returns><see langword="true" /> if attached; otherwise, <see langword="false" />.</returns>
    public bool HasMatch(MatchId matchId) => AttachedMatchIds.Contains(matchId);

    /// <summary>
    /// Whether the display name may be renamed (not when the phase is completed).
    /// </summary>
    public bool CanRenameDisplayName() => Capabilities.CanRenameDisplayName;

    /// <summary>
    /// Renames the stage. No-op when the normalized name is unchanged.
    /// </summary>
    /// <param name="name">The new name.</param>
    public void Rename(StageName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        EnsureDisplayNameMutable();

        if (Name.Equals(name))
        {
            return;
        }

        Name = name;
    }

    /// <summary>
    /// Sets how RR (matchday-based) matches are generated. No-op when unchanged.
    /// </summary>
    /// <remarks>
    /// Topology gate (not product format names): forbidden when Swiss or when knockout rounds exist.
    /// Allowed for unstructured Draft, Championship (matchdays), and Groups (+ matchdays).
    /// </remarks>
    /// <param name="format">The match generation format.</param>
    public void SetMatchGenerationFormat(MatchGenerationFormat format)
    {
        EnsureStructureMutable();

        if (MatchGenerationFormat == format)
        {
            return;
        }

        if (!Enum.IsDefined(format))
        {
            throw new DomainException(
                $"Unknown match generation format '{format}'.",
                StageErrorCodes.InvalidMatchGenerationFormat);
        }

        EnsureMatchGenerationFormatApplicable();
        MatchGenerationFormat = format;
    }

    private static void EnsurePermutation<TId>(IReadOnlyList<TId> ordered, IReadOnlyList<TId> current)
        where TId : notnull
    {
        if (ordered.Count != current.Count
            || ordered.Distinct().Count() != ordered.Count
            || ordered.Any(id => !current.Contains(id)))
        {
            throw new DomainException(
                "Order must be a permutation of the current identities.",
                StageErrorCodes.InvalidOrder);
        }
    }

    private void EnsureResolutionMutable()
    {
        if (Capabilities.CanEditResolution)
        {
            return;
        }

        throw new DomainException(
            $"Slot occupant cannot be resolved when status is '{Status}'.",
            StageErrorCodes.ResolutionLocked);
    }

    private void EnsureDisplayNameMutable()
    {
        if (Capabilities.CanRenameDisplayName)
        {
            return;
        }

        throw new DomainException(
            $"Display name cannot be renamed when status is '{Status}'.",
            StageErrorCodes.DisplayNameLocked);
    }

    internal void EnsureStructureMutable()
    {
        if (Capabilities.CanEditStructure)
        {
            return;
        }

        throw new DomainException(
            $"Structure cannot be modified when status is '{Status}'.",
            StageErrorCodes.StructureLocked);
    }

    internal void EnsureOperationalExitRulesMutable()
    {
        if (Capabilities.CanEditOperationalAuthoring)
        {
            return;
        }

        throw new DomainException(
            $"Operational structure authoring cannot be modified when status is '{Status}'.",
            StageErrorCodes.StructureLocked);
    }

    private bool StageHasAttachedMatch() =>
        _matchdays.SelectMany(matchday => matchday.Fixtures).Any(fixture => fixture.Attachments.Count > 0)
        || _rounds.SelectMany(round => round.Fixtures).Any(fixture => fixture.Attachments.Count > 0);

    private void EnsureCompositionWithdrawalAllowed(
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        if (_groups.All(group => !group.Contains(entryId)))
        {
            return;
        }

        if (HasQualificationOrProgressionGroupPlacement(entryId))
        {
            throw new DomainException(
                $"Cannot withdraw entry '{entryId}' from the composition: it is on a produced match, or its group placement comes from qualification or progression.",
                StageErrorCodes.CompositionWithdrawalGroupMembershipBlocked);
        }

        try
        {
            MaterializedOpponentCoherenceValidator.EnsureEntryNotBoundToAttachedMatch(
                this,
                entryId,
                materializedParticipants);
        }
        catch (DomainException exception) when (exception.Code == StageErrorCodes.MaterializedOpponentConflict)
        {
            throw new DomainException(
                $"Cannot withdraw entry '{entryId}' from the composition: it is on a produced match, or its group placement comes from qualification or progression.",
                StageErrorCodes.CompositionWithdrawalGroupMembershipBlocked);
        }
    }

    private void ClearMembershipOnWithdrawal(
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        EnsureCompositionWithdrawalAllowed(entryId, materializedParticipants);
        var owningGroup = _groups.FirstOrDefault(group => group.Contains(entryId));
        if (owningGroup is null)
        {
            return;
        }

        owningGroup.Remove(entryId);
        RemoveGroupResolutionProvenanceIfPresent(owningGroup.Id, entryId);
    }

    private bool HasQualificationOrProgressionGroupPlacement(EntryId entryId) =>
        _groupResolutionProvenances.Any(row =>
            row.EntryId.Equals(entryId)
            && row.ProvenanceKind is ResolutionProvenanceKind.Qualification
                or ResolutionProvenanceKind.Progression
            && _groups.Any(group => group.Id.Equals(row.GroupId) && group.Contains(entryId)));

    private void RemoveGroupResolutionProvenanceIfPresent(GroupId groupId, EntryId entryId) =>
        _groupResolutionProvenances.RemoveAll(row =>
            row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));

    /// <summary>
    /// Removes group membership without qualification/draw placement guards (hard membership shrink only).
    /// </summary>
    private void RemoveGroupMembershipIgnoringResolutionGuards(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var group = GetGroup(groupId);
        if (!group.Contains(entryId))
        {
            return;
        }

        MaterializedOpponentCoherenceValidator.EnsureEntryNotBoundToAttachedMatch(
            this,
            entryId,
            materializedParticipants);
        group.Remove(entryId);
        RemoveGroupResolutionProvenanceIfPresent(groupId, entryId);
    }

    /// <summary>
    /// Adds fixtures/matchdays and attaches matches during materialization.
    /// Registered cup trees may add while <see cref="StageStatus.Running"/>; removals stay Ready/Draft only.
    /// Swiss status refusal uses <see cref="StageErrorCodes.SwissRoundLocked"/>.
    /// </summary>
    private void EnsureMatchProductionAddAllowed()
    {
        if (IsSwiss)
        {
            EnsureSwissProgressiveMutable();
            return;
        }

        if (Capabilities.CanProduceMatches)
        {
            return;
        }

        throw new DomainException(
            $"Match production cannot be modified when status is '{Status}'.",
            StageErrorCodes.StructureLocked);
    }

    private void EnsureMatchProductionRemoveAllowed()
    {
        if (Capabilities.CanRemoveMatchProduction)
        {
            return;
        }

        throw new DomainException(
            $"Match production cannot be modified when status is '{Status}'.",
            IsSwiss ? StageErrorCodes.SwissRoundLocked : StageErrorCodes.StructureLocked);
    }

    private void EnsureSwissRoundCountAllows(int number)
    {
        if (SwissSettings is not { } settings || number <= settings.RoundCount)
        {
            return;
        }

        throw new DomainException(
            $"Swiss stage already reached RoundCount {settings.RoundCount}.",
            StageErrorCodes.SwissSettingsInvalid);
    }

    private void EnsureCanAddRound()
    {
        if (CupShape is not null)
        {
            throw new DomainException(
                "Manual round addition is not allowed on a multi-round cup tree.",
                StageErrorCodes.CupTreeRoundAdditionForbidden);
        }

        EnsureNotSwiss("Rounds");
        if (_groups.Count > 0)
        {
            throw new DomainException(
                "Rounds cannot be combined with groups.",
                StageErrorCodes.InvalidComposition);
        }

        if (_matchdays.Count > 0)
        {
            throw new DomainException(
                "Rounds cannot be combined with matchdays.",
                StageErrorCodes.InvalidComposition);
        }
    }

    private void EnsureCanAddMatchday()
    {
        if (_rounds.Count > 0)
        {
            throw new DomainException(
                "Matchdays cannot be combined with rounds.",
                StageErrorCodes.InvalidComposition);
        }
    }

    /// <summary>
    /// MatchGenerationFormat applies only to RR topology (no Swiss, no knockout rounds).
    /// </summary>
    private void EnsureMatchGenerationFormatApplicable()
    {
        if (IsSwiss)
        {
            throw new DomainException(
                "Match generation format cannot be set when Swiss settings are present.",
                StageErrorCodes.MatchGenerationFormatNotApplicable);
        }

        if (_rounds.Count > 0)
        {
            throw new DomainException(
                "Match generation format cannot be set when knockout rounds are present.",
                StageErrorCodes.MatchGenerationFormatNotApplicable);
        }
    }

    private bool IsSlotReferencedByFixture(SlotKey slotKey) =>
        EnumerateFixtures().Any(f =>
            string.Equals(f.SlotAKey, slotKey.Value, StringComparison.Ordinal)
            || string.Equals(f.SlotBKey, slotKey.Value, StringComparison.Ordinal));

    private IEnumerable<Fixture> EnumerateFixtures() =>
        _rounds.SelectMany(r => r.Fixtures).Concat(_matchdays.SelectMany(m => m.Fixtures));

    private void EnsureSlotKeysExist(string? slotAKey, string? slotBKey)
    {
        if (slotAKey is not null && FindSlot(slotAKey) is null)
        {
            throw StageErrors.SlotNotFound(SlotKey.Create(slotAKey).Value);
        }

        if (slotBKey is not null && FindSlot(slotBKey) is null)
        {
            throw StageErrors.SlotNotFound(SlotKey.Create(slotBKey).Value);
        }
    }

    /// <summary>
    /// Returns whether <paramref name="slotKey" /> can receive draw, manual, or cross-phase placement.
    /// </summary>
    public bool IsPlaceableSlot(SlotKey slotKey)
    {
        var key = SlotKey.Create(slotKey).Value;
        return FindSlot(key) is not null && (!IsMultiRoundCupTree || IsCupEntryRoundSlot(key));
    }

    /// <summary>
    /// Returns whether <paramref name="slotKey" /> belongs to the cup entry round (assignable / drawable).
    /// </summary>
    public bool IsCupEntryRoundSlot(SlotKey slotKey) =>
        CupShape is { } shape
        && CupShape.IsEntryRoundSlotKey(
            SlotKey.Create(slotKey).Value,
            shape.EntrySlotCount);

    private bool SharesEntryUniquenessGroup(Slot slot, SlotKey targetSlotKey)
    {
        var target = FindSlot(targetSlotKey.Value);
        return target is not null && slot.EntryUniquenessGroup == target.EntryUniquenessGroup;
    }

    /// <summary>
    /// Finds another slot in the same <see cref="Slot.EntryUniquenessGroup"/> that already holds
    /// <paramref name="entryId"/>.
    /// </summary>
    /// <param name="entryId">Entry whose occupancy is inspected.</param>
    /// <param name="targetSlotKey">Slot that would receive the entry.</param>
    /// <returns>The conflicting slot, or <see langword="null"/> when the entry is free in that group.</returns>
    private Slot? FindConflictingSlotOccupant(EntryId entryId, string targetSlotKey)
    {
        if (FindSlot(targetSlotKey) is not { } target)
        {
            return null;
        }

        foreach (var slot in _slots.Where(slot => !string.Equals(slot.SlotKey, target.SlotKey, StringComparison.Ordinal)))
        {
            if (slot.EntryId is { } occupant
                && occupant.Equals(entryId)
                && SharesEntryUniquenessGroup(slot, target.SlotKey))
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="entryId" /> already occupies another placeable slot in the same uniqueness group.
    /// </summary>
    internal bool IsEntryOccupiedOnAnotherPlaceableSlot(EntryId entryId, SlotKey targetSlotKey) =>
        FindConflictingSlotOccupant(entryId, targetSlotKey.Value) is { } conflict
        && IsPlaceableSlot(conflict.SlotKey);

    /// <summary>
    /// Rejects inbound feeds that are not bound to this stage.
    /// </summary>
    /// <param name="inboundFeeds">Verified inbound feeds for this stage.</param>
    internal void EnsureInboundFeedsBoundToThisStage(InboundFeeds inboundFeeds)
    {
        ArgumentNullException.ThrowIfNull(inboundFeeds);
        if (!inboundFeeds.TargetStageId.Equals(Id))
        {
            throw new DomainException(
                "Competition stage context is incomplete.",
                StageErrorCodes.CompetitionContextIncomplete);
        }
    }

    /// <summary>
    /// Rejects cross-phase feeds and placements that target a non-placeable cup slot.
    /// </summary>
    internal void EnsurePlaceableSlotTarget(SlotKey slotKey)
    {
        var key = SlotKey.Create(slotKey).Value;
        if (FindSlot(key) is null)
        {
            return;
        }

        if (!IsPlaceableSlot(key))
        {
            throw new DomainException(
                $"Slot '{key}' is not a placeable cup slot.",
                StageErrorCodes.CupBeyondEntryRoundSlot);
        }
    }
}
