// -----------------------------------------------------------------------
// <copyright file="StageDraws.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Draw history of one stage, in creation order, with at most one non-cancelled draw.
/// Keyed by the stage identity. Commands that also depend on <see cref="Stage"/> state go through
/// <see cref="StageDrawService"/>.
/// </summary>
public sealed class StageDraws : AggregateRoot<StageId>
{
    private readonly List<Draw> _draws = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="StageDraws"/> class (no draw).
    /// </summary>
    /// <param name="id">The owning stage identity.</param>
    public StageDraws(StageId id)
        : base(id)
    {
    }

    /// <summary>
    /// Gets the draws in creation order, cancelled ones included.
    /// </summary>
    public IReadOnlyList<Draw> Draws => _draws.AsReadOnly();

    /// <summary>
    /// Gets a draw by identity.
    /// </summary>
    /// <param name="drawId">The draw identity.</param>
    /// <returns>The draw.</returns>
    public Draw GetDraw(DrawId drawId) =>
        FindDraw(drawId)
        ?? throw new DomainException($"Draw '{drawId}' was not found.", StageErrorCodes.DrawNotFound);

    /// <summary>
    /// Finds a draw by identity, if any.
    /// </summary>
    /// <param name="drawId">The draw identity.</param>
    /// <returns>The draw, or <see langword="null" />.</returns>
    public Draw? FindDraw(DrawId drawId) =>
        _draws.FirstOrDefault(d => d.Id.Equals(drawId));

    /// <summary>
    /// True when a draw is not cancelled.
    /// </summary>
    internal bool HasActiveDraw() => _draws.Any(draw => draw.Status != DrawStatus.Cancelled);

    /// <summary>
    /// True when any non-cancelled draw has left <see cref="DrawResolutionState.NotResolved"/>
    /// (Resolved or NoSolution): draw rules are locked for that execution cycle.
    /// </summary>
    internal bool HasDrawWithGeneratedResolution() =>
        _draws.Any(draw =>
            draw.Status != DrawStatus.Cancelled
            && draw.Resolution.State != DrawResolutionState.NotResolved);

    internal Draw Create(DrawResolutionKind kind, DrawId drawId, IClock clock)
    {
        if (HasActiveDraw())
        {
            throw new DomainException(
                "A phase cannot have more than one non-cancelled draw.",
                StageErrorCodes.NonCancelledDrawAlreadyExists);
        }

        var draw = new Draw(drawId, kind);
        _draws.Add(draw);
        Raise(new StageDrawCreated(Id, draw.Id, kind, clock));
        return draw;
    }

    internal void RecordResolution(DrawId drawId, DrawResolution resolution, IClock clock)
    {
        GetDraw(drawId).RecordResolution(resolution);
        Raise(new StageDrawResolutionRecorded(Id, drawId, resolution.State, clock));
    }

    internal void MarkNoSolution(DrawId drawId, IClock clock)
    {
        GetDraw(drawId).MarkNoSolution();
        Raise(new StageDrawResolutionRecorded(Id, drawId, DrawResolutionState.NoSolution, clock));
    }

    internal void Publish(DrawId drawId, IClock clock)
    {
        GetDraw(drawId).Publish();
        Raise(new StageDrawPublished(Id, drawId, clock));
    }

    internal void Cancel(DrawId drawId, IClock clock)
    {
        var draw = GetDraw(drawId);
        if (draw.Status == DrawStatus.Cancelled)
        {
            return;
        }

        draw.Cancel();
        Raise(new StageDrawCancelled(Id, drawId, clock));
    }
}
