// -----------------------------------------------------------------------
// <copyright file="PublishDraw.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: publish a resolved Draft draw on an already-loaded Stage.
/// </summary>
/// <remarks>
/// Domain owns publish invariants (<see cref="StageDrawService.PublishDraw"/>). Persistence: caller loads
/// the Stage, invokes this use case, then calls <c>IUnitOfWork.SaveChangesAsync</c> once.
/// </remarks>
public static class PublishDraw
{
    /// <summary>
    /// Publishes the draw identified by <paramref name="drawId" /> on <paramref name="stage" />.
    /// </summary>
    /// <param name="stage">Stage that owns the draw.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="drawId">Draw identity.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="stageMatches">Matches of stage.</param>
    public static void Execute(
        Stage stage,
        StageDraws draws,
        DrawId drawId,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        var matches = stageMatches ?? [];
        StructureOperationalExitEditGuard.Ensure(stage, matches, "Draw");

        StageDrawService.PublishDraw(stage, draws, drawId, clock);
    }
}
