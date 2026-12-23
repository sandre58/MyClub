// -----------------------------------------------------------------------
// <copyright file="Match.RecordedFacts.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches.Events;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Matches;

public sealed partial class Match
{
    /// <summary>
    /// Records a nominative goal attribution.
    /// Does not mutate <see cref="RunningScore"/> or <see cref="Result"/>.
    /// </summary>
    /// <remarks>
    /// Allowed when Scheduled, Postponed, Live, or Finished without observed Live.
    /// Forbidden when Finished with observed Live, or Cancelled.
    /// </remarks>
    public RecordedGoal RecordGoal(
        MemberId scorerMemberId,
        Side creditedSide,
        IClock clock,
        MemberId? assisterMemberId = null) =>
        RecordGoal(GoalId.New(), scorerMemberId, creditedSide, clock, assisterMemberId);

    /// <summary>
    /// Records a nominative goal attribution with an explicit identity.
    /// Does not mutate <see cref="RunningScore"/> or <see cref="Result"/>.
    /// </summary>
    public RecordedGoal RecordGoal(
        GoalId goalId,
        MemberId scorerMemberId,
        Side creditedSide,
        IClock clock,
        MemberId? assisterMemberId = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureRecordedGoalCreateOrRemoveAllowed(Status, HasObservedLive);
        EnsureValidRecordedGoalAttribution(scorerMemberId, creditedSide, assisterMemberId);

        var goal = new RecordedGoal(goalId, scorerMemberId, creditedSide, assisterMemberId);
        _recordedGoals.Add(goal);
        Raise(new MatchRecordedGoalAdded(
            Id, goal.Id, scorerMemberId, creditedSide, assisterMemberId, clock));
        return goal;
    }

    /// <summary>
    /// Corrects an existing nominative goal attribution.
    /// Does not mutate <see cref="RunningScore"/> or <see cref="Result"/>.
    /// </summary>
    /// <remarks>
    /// Allowed while Scheduled, Postponed, Live, Finished (with or without observed Live).
    /// Forbidden when Cancelled.
    /// </remarks>
    public void CorrectRecordedGoal(
        GoalId goalId,
        MemberId scorerMemberId,
        Side creditedSide,
        IClock clock,
        MemberId? assisterMemberId = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureRecordedGoalCorrectAllowed(Status, HasObservedLive);
        ApplyRecordedGoalCorrection(goalId, scorerMemberId, creditedSide, assisterMemberId, clock);
    }

    /// <summary>
    /// Removes a nominative goal attribution.
    /// Does not mutate <see cref="RunningScore"/> or <see cref="Result"/>.
    /// </summary>
    /// <remarks>
    /// Allowed when Scheduled, Postponed, Live, or Finished without observed Live.
    /// Forbidden when Finished with observed Live, or Cancelled.
    /// </remarks>
    public void RemoveRecordedGoal(GoalId goalId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureRecordedGoalCreateOrRemoveAllowed(Status, HasObservedLive);

        var goal = GetRecordedGoal(goalId);
        _recordedGoals.Remove(goal);
        Raise(new MatchRecordedGoalRemoved(Id, goalId, clock));
    }

    /// <summary>
    /// Returns whether the recorded goal is an own goal (scorer's sheet side differs from credited side).
    /// Derived — not stored on <see cref="RecordedGoal"/>.
    /// </summary>
    public bool IsOwnGoal(RecordedGoal goal)
    {
        ArgumentNullException.ThrowIfNull(goal);
        return GetDeclaredParticipation(goal.ScorerMemberId).Side != goal.CreditedSide;
    }

    /// <summary>
    /// Records an ordered substitution fact (player out / player in).
    /// Does not mutate declared composition, <see cref="RunningScore"/>, or <see cref="Result"/>.
    /// </summary>
    public RecordedSubstitution RecordSubstitution(
        MemberId outMemberId,
        MemberId inMemberId,
        Side side,
        IClock clock) =>
        RecordSubstitution(SubstitutionId.New(), outMemberId, inMemberId, side, clock);

    /// <summary>
    /// Records an ordered substitution fact with an explicit identity.
    /// </summary>
    public RecordedSubstitution RecordSubstitution(
        SubstitutionId substitutionId,
        MemberId outMemberId,
        MemberId inMemberId,
        Side side,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureSubstitutionCreateOrRemoveAllowed(Status, HasObservedLive);
        EnsureValidSubstitutionFact(outMemberId, inMemberId, side);

        var tentative = _recordedSubstitutions.ToList();
        tentative.Add(new RecordedSubstitution(substitutionId, side, outMemberId, inMemberId));
        EnsureSubstitutionSequenceValid(tentative);

        var substitution = tentative[^1];
        _recordedSubstitutions.Add(substitution);
        Raise(new MatchRecordedSubstitutionAdded(
            Id, substitution.Id, side, outMemberId, inMemberId, clock));
        return substitution;
    }

