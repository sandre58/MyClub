// -----------------------------------------------------------------------
// <copyright file="MatchErrorCodes.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Matches;

/// <summary>
/// Stable machine-readable codes for Match aggregate invariant violations.
/// </summary>
public static class MatchErrorCodes
{
    /// <summary>
    /// Gets the code for an invalid lifecycle transition.
    /// </summary>
    public const string InvalidTransition = "Match.InvalidTransition";

    /// <summary>
    /// Gets the code when home and away entry identities are the same.
    /// </summary>
    public const string SameParticipant = "Match.SameParticipant";

    /// <summary>
    /// Gets the code when start, finish, or result correction is attempted while a side is still unknown.
    /// </summary>
    public const string ParticipantsUnresolved = "Match.ParticipantsUnresolved";

    /// <summary>
    /// Gets the code when a known side would be replaced. Replacement is outside this operation.
    /// </summary>
    public const string ParticipantAlreadyResolved = "Match.ParticipantAlreadyResolved";

    /// <summary>
    /// Gets the code when replacement is asked for a side that is still unknown.
    /// </summary>
    public const string ParticipantNotResolved = "Match.ParticipantNotResolved";

    /// <summary>
    /// Gets the code when a participant replacement is asked on a live or finished match.
    /// </summary>
    public const string ParticipantImmutable = "Match.ParticipantImmutable";

    /// <summary>
    /// Gets the code when a finished result is invalidated from another status.
    /// </summary>
    public const string FinishedResultMissing = "Match.FinishedResultMissing";

    /// <summary>
    /// Gets the code when a match result or score is invalid.
    /// </summary>
    public const string InvalidResult = "Match.InvalidResult";

    /// <summary>
    /// Gets the code when extra time or a penalty shootout is entered on a non-final confrontation leg.
    /// </summary>
    public const string ExtraTimeOrShootoutOnNonFinalLeg = "Match.ExtraTimeOrShootoutOnNonFinalLeg";

    /// <summary>
    /// Gets the code when a result is already recorded (Finished).
    /// </summary>
    public const string ResultAlreadyRecorded = "Match.ResultAlreadyRecorded";

    /// <summary>
    /// Gets the code when the match composition cannot be mutated in the current status.
    /// </summary>
    public const string CompositionImmutable = "Match.CompositionImmutable";

    /// <summary>
    /// Gets the code when a MemberId is already present on the match composition.
    /// </summary>
    public const string DuplicateParticipation = "Match.DuplicateParticipation";

    /// <summary>
    /// Gets the code when a declared participation is not found on the match.
    /// </summary>
    public const string ParticipationNotFound = "Match.ParticipationNotFound";

    /// <summary>
    /// Gets the code when a jersey number is already used on the same side.
    /// </summary>
    public const string DuplicateJerseyNumber = "Match.DuplicateJerseyNumber";

    /// <summary>
    /// Gets the code when a jersey number is invalid (negative).
    /// </summary>
    public const string InvalidJerseyNumber = "Match.InvalidJerseyNumber";

    /// <summary>
    /// Gets the code when a composition status value is invalid.
    /// </summary>
    public const string InvalidCompositionStatus = "Match.InvalidCompositionStatus";

    /// <summary>
    /// Gets the code when a match side value is invalid.
    /// </summary>
    public const string InvalidSide = "Match.InvalidSide";

    /// <summary>
    /// Gets the code when a running score value is invalid.
    /// </summary>
    public const string InvalidRunningScore = "Match.InvalidRunningScore";

    /// <summary>
    /// Gets the code when the running score cannot be mutated in the current status.
    /// </summary>
    public const string RunningScoreImmutable = "Match.RunningScoreImmutable";

    /// <summary>
    /// Gets the code when a nominative goal mutation is not allowed in the current status
    /// (or when create/remove is attempted after Finish with an observed Live).
    /// </summary>
    public const string RecordedGoalMutationNotAllowed = "Match.RecordedGoalMutationNotAllowed";

    /// <summary>
    /// Gets the code when a recorded goal is not found on the match.
    /// </summary>
    public const string RecordedGoalNotFound = "Match.RecordedGoalNotFound";

    /// <summary>
    /// Gets the code when an assister is supplied for an own goal (CSC).
    /// </summary>
    public const string AssisterNotAllowedOnOwnGoal = "Match.AssisterNotAllowedOnOwnGoal";

    /// <summary>
    /// Gets the code when the assister member identity equals the scorer.
    /// </summary>
    public const string AssisterSameAsScorer = "Match.AssisterSameAsScorer";

    /// <summary>
    /// Gets the code when removing a declared participation that is still referenced by a recorded goal.
    /// </summary>
    public const string ParticipationReferencedByRecordedGoal = "Match.ParticipationReferencedByRecordedGoal";

    /// <summary>
    /// Gets the code when a substitution mutation is not allowed in the current status
    /// (or when create/remove is attempted after Finish with an observed Live).
    /// </summary>
    public const string SubstitutionMutationNotAllowed = "Match.SubstitutionMutationNotAllowed";

    /// <summary>
    /// Gets the code when a recorded substitution is not found on the match.
    /// </summary>
    public const string SubstitutionNotFound = "Match.SubstitutionNotFound";

    /// <summary>
    /// Gets the code when the outgoing and incoming members are the same.
    /// </summary>
    public const string SubstitutionSameMember = "Match.SubstitutionSameMember";

    /// <summary>
    /// Gets the code when out/in members are not both on the substitution side.
    /// </summary>
    public const string SubstitutionSideMismatch = "Match.SubstitutionSideMismatch";

    /// <summary>
    /// Gets the code when a substitution is inconsistent with derived on-field presence.
    /// </summary>
    public const string SubstitutionPresenceInvalid = "Match.SubstitutionPresenceInvalid";

    /// <summary>
    /// Gets the code when removing a declared participation that is still referenced by a recorded substitution.
    /// </summary>
    public const string ParticipationReferencedBySubstitution = "Match.ParticipationReferencedBySubstitution";

    /// <summary>
    /// Gets the code when a disciplinary event mutation is not allowed in the current status
    /// (or when create/remove is attempted after Finish with an observed Live).
    /// </summary>
    public const string DisciplinaryEventMutationNotAllowed = "Match.DisciplinaryEventMutationNotAllowed";

    /// <summary>
    /// Gets the code when a recorded disciplinary event is not found on the match.
    /// </summary>
    public const string DisciplinaryEventNotFound = "Match.DisciplinaryEventNotFound";

    /// <summary>
    /// Gets the code when a disciplinary type value is invalid.
    /// </summary>
    public const string InvalidDisciplinaryType = "Match.InvalidDisciplinaryType";

    /// <summary>
    /// Gets the code when removing a declared participation that is still referenced by a disciplinary event.
    /// </summary>
    public const string ParticipationReferencedByDisciplinaryEvent = "Match.ParticipationReferencedByDisciplinaryEvent";
}
