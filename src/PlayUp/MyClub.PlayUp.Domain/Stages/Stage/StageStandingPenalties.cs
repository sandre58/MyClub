// -----------------------------------------------------------------------
// <copyright file="StageStandingPenalties.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Standing penalties of one stage (points deducted from an entry's standing in that stage).
/// Owned by the penalties aggregate, not by <see cref="Stage"/>; keyed by the stage identity.
/// </summary>
public sealed class StageStandingPenalties : AggregateRoot<StageId>
{
    private readonly List<Penalty> _penalties = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="StageStandingPenalties"/> class (no penalties).
    /// </summary>
    /// <param name="id">The owning stage identity.</param>
    public StageStandingPenalties(StageId id)
        : base(id)
    {
    }

    /// <summary>
    /// Gets the penalties in insertion order.
    /// </summary>
    public IReadOnlyList<Penalty> Penalties => _penalties.AsReadOnly();

    /// <summary>
    /// Adds a standing points deduction for an entry (mutable until the stage is Completed).
    /// </summary>
    /// <param name="capabilities">The owning stage's capabilities (penalty edits are refused when Completed).</param>
    /// <param name="entryId">Targeted competition entry.</param>
    /// <param name="pointsDeducted">Points to deduct (&gt; 0).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="reason">Optional free-text reason (traceability only).</param>
    /// <returns>The created penalty.</returns>
    public Penalty AddPenalty(
        StageCapabilities capabilities,
        EntryId entryId,
        int pointsDeducted,
        IClock clock,
        string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsurePenaltiesMutable(capabilities);

        var penalty = new Penalty(PenaltyId.New(), entryId, pointsDeducted, reason);
        _penalties.Add(penalty);
        Raise(new StagePenaltyAdded(Id, penalty.Id, penalty.EntryId, penalty.PointsDeducted, penalty.Reason, clock));
        return penalty;
    }

    /// <summary>
    /// Removes a standing penalty from this stage (delete revocation).
    /// </summary>
    /// <param name="capabilities">The owning stage's capabilities (penalty edits are refused when Completed).</param>
    /// <param name="penaltyId">Penalty identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemovePenalty(StageCapabilities capabilities, PenaltyId penaltyId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsurePenaltiesMutable(capabilities);

        var penalty = FindPenalty(penaltyId)
                      ?? throw new DomainException(
                          $"Penalty '{penaltyId}' was not found.",
                          StageErrorCodes.PenaltyNotFound);

        _penalties.Remove(penalty);
        Raise(new StagePenaltyRemoved(Id, penalty.Id, penalty.EntryId, penalty.PointsDeducted, clock));
    }

    /// <summary>
    /// Finds a penalty by identity, or <see langword="null" /> when absent.
    /// </summary>
    /// <param name="penaltyId">Penalty identity.</param>
    /// <returns>The penalty, or <see langword="null" />.</returns>
    public Penalty? FindPenalty(PenaltyId penaltyId) =>
        _penalties.FirstOrDefault(p => p.Id.Equals(penaltyId));

    private static void EnsurePenaltiesMutable(StageCapabilities capabilities)
    {
        if (capabilities.CanEditPenalties)
        {
            return;
        }

        throw new DomainException(
            "Penalties cannot be modified when the stage is completed.",
            StageErrorCodes.PenaltiesLocked);
    }
}
