// -----------------------------------------------------------------------
// <copyright file="PublishDraw.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: publish a resolved Draft draw on an already-loaded Stage.
/// </summary>
/// <remarks>
/// Domain owns publish invariants (<see cref="Stage.PublishDraw"/>). Persistence: caller loads
/// the Stage, invokes this use case, then calls <c>IUnitOfWork.SaveChangesAsync</c> once.
/// </remarks>
public static class PublishDraw
{
    /// <summary>
    /// Publishes the draw identified by <paramref name="drawId"/> on <paramref name="stage"/>.
    /// </summary>
    /// <param name="stage">Stage that owns the draw.</param>
    /// <param name="drawId">Draw identity.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="stageMatches">Matches of stage.</param>
    /// <param name="competition">Owning competition when publishing a Swiss draw.</param>
    /// <param name="competitionStages">Competition stages when publishing a Swiss draw.</param>
    public static void Execute(
        Stage stage,
        DrawId drawId,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null,
        Competition? competition = null,
        IReadOnlyList<Stage>? competitionStages = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        StructureOperationalExitEditGuard.Ensure(stage, stageMatches, "Draw");

        var draw = stage.GetDraw(drawId);
        if (draw.Kind == DrawResolutionKind.Swiss)
        {
            if (competition is null || competitionStages is null)
            {
                throw new ArgumentException(
                    "Swiss draw publish requires competition and competition stages.",
                    nameof(competition));
            }

            if (!SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(
                    draw,
                    competition,
                    stage,
                    competitionStages))
            {
                throw new ApplicationFailureException(
                    "Swiss draw is obsolete for consumption on this stage.",
                    ApplicationErrorCodes.DrawObsoleteForConsumption);
            }
        }

        stage.PublishDraw(drawId, clock);
    }
}
