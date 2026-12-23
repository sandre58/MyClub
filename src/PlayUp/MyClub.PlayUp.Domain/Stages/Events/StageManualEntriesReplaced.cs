// -----------------------------------------------------------------------
// <copyright file="StageManualEntriesReplaced.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages.Events;

/// <summary>
/// Raised when the stage manual entries set is replaced.
/// </summary>
public sealed record StageManualEntriesReplaced : DomainEvent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StageManualEntriesReplaced"/> class.
    /// </summary>
    public StageManualEntriesReplaced(StageId stageId, IClock clock)
        : base(clock) =>
        StageId = stageId;

    /// <summary>
    /// Gets the stage identity.
    /// </summary>
    public StageId StageId { get; }
}
