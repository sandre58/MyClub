// -----------------------------------------------------------------------
// <copyright file="Match.Composition.cs" company="Stéphane ANDRE">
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
    /// Adds a declared participation to the match composition.
    /// </summary>
    /// <remarks>
    /// Eligibility (member declared as Player on the side's entry, etc.) is an Application orchestration rule — not
    /// verified here.
    /// </remarks>
    public DeclaredParticipation AddDeclaredParticipation(
        MemberId memberId,
        Side side,
        CompositionStatus compositionStatus,
        IClock clock,
        int? jerseyNumber = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureCompositionMutable(Status, HasObservedLive);

        EnsureJerseyNumberValid(jerseyNumber);

        if (_declaredParticipations.Exists(participation => participation.Id.Equals(memberId)))
        {
            throw new DomainException(
                $"Declared participation '{memberId}' already exists on match '{Id}'.",
                MatchErrorCodes.DuplicateParticipation);
        }

        EnsureJerseyAvailable(side, jerseyNumber, null);

        var participation = new DeclaredParticipation(memberId, side, compositionStatus, jerseyNumber);
        _declaredParticipations.Add(participation);
        Raise(new MatchDeclaredParticipationAdded(
            Id, memberId, side, compositionStatus, jerseyNumber, clock));
        return participation;
    }

    /// <summary>
    /// Removes a declared participation from the match composition.
    /// </summary>
    public void RemoveDeclaredParticipation(MemberId memberId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureCompositionMutable(Status, HasObservedLive);

        var participation = GetDeclaredParticipation(memberId);
        if (_recordedGoals.Exists(goal =>
                goal.ScorerMemberId.Equals(memberId)
                || (goal.AssisterMemberId is { } assister && assister.Equals(memberId))))
        {
            throw new DomainException(
                $"Declared participation '{memberId}' is referenced by a recorded goal on match '{Id}'.",
                MatchErrorCodes.ParticipationReferencedByRecordedGoal);
        }

        if (_recordedSubstitutions.Exists(substitution =>
                substitution.OutMemberId.Equals(memberId)
                || substitution.InMemberId.Equals(memberId)))
        {
            throw new DomainException(
                $"Declared participation '{memberId}' is referenced by a recorded substitution on match '{Id}'.",
                MatchErrorCodes.ParticipationReferencedBySubstitution);
        }

        if (_recordedDisciplinaryEvents.Exists(evt => evt.MemberId.Equals(memberId)))
        {
            throw new DomainException(
                $"Declared participation '{memberId}' is referenced by a recorded disciplinary event on match '{Id}'.",
                MatchErrorCodes.ParticipationReferencedByDisciplinaryEvent);
        }

        _declaredParticipations.Remove(participation);
        Raise(new MatchDeclaredParticipationRemoved(Id, memberId, clock));
    }

    /// <summary>
    /// Changes the composition status (starter / bench) of a declared participation.
    /// </summary>
    public void ChangeDeclaredParticipationCompositionStatus(
        MemberId memberId,
        CompositionStatus compositionStatus,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureCompositionMutable(Status, HasObservedLive);

        var participation = GetDeclaredParticipation(memberId);
        if (participation.CompositionStatus == compositionStatus)
        {
            return;
        }

        // The recorded sequence must stay consistent with the on-field presence derived from the new status.
        EnsureSubstitutionSequenceValid(_recordedSubstitutions, (memberId, compositionStatus));

        participation.ChangeCompositionStatus(compositionStatus);
        Raise(new MatchDeclaredParticipationCompositionStatusChanged(
            Id, memberId, compositionStatus, clock));
    }

    /// <summary>
    /// Sets or clears the jersey number of a declared participation.
    /// </summary>
    public void SetDeclaredParticipationJerseyNumber(MemberId memberId, int? jerseyNumber, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        MatchSheetPolicy.EnsureCompositionMutable(Status, HasObservedLive);

        var participation = GetDeclaredParticipation(memberId);
        EnsureJerseyNumberValid(jerseyNumber);
        EnsureJerseyAvailable(participation.Side, jerseyNumber, memberId);
        participation.SetJerseyNumber(jerseyNumber);
        Raise(new MatchDeclaredParticipationJerseyNumberChanged(Id, memberId, jerseyNumber, clock));
    }

    /// <summary>
    /// Returns whether the match composition references the given member.
    /// </summary>
    public bool HasDeclaredParticipation(MemberId memberId) =>
        _declaredParticipations.Exists(participation => participation.Id.Equals(memberId));

    private static void EnsureJerseyNumberValid(int? jerseyNumber) =>
        DeclaredParticipation.EnsureJerseyNumberValid(jerseyNumber);

    private DeclaredParticipation GetDeclaredParticipation(MemberId memberId) =>
        _declaredParticipations.FirstOrDefault(participation => participation.Id.Equals(memberId))
        ?? throw new DomainException(
            $"Declared participation '{memberId}' was not found on match '{Id}'.",
            MatchErrorCodes.ParticipationNotFound);

    private void EnsureJerseyAvailable(Side side, int? jerseyNumber, MemberId? excludingMemberId)
    {
        if (jerseyNumber is null)
        {
            return;
        }

        var duplicate = _declaredParticipations.Exists(participation =>
            participation.Side == side
            && participation.JerseyNumber == jerseyNumber
            && (excludingMemberId is null || !participation.Id.Equals(excludingMemberId.Value)));

        if (duplicate)
        {
            throw new DomainException(
                $"Jersey number '{jerseyNumber}' is already used on the {side} side of match '{Id}'.",
                MatchErrorCodes.DuplicateJerseyNumber);
        }
    }
}
