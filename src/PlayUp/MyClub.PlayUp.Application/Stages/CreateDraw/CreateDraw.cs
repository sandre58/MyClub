// -----------------------------------------------------------------------
// <copyright file="CreateDraw.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: create a Draft Draw on a Stage.
/// </summary>
public static class CreateDraw
{
    /// <summary>
    /// Creates a Draft draw of the given resolution kind.
    /// </summary>
    /// <param name="stage">Stage the draw is created for.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="kind">Resolution kind (Slot or Group).</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">
    /// Competition phases. Required for a Groups draw so inbound feeds are counted before the draft exists.
    /// </param>
    /// <param name="stageMatches">Matches of stage.</param>
    /// <param name="intent">
    /// Groups <see cref="DrawInputsIntent.Rerun"/> runs <see cref="StageDrawRerunLaunchGuard"/> before the draft
    /// exists. Other intents do not.
    /// </param>
    /// <returns>The created draw.</returns>
    public static Draw Execute(
        Stage stage,
        StageDraws draws,
        DrawResolutionKind kind,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match>? stageMatches = null,
        DrawInputsIntent intent = DrawInputsIntent.Default)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(draws);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);
        var matches = stageMatches ?? [];
        StructureOperationalExitEditGuard.Ensure(stage, matches, "Draw");
        EnsureDrawRulesEngaged(stage);
        if (kind != DrawResolutionKind.Group
            || draws.Draws.Any(draw => draw.Status != DrawStatus.Cancelled))
        {
            return StageDrawService.CreateDraw(stage, draws, kind, clock);
        }

        GroupDrawLaunchRules.Evaluate(stage, competitionStages).EnsureAllowed();
        if (intent == DrawInputsIntent.Rerun)
        {
            StageDrawRerunLaunchGuard.Ensure(stage, draws, competitionStages, kind);
        }

        return StageDrawService.CreateDraw(stage, draws, kind, clock);
    }

    private static void EnsureDrawRulesEngaged(Stage stage)
    {
        if (stage.Regulation.DrawRules is not null)
        {
            return;
        }

        throw new ApplicationFailureException(
            $"Draw cannot be created on stage '{stage.Name.Value}' without DrawRules.",
            ApplicationErrorCodes.DrawRulesRequired);
    }
}