    /// <summary>
    /// Corrects an existing substitution fact (atomic Side / Out / In replace).
    /// </summary>
    public void CorrectRecordedSubstitution(
        SubstitutionId substitutionId,
        MemberId outMemberId,
        MemberId inMemberId,
        Side side,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureSubstitutionCorrectAllowed(Status, HasObservedLive);
        EnsureValidSubstitutionFact(outMemberId, inMemberId, side);

        var index = _recordedSubstitutions.FindIndex(item => item.Id.Equals(substitutionId));
        if (index < 0)
        {
            throw new DomainException(
                $"Recorded substitution '{substitutionId}' was not found on match '{Id}'.",
                MatchErrorCodes.SubstitutionNotFound);
        }

        var existing = _recordedSubstitutions[index];
        if (existing.Side == side
            && existing.OutMemberId.Equals(outMemberId)
            && existing.InMemberId.Equals(inMemberId))
        {
            return;
        }

        var tentative = _recordedSubstitutions.ToList();
        tentative[index] = new RecordedSubstitution(substitutionId, side, outMemberId, inMemberId);
        EnsureSubstitutionSequenceValid(tentative);

        existing.Correct(side, outMemberId, inMemberId);
        Raise(new MatchRecordedSubstitutionCorrected(
            Id, substitutionId, side, outMemberId, inMemberId, clock));
    }

    /// <summary>
    /// Removes a substitution fact.
    /// </summary>
    public void RemoveRecordedSubstitution(SubstitutionId substitutionId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureSubstitutionCreateOrRemoveAllowed(Status, HasObservedLive);

        var index = _recordedSubstitutions.FindIndex(item => item.Id.Equals(substitutionId));
        if (index < 0)
        {
            throw new DomainException(
                $"Recorded substitution '{substitutionId}' was not found on match '{Id}'.",
                MatchErrorCodes.SubstitutionNotFound);
        }

        var tentative = _recordedSubstitutions.ToList();
        tentative.RemoveAt(index);
        EnsureSubstitutionSequenceValid(tentative);

        _recordedSubstitutions.RemoveAt(index);
        Raise(new MatchRecordedSubstitutionRemoved(Id, substitutionId, clock));
    }

    /// <summary>
    /// Records a disciplinary fact. Does not mutate presence, substitutions, scores, or result.
    /// AllowedTypes authorization is an Application concern (Match does not load Competition).
    /// </summary>
    public RecordedDisciplinaryEvent RecordDisciplinaryEvent(
        MemberId memberId,
        DisciplinaryType type,
        IClock clock) =>
        RecordDisciplinaryEvent(DisciplinaryEventId.New(), memberId, type, clock);

    /// <summary>
    /// Records a disciplinary fact with an explicit identity.
    /// </summary>
    public RecordedDisciplinaryEvent RecordDisciplinaryEvent(
        DisciplinaryEventId disciplinaryEventId,
        MemberId memberId,
        DisciplinaryType type,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureDisciplinaryEventCreateOrRemoveAllowed(Status, HasObservedLive);
        EnsureValidDisciplinaryEvent(memberId, type);

        var evt = new RecordedDisciplinaryEvent(disciplinaryEventId, memberId, type);
        _recordedDisciplinaryEvents.Add(evt);
        Raise(new MatchRecordedDisciplinaryEventAdded(Id, evt.Id, memberId, type, clock));
        return evt;
    }

    /// <summary>
    /// Corrects an existing disciplinary fact. Does not produce Domain consequences.
    /// </summary>
    public void CorrectRecordedDisciplinaryEvent(
        DisciplinaryEventId disciplinaryEventId,
        MemberId memberId,
        DisciplinaryType type,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureDisciplinaryEventCorrectAllowed(Status, HasObservedLive);
        EnsureValidDisciplinaryEvent(memberId, type);

        var evt = GetRecordedDisciplinaryEvent(disciplinaryEventId);
        if (evt.MemberId.Equals(memberId) && evt.Type == type)
        {
            return;
        }

        evt.Correct(memberId, type);
        Raise(new MatchRecordedDisciplinaryEventCorrected(Id, evt.Id, memberId, type, clock));
    }

    /// <summary>
    /// Removes a disciplinary fact.
    /// </summary>
    public void RemoveRecordedDisciplinaryEvent(DisciplinaryEventId disciplinaryEventId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureDisciplinaryEventCreateOrRemoveAllowed(Status, HasObservedLive);

        var evt = GetRecordedDisciplinaryEvent(disciplinaryEventId);
        _recordedDisciplinaryEvents.Remove(evt);
        Raise(new MatchRecordedDisciplinaryEventRemoved(Id, disciplinaryEventId, clock));
    }

