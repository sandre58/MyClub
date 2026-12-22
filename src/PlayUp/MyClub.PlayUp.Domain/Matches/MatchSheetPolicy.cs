// -----------------------------------------------------------------------
// <copyright file="MatchSheetPolicy.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Matches;

/// <summary>
/// Single truth table for match-sheet mutations by lifecycle status and observed Live.
/// </summary>
internal static class MatchSheetPolicy
{
    internal static MatchSheetOperations AllowedOperations(MatchStatus status, bool hasObservedLive)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, null);
        }

        return status switch
        {
            MatchStatus.Scheduled or MatchStatus.Postponed => ScheduledOrPostponed,
            MatchStatus.Live => Live,
            MatchStatus.Finished when !hasObservedLive => FinishedWithoutObservedLive,
            MatchStatus.Finished => FinishedWithObservedLive,
            MatchStatus.Cancelled => MatchSheetOperations.None,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
        };
    }

    internal static void EnsureCompositionMutable(MatchStatus status, bool hasObservedLive)
    {
        if (!AllowedOperations(status, hasObservedLive).HasFlag(MatchSheetOperations.CompositionMutate))
        {
            throw new DomainException(
                $"Match composition cannot be mutated when status is '{status}'"
                + (hasObservedLive ? " with an observed Live." : "."),
                MatchErrorCodes.CompositionImmutable);
        }
    }

    internal static void EnsureRecordedGoalCreateOrRemoveAllowed(MatchStatus status, bool hasObservedLive)
    {
        if (!AllowedOperations(status, hasObservedLive)
                .HasFlag(MatchSheetOperations.RecordedGoalCreateOrRemove))
        {
            throw new DomainException(
                $"Recorded goal create/remove is not allowed when status is '{status}'"
                + (hasObservedLive ? " with an observed Live." : "."),
                MatchErrorCodes.RecordedGoalMutationNotAllowed);
        }
    }

    internal static void EnsureRecordedGoalCorrectAllowed(MatchStatus status, bool hasObservedLive)
    {
        if (!AllowedOperations(status, hasObservedLive).HasFlag(MatchSheetOperations.RecordedGoalCorrect))
        {
            throw new DomainException(
                $"Recorded goal correction is not allowed when status is '{status}'.",
                MatchErrorCodes.RecordedGoalMutationNotAllowed);
        }
    }

    internal static void EnsureSubstitutionCreateOrRemoveAllowed(MatchStatus status, bool hasObservedLive)
    {
        if (!AllowedOperations(status, hasObservedLive)
                .HasFlag(MatchSheetOperations.SubstitutionCreateOrRemove))
        {
            throw new DomainException(
                $"Substitution create/remove is not allowed when status is '{status}'"
                + (hasObservedLive ? " with an observed Live." : "."),
                MatchErrorCodes.SubstitutionMutationNotAllowed);
        }
    }

    internal static void EnsureSubstitutionCorrectAllowed(MatchStatus status, bool hasObservedLive)
    {
        if (!AllowedOperations(status, hasObservedLive).HasFlag(MatchSheetOperations.SubstitutionCorrect))
        {
            throw new DomainException(
                $"Substitution correction is not allowed when status is '{status}'.",
                MatchErrorCodes.SubstitutionMutationNotAllowed);
        }
    }

    internal static void EnsureDisciplinaryEventCreateOrRemoveAllowed(MatchStatus status, bool hasObservedLive)
    {
        if (!AllowedOperations(status, hasObservedLive)
                .HasFlag(MatchSheetOperations.DisciplinaryEventCreateOrRemove))
        {
            throw new DomainException(
                $"Disciplinary event create/remove is not allowed when status is '{status}'"
                + (hasObservedLive ? " with an observed Live." : "."),
                MatchErrorCodes.DisciplinaryEventMutationNotAllowed);
        }
    }

    internal static void EnsureDisciplinaryEventCorrectAllowed(MatchStatus status, bool hasObservedLive)
    {
        if (!AllowedOperations(status, hasObservedLive)
                .HasFlag(MatchSheetOperations.DisciplinaryEventCorrect))
        {
            throw new DomainException(
                $"Disciplinary event correction is not allowed when status is '{status}'.",
                MatchErrorCodes.DisciplinaryEventMutationNotAllowed);
        }
    }

    private const MatchSheetOperations ScheduledOrPostponed =
        MatchSheetOperations.CompositionMutate
        | MatchSheetOperations.RecordedGoalCreateOrRemove
        | MatchSheetOperations.RecordedGoalCorrect
        | MatchSheetOperations.DisciplinaryEventCreateOrRemove
        | MatchSheetOperations.DisciplinaryEventCorrect;

    private const MatchSheetOperations Live =
        MatchSheetOperations.RecordedGoalCreateOrRemove
        | MatchSheetOperations.RecordedGoalCorrect
        | MatchSheetOperations.SubstitutionCreateOrRemove
        | MatchSheetOperations.SubstitutionCorrect
        | MatchSheetOperations.DisciplinaryEventCreateOrRemove
        | MatchSheetOperations.DisciplinaryEventCorrect;

    private const MatchSheetOperations FinishedWithoutObservedLive =
        MatchSheetOperations.CompositionMutate
        | MatchSheetOperations.RecordedGoalCreateOrRemove
        | MatchSheetOperations.RecordedGoalCorrect
        | MatchSheetOperations.SubstitutionCreateOrRemove
        | MatchSheetOperations.SubstitutionCorrect
        | MatchSheetOperations.DisciplinaryEventCreateOrRemove
        | MatchSheetOperations.DisciplinaryEventCorrect;

    private const MatchSheetOperations FinishedWithObservedLive =
        MatchSheetOperations.RecordedGoalCorrect
        | MatchSheetOperations.SubstitutionCorrect
        | MatchSheetOperations.DisciplinaryEventCorrect;
}

[Flags]
internal enum MatchSheetOperations
{
    None = 0,
    CompositionMutate = 1 << 0,
    RecordedGoalCreateOrRemove = 1 << 1,
    RecordedGoalCorrect = 1 << 2,
    SubstitutionCreateOrRemove = 1 << 3,
    SubstitutionCorrect = 1 << 4,
    DisciplinaryEventCreateOrRemove = 1 << 5,
    DisciplinaryEventCorrect = 1 << 6,
}
