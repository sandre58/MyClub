// -----------------------------------------------------------------------
// <copyright file="ScheduledParticipantRef.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Scheduling;

/// <summary>
/// Participant reference for a scheduled match (known, structurally unknown, or missing-expected).
/// </summary>
public sealed record ScheduledParticipantRef
{
    private ScheduledParticipantRef(ScheduledParticipantKind kind, EntryId? entryId)
    {
        Kind = kind;
        EntryId = entryId;
    }

    /// <summary>
    /// Gets the participant knowledge kind.
    /// </summary>
    public ScheduledParticipantKind Kind { get; }

    /// <summary>
    /// Gets the entry identity when <see cref="Kind"/> is <see cref="ScheduledParticipantKind.Known"/>; otherwise
    /// <see langword="null" />.
    /// </summary>
    public EntryId? EntryId { get; }

    /// <summary>
    /// Creates a known participant reference.
    /// </summary>
    public static ScheduledParticipantRef Known(EntryId entryId) => new(ScheduledParticipantKind.Known, entryId);

    /// <summary>
    /// Creates a structurally unknown participant reference.
    /// </summary>
    public static ScheduledParticipantRef UnknownStructural() => new(ScheduledParticipantKind.UnknownStructural, null);

    /// <summary>
    /// Creates a missing-expected participant reference (InvalidRequest).
    /// </summary>
    public static ScheduledParticipantRef MissingExpected() => new(ScheduledParticipantKind.MissingExpected, null);
}