    private void ApplyRecordedGoalCorrection(
        GoalId goalId,
        MemberId scorerMemberId,
        Side creditedSide,
        MemberId? assisterMemberId,
        IClock clock)
    {
        EnsureValidRecordedGoalAttribution(scorerMemberId, creditedSide, assisterMemberId);

        var goal = GetRecordedGoal(goalId);
        if (goal.ScorerMemberId.Equals(scorerMemberId)
            && goal.CreditedSide == creditedSide
            && Equals(goal.AssisterMemberId, assisterMemberId))
        {
            return;
        }

        goal.Correct(scorerMemberId, creditedSide, assisterMemberId);
        Raise(new MatchRecordedGoalCorrected(
            Id, goal.Id, scorerMemberId, creditedSide, assisterMemberId, clock));
    }

    private void EnsureValidRecordedGoalAttribution(
        MemberId scorerMemberId,
        Side creditedSide,
        MemberId? assisterMemberId)
    {
        creditedSide.EnsureDefined();

        var scorerParticipation = GetDeclaredParticipation(scorerMemberId);

        if (assisterMemberId is not { } assister) return;
        if (assister.Equals(scorerMemberId))
        {
            throw new DomainException(
                "Assister cannot be the same member as the scorer.",
                MatchErrorCodes.AssisterSameAsScorer);
        }

        _ = GetDeclaredParticipation(assister);

        if (scorerParticipation.Side != creditedSide)
        {
            throw new DomainException(
                "Assister is not allowed on an own goal (credited side differs from scorer sheet side).",
                MatchErrorCodes.AssisterNotAllowedOnOwnGoal);
        }
    }

    private RecordedGoal GetRecordedGoal(GoalId goalId) =>
        _recordedGoals.FirstOrDefault(goal => goal.Id.Equals(goalId))
        ?? throw new DomainException(
            $"Recorded goal '{goalId}' was not found on match '{Id}'.",
            MatchErrorCodes.RecordedGoalNotFound);

    private void EnsureValidSubstitutionFact(MemberId outMemberId, MemberId inMemberId, Side side)
    {
        side.EnsureDefined();

        if (outMemberId.Equals(inMemberId))
        {
            throw new DomainException(
                "Substitution out and in members must be different.",
                MatchErrorCodes.SubstitutionSameMember);
        }

        var outParticipation = GetDeclaredParticipation(outMemberId);
        var inParticipation = GetDeclaredParticipation(inMemberId);

        if (outParticipation.Side != side || inParticipation.Side != side)
        {
            throw new DomainException(
                $"Substitution members must both belong to side '{side}'.",
                MatchErrorCodes.SubstitutionSideMismatch);
        }
    }

    /// <summary>
    /// Validates that a substitution sequence is consistent with derived presence
    /// (Starter baseline on-field, Bench off-field, then ordered replay).
    /// </summary>
    /// <param name="sequence">The substitution sequence to replay.</param>
    /// <param name="compositionStatusOverride">
    /// When set, <see cref="DeclaredParticipation.CompositionStatus"/> for that member is replaced for the replay.
    /// </param>
    private void EnsureSubstitutionSequenceValid(
        IReadOnlyList<RecordedSubstitution> sequence,
        (MemberId MemberId, CompositionStatus Status)? compositionStatusOverride = null)
    {
        var onFieldBySide = new Dictionary<Side, HashSet<MemberId>> { [Side.Home] = [], [Side.Away] = [] };

        foreach (var participation in _declaredParticipations)
        {
            var status = compositionStatusOverride is { } o && participation.Id.Equals(o.MemberId)
                ? o.Status
                : participation.CompositionStatus;
            if (status == CompositionStatus.Starter)
            {
                onFieldBySide[participation.Side].Add(participation.Id);
            }
        }

        foreach (var substitution in sequence)
        {
            var onField = onFieldBySide[substitution.Side];
            if (!onField.Contains(substitution.OutMemberId) || onField.Contains(substitution.InMemberId))
            {
                throw new DomainException(
                    "Substitution is inconsistent with derived on-field presence.",
                    MatchErrorCodes.SubstitutionPresenceInvalid);
            }

            onField.Remove(substitution.OutMemberId);
            onField.Add(substitution.InMemberId);
        }
    }

    private void EnsureValidDisciplinaryEvent(MemberId memberId, DisciplinaryType type)
    {
        if (!Enum.IsDefined(type))
        {
            throw new DomainException(
                $"Unknown disciplinary type '{type}'.",
                MatchErrorCodes.InvalidDisciplinaryType);
        }

        _ = GetDeclaredParticipation(memberId);
    }

    private RecordedDisciplinaryEvent GetRecordedDisciplinaryEvent(DisciplinaryEventId disciplinaryEventId) =>
        _recordedDisciplinaryEvents.FirstOrDefault(evt => evt.Id.Equals(disciplinaryEventId))
        ?? throw new DomainException(
            $"Recorded disciplinary event '{disciplinaryEventId}' was not found on match '{Id}'.",
            MatchErrorCodes.DisciplinaryEventNotFound);
}
