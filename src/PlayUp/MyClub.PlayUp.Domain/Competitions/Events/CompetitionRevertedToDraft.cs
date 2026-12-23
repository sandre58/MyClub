// -----------------------------------------------------------------------
// <copyright file="CompetitionRevertedToDraft.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Competitions.Events;

/// <summary>
/// Raised when a competition reverts from Ready to Draft.
/// </summary>
public sealed record CompetitionRevertedToDraft : DomainEvent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CompetitionRevertedToDraft"/> class.
    /// </summary>
    /// <param name="competitionId">The competition identity.</param>
    /// <param name="clock">The clock providing the occurrence timestamp.</param>
    public CompetitionRevertedToDraft(CompetitionId competitionId, IClock clock)
        : base(clock) => CompetitionId = competitionId;

    /// <summary>
    /// Gets the competition identity.
    /// </summary>
    public CompetitionId CompetitionId { get; }
}
