// -----------------------------------------------------------------------
// <copyright file="Match.Lifecycle.cs" company="Stéphane ANDRE">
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
    /// Fills a side that is still unknown. The same entry is a no-op. A different entry is refused.
    /// </summary>
    /// <param name="side">Home or away.</param>
    /// <param name="entryId">The entry that now occupies that side.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ResolveParticipant(Side side, EntryId entryId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        side.EnsureDefined();

        var current = side == Side.Home ? HomeEntryId : AwayEntryId;
        if (current is { } known)
        {
            if (known.Equals(entryId))
            {
                return;
            }

            throw new DomainException(
                "A known match participant cannot be replaced.",
                MatchErrorCodes.ParticipantAlreadyResolved);
        }

        var other = side == Side.Home ? AwayEntryId : HomeEntryId;
        if (other is { } otherEntry && otherEntry.Equals(entryId))
        {
            throw new DomainException(
                "Home and away entries must be different.",
                MatchErrorCodes.SameParticipant);
        }

        if (side == Side.Home)
        {
            HomeEntryId = entryId;
        }
        else
        {
            AwayEntryId = entryId;
        }

        Raise(new MatchParticipantResolved(Id, side, entryId, clock));
    }

    /// <summary>
    /// Replaces a side that already has an entry. Filling an unknown side stays on <see cref="ResolveParticipant"/>.
    /// A live match is refused. A finished match is refused until <see cref="InvalidateFinishedResult"/>.
    /// When the entry changes, the sheet data of that side (declared participations, substitutions, goals and
    /// disciplinary events attributed to its players or credited to it) is cleared, so the new entry does not
    /// inherit the previous team's players. The other side's sheet data is kept.
    /// </summary>
    /// <param name="side">Home or away.</param>
    /// <param name="entryId">The entry that now occupies that side.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceParticipant(Side side, EntryId entryId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        side.EnsureDefined();

        if (Status is MatchStatus.Live or MatchStatus.Finished)
        {
            throw new DomainException(
                "A live or finished match participant cannot be replaced.",
                MatchErrorCodes.ParticipantImmutable);
        }

        var current = side == Side.Home ? HomeEntryId : AwayEntryId;
        if (current is not { } known)
        {
            throw new DomainException(
                "An unknown match participant is filled, not replaced.",
                MatchErrorCodes.ParticipantNotResolved);
        }

        if (known.Equals(entryId))
        {
            return;
        }

        var other = side == Side.Home ? AwayEntryId : HomeEntryId;
        if (other is { } otherEntry && otherEntry.Equals(entryId))
        {
            throw new DomainException(
                "Home and away entries must be different.",
                MatchErrorCodes.SameParticipant);
        }

        ClearSheetForSide(side);

        if (side == Side.Home)
        {
            HomeEntryId = entryId;
        }
        else
        {
            AwayEntryId = entryId;
        }

        Raise(new MatchParticipantReplaced(Id, side, known, entryId, clock));
    }

    /// <summary>
    /// Clears a known side so the match participant is to be determined again.
    /// A side that is already unknown is left unchanged. A live or finished match is refused.
    /// The sheet data of that side is cleared together with the entry, as for <see cref="ReplaceParticipant"/>.
    /// </summary>
    /// <param name="side">Home or away.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void UnresolveParticipant(Side side, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        side.EnsureDefined();

        if (Status is MatchStatus.Live or MatchStatus.Finished)
        {
            throw new DomainException(
                "A live or finished match participant cannot be cleared.",
                MatchErrorCodes.ParticipantImmutable);
        }

        var current = side == Side.Home ? HomeEntryId : AwayEntryId;
        if (current is not { } known)
        {
            return;
        }

        ClearSheetForSide(side);

        if (side == Side.Home)
        {
            HomeEntryId = null;
        }
        else
        {
            AwayEntryId = null;
        }

        Raise(new MatchParticipantUnresolved(Id, side, known, clock));
    }

    /// <summary>
    /// Returns a finished match to not played. The score and the player sheet of that match are deleted.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void InvalidateFinishedResult(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (Status != MatchStatus.Finished || Result is null)
        {
            throw new DomainException(
                $"A finished result can only be invalidated from Finished (current: '{Status}').",
                MatchErrorCodes.InvalidTransition);
        }

        Status = MatchStatus.Scheduled;
        Result = null;
        RunningScore = null;
        _recordedGoals.Clear();
        _recordedSubstitutions.Clear();
        _recordedDisciplinaryEvents.Clear();
        _declaredParticipations.Clear();
        Raise(new MatchFinishedResultInvalidated(Id, clock));
    }

    /// <summary>
    /// Starts the match (Scheduled to Live). Composition may be empty. Initializes running score to 0–0.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Start(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureParticipantsResolved();
        EnsureStatus(MatchStatus.Scheduled, "Match can only be started from Scheduled.");
        Status = MatchStatus.Live;
        RunningScore = new RunningScore(0, 0);
        Raise(new MatchStarted(Id, clock));
    }

    /// <summary>
    /// Replaces the running score while the match is Live.
    /// </summary>
    /// <param name="runningScore">The absolute current running score.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void SetRunningScore(RunningScore runningScore, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        if (Status != MatchStatus.Live)
        {
            throw new DomainException(
                $"Running score cannot be mutated when status is '{Status}'.",
                MatchErrorCodes.RunningScoreImmutable);
        }

        if (RunningScore == runningScore)
        {
            return;
        }

        RunningScore = runningScore;
        Raise(new MatchRunningScoreChanged(Id, runningScore, clock));
    }

    /// <summary>
    /// Finishes the match with an official result (Scheduled, Postponed, or Live → Finished).
    /// </summary>
    /// <remarks>
    /// Does not open Live, does not create <see cref="RunningScore"/>.
    /// Finished describes business state, not whether MyClub observed play.
    /// </remarks>
    /// <param name="result">The match result.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void Finish(MatchResult result, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureParticipantsResolved();

        if (Status == MatchStatus.Finished || Result is not null)
        {
            throw new DomainException(
                "Match result is already recorded.",
                MatchErrorCodes.ResultAlreadyRecorded);
        }

        if (Status is not (MatchStatus.Scheduled or MatchStatus.Postponed or MatchStatus.Live))
        {
            throw new DomainException(
                $"Match can only be finished from Scheduled, Postponed, or Live (current: '{Status}').",
                MatchErrorCodes.InvalidTransition);
        }

        Status = MatchStatus.Finished;
        Result = result;
        Raise(new MatchFinished(Id, result.Type, result.Score, clock));
    }

    /// <summary>
    /// Replaces the official result of a finished match (administrative correction).
    /// </summary>
    /// <remarks>
    /// No-op when the new value equals the current result. Does not change Status,
    /// <see cref="RunningScore"/>, or <see cref="RecordedGoals"/>.
    /// </remarks>
    public void CorrectMatchResult(MatchResult result, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(clock);

        if (Status != MatchStatus.Finished || Result is null)
        {
            throw new DomainException(
                $"Match result can only be corrected when status is Finished (current: '{Status}').",
                MatchErrorCodes.InvalidTransition);
        }

        if (Result.Equals(result))
        {
            return;
        }

        Result = result;
        Raise(new MatchResultCorrected(Id, result, clock));
    }

    /// <summary>
    /// Postpones the match (Scheduled to Postponed).
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Postpone(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus(MatchStatus.Scheduled, "Match can only be postponed from Scheduled.");
        Status = MatchStatus.Postponed;
        Raise(new MatchPostponed(Id, clock));
    }

    /// <summary>
    /// Returns a postponed match to Scheduled.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void ResumeSchedule(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus(MatchStatus.Postponed, "Match can only resume schedule from Postponed.");
        Status = MatchStatus.Scheduled;
        Raise(new MatchPostponementLifted(Id, clock));
    }

    /// <summary>
    /// Cancels the match.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Cancel(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (Status is not (MatchStatus.Scheduled or MatchStatus.Live or MatchStatus.Postponed))
        {
            throw new DomainException(
                $"Match cannot be cancelled from '{Status}'.",
                MatchErrorCodes.InvalidTransition);
        }

        Status = MatchStatus.Cancelled;
        Raise(new MatchCancelled(Id, clock));
    }

    private void EnsureParticipantsResolved()
    {
        if (ParticipantsResolved)
        {
            return;
        }

        throw new DomainException(
            "Match cannot start or record a score while a participant is unresolved.",
            MatchErrorCodes.ParticipantsUnresolved);
    }

    private void EnsureStatus(MatchStatus expected, string message)
    {
        if (Status != expected)
        {
            throw new DomainException(message, MatchErrorCodes.InvalidTransition);
        }
    }
}
