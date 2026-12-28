// -----------------------------------------------------------------------
// <copyright file="Stage.Lifecycle.cs" company="Stéphane ANDRE">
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
    /// Prepares the stage for its current abstraction level (Draft to Ready).
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Prepare(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsurePreparable([]);

        Status = StageLifecycleTransitions.TargetStatus(StageTransition.Prepare);
        Raise(new StagePrepared(Id, clock));
    }

    /// <summary>
    /// Throws when <see cref="Prepare"/> would be refused, without changing the stage.
    /// </summary>
    /// <remarks>
    /// An incomplete canonical cup bracket counts its expected pairs as present: preparing repairs it first.
    /// </remarks>
    public void EnsureCanPrepare() =>
        EnsurePreparable(
            CupBracketTopologyClassifier.Classify(this) is CupBracketTopologyKind.CanonicalIncomplete
                ? [.. CupBracketTopologyClassifier.ExpectedCanonicalPairs(this).Select(pair => pair.PairKey)]
                : []);

    private void EnsurePreparable(IReadOnlyCollection<PairKey> pendingPairs)
    {
        StageLifecycleTransitions.EnsureAllowed(Status, StageTransition.Prepare);

        if (!HasStructure && !IsSwiss)
        {
            throw new DomainException(
                "Stage requires structure before Prepare.",
                StageErrorCodes.NotReady);
        }

        // Elimination: ≥1 Round is enough; fixtures optional for Prepare.
        // Championship: Matchdays only. Groups format: Groups + Matchdays + ≥1 entry.
        // Swiss: SwissSettings is enough — Matchdays are created by GenerateNextRound.
        if (_rounds.Count == 0 && _groups.Count > 0)
        {
            if (_matchdays.Count == 0)
            {
                throw new DomainException(
                    "Group stage requires at least one matchday before Prepare.",
                    StageErrorCodes.MatchdayRequired);
            }
        }

        EnsureLocalSlotConfigurationForPrepare(pendingPairs);
    }

    /// <summary>
    /// Starts the stage (Ready to Running).
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">Participant snapshots for matches attached to this stage.</param>
    public void Start(IClock clock, IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureCanStart(materializedParticipants);
        Status = StageLifecycleTransitions.TargetStatus(StageTransition.Start);
        Raise(new StageStarted(Id, clock));
    }

    /// <summary>
    /// Throws when <see cref="Start"/> would be refused, without changing the stage.
    /// </summary>
    /// <param name="materializedParticipants">Participant snapshots for matches attached to this stage.</param>
    public void EnsureCanStart(IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(materializedParticipants);
        StageLifecycleTransitions.EnsureAllowed(Status, StageTransition.Start);
        CupEntryRoundStartGate.EnsureEntryRoundReady(this, materializedParticipants);
        EnsureInitialRoundPlayableWhenPositional();
    }

    /// <summary>
    /// Suspends a running stage.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Suspend(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        StageLifecycleTransitions.EnsureAllowed(Status, StageTransition.Suspend);
        Status = StageLifecycleTransitions.TargetStatus(StageTransition.Suspend);
        Raise(new StageSuspended(Id, clock));
    }

    /// <summary>
    /// Resumes a suspended stage.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Resume(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        StageLifecycleTransitions.EnsureAllowed(Status, StageTransition.Resume);
        Status = StageLifecycleTransitions.TargetStatus(StageTransition.Resume);
        Raise(new StageResumed(Id, clock));
    }

    /// <summary>
    /// Completes the stage.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Complete(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        StageLifecycleTransitions.EnsureAllowed(Status, StageTransition.Complete);
        Status = StageLifecycleTransitions.TargetStatus(StageTransition.Complete);
        Raise(new StageCompleted(Id, clock));
    }

    /// <summary>
    /// Reverts the stage from Ready to Draft (structure authoring) and copies the current competition
    /// defaults into its bound heritable parts. Unbound parts are kept.
    /// </summary>
    /// <param name="competitionRegulation">Regulation of the competition that owns the stage.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RevertToDraft(Regulation competitionRegulation, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        ArgumentNullException.ThrowIfNull(clock);
        StageLifecycleTransitions.EnsureAllowed(Status, StageTransition.RevertToDraft);
        Status = StageLifecycleTransitions.TargetStatus(StageTransition.RevertToDraft);
        Raise(new StageRevertedToDraft(Id, clock));
        PropagateBoundDefaults(competitionRegulation, clock);
    }

    /// <summary>
    /// Reverts the stage from Running or Suspended to Ready (pause exploitation).
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void RevertToReady(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        StageLifecycleTransitions.EnsureAllowed(Status, StageTransition.RevertToReady);
        Status = StageLifecycleTransitions.TargetStatus(StageTransition.RevertToReady);
        Raise(new StageRevertedToReady(Id, clock));
    }

    /// <summary>
    /// Validates local slot/fixture/direct/progression/qualification consistency for Prepare.
    /// Does not require a global feed (inbound Qualification may exist outside this aggregate).
    /// Rejects multiple local feeds on the same slot.
    /// </summary>
    private void EnsureLocalSlotConfigurationForPrepare(IReadOnlyCollection<PairKey> pendingPairs)
    {
        if (Regulation.ProgressionRules is { } progression)
        {
            foreach (var path in progression.Paths)
            {
                if (!pendingPairs.Contains(path.SourcePairKey))
                {
                    EnsureStructuralConfrontationSource(path.SourcePairKey);
                }

                if (path.Destination.TargetsPopulation)
                {
                    continue;
                }

                if (!path.Destination.StageId.Equals(Id))
                {
                    continue;
                }

                if (path.Destination.TargetsGroup)
                {
                    if (FindGroup(path.Destination.GroupId!.Value) is null)
                    {
                        throw new DomainException(
                            $"Group '{path.Destination.GroupId}' was not found.",
                            StageErrorCodes.GroupNotFound);
                    }
                }
                else if (FindSlot(path.Destination.SlotKey) is null)
                {
                    throw StageErrors.SlotNotFound(path.Destination.SlotKey);
                }
            }
        }

        if (Regulation.QualificationRules is { } qualification)
        {
            if (qualification.Paths.Any(path => path.Destination.StageId.Equals(Id)))
            {
                throw new DomainException(
                    "Qualification destination cannot target the source stage.",
                    RulesErrorCodes.QualificationSameStageDestination);
            }
        }

        if (_slots.Count == 0)
        {
            return;
        }

        foreach (var assignment in _directAssignments
                     .Select(assignment => new
                     {
                         assignment,
                         slot = FindSlot(assignment.SlotKey) ??
                                throw StageErrors.SlotNotFound(assignment.SlotKey)
                     })
                     .Where(t => t.slot.EntryId?.Equals(t.assignment.EntryId) != true)
                     .Select(t => t.assignment))
        {
            throw new DomainException(
                $"Direct assignment for slot '{assignment.SlotKey}' is out of sync with slot entry.",
                StageErrorCodes.SlotAssignmentOutOfSync);
        }

        foreach (var fixture in EnumerateFixtures())
        {
            if (fixture.SlotAKey is not null && FindSlot(fixture.SlotAKey) is null)
            {
                throw StageErrors.SlotNotFound(fixture.SlotAKey);
            }

            if (fixture.SlotBKey is not null && FindSlot(fixture.SlotBKey) is null)
            {
                throw StageErrors.SlotNotFound(fixture.SlotBKey);
            }
        }

        foreach (var slot in _slots)
        {
            var localFeedCount = 0;
            if (_directAssignments.Any(a => string.Equals(a.SlotKey, slot.SlotKey, StringComparison.Ordinal)))
            {
                localFeedCount++;
            }

            if (localFeedCount > 1)
            {
                throw new DomainException(
                    $"Slot '{slot.SlotKey}' has multiple local feeds.",
                    StageErrorCodes.MultipleFeeds);
            }
        }
    }

    private void EnsureInitialRoundPlayableWhenPositional()
    {
        if (_rounds.Count == 0)
        {
            return;
        }

        var hasSlottedFixtures = EnumerateFixtures().Any(f => f.SlotAKey is not null || f.SlotBKey is not null);
        if (!hasSlottedFixtures)
        {
            return;
        }

        if (CupShape is not null)
        {
            return;
        }

        // Mono-round cups with bracket pairs rely on CupEntryRoundStartRules before Start.
        if (_bracketPairs.Count > 0)
        {
            return;
        }

        var initialRound = _rounds.FirstOrDefault(round => round.CupTreeRoundNumber == 1)
                           ?? _rounds[0];
        var playable = initialRound.Fixtures.Any(IsFixturePlayable);
        if (!playable)
        {
            throw new DomainException(
                "Positional knockout requires at least one playable fixture in the initial round before Start.",
                StageErrorCodes.NotReady);
        }
    }

    private bool IsFixturePlayable(Fixture fixture)
    {
        if (fixture.SlotAKey is null || fixture.SlotBKey is null)
        {
            return false;
        }

        var slotA = FindSlot(fixture.SlotAKey);
        var slotB = FindSlot(fixture.SlotBKey);
        return slotA?.EntryId is not null && slotB?.EntryId is not null;
    }
}
