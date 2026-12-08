// -----------------------------------------------------------------------
// <copyright file="Stage.Penalties.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Adds a standing points deduction for an entry (mutable until Completed).
    /// </summary>
    /// <param name="entryId">Targeted competition entry.</param>
    /// <param name="pointsDeducted">Points to deduct (&gt; 0).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="reason">Optional free-text reason (traceability only).</param>
    /// <returns>The created penalty.</returns>
    public Penalty AddPenalty(EntryId entryId, int pointsDeducted, IClock clock, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsurePenaltiesMutable();

        var penalty = new Penalty(PenaltyId.New(), entryId, pointsDeducted, reason);
        _penalties.Add(penalty);
        Raise(new StagePenaltyAdded(Id, penalty.Id, penalty.EntryId, penalty.PointsDeducted, penalty.Reason, clock));
        return penalty;
    }

    /// <summary>
    /// Removes a standing penalty from this stage (delete revocation).
    /// </summary>
    /// <param name="penaltyId">Penalty identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemovePenalty(PenaltyId penaltyId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsurePenaltiesMutable();

        var penalty = FindPenalty(penaltyId)
                      ?? throw new DomainException(
                          $"Penalty '{penaltyId}' was not found.",
                          StageErrorCodes.PenaltyNotFound);

        _penalties.Remove(penalty);
        Raise(new StagePenaltyRemoved(Id, penalty.Id, penalty.EntryId, penalty.PointsDeducted, clock));
    }

    /// <summary>
    /// Finds a penalty by identity, or <see langword="null"/> when absent.
    /// </summary>
    public Penalty? FindPenalty(PenaltyId penaltyId) =>
        _penalties.FirstOrDefault(p => p.Id.Equals(penaltyId));

    private void EnsurePenaltiesMutable()
    {
        if (Status is StageStatus.Completed)
        {
            throw new DomainException(
                $"Penalties cannot be modified when status is '{Status}'.",
                StageErrorCodes.InvalidTransition);
        }
    }
}
