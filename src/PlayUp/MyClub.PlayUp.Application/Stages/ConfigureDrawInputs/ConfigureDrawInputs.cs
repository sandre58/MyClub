// -----------------------------------------------------------------------
// <copyright file="ConfigureDrawInputs.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: configure inputs on a Draft Draw.
/// </summary>
public static class ConfigureDrawInputs
{
    /// <summary>
    /// Configures draw inputs (resets resolution to NotResolved).
    /// </summary>
    /// <param name="stage">Owning stage.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="drawId">Draw identity.</param>
    /// <param name="inputs">Concrete inputs.</param>
    /// <param name="competitionStages">Required for Rerun and Partial feed classification.</param>
    /// <param name="configureIntent">
    /// <see cref="DrawInputsIntent.Rerun"/> enforces a vacant launch grid.
    /// <see cref="DrawInputsIntent.Partial"/> requires the unplaced pool to match free slots.
    /// </param>
    /// <param name="stageMatches">Matches of stage.</param>
    /// <param name="rerunLaunchVacantSlotKeys">
    /// Slot keys treated as vacant for a Rerun launch guard (Refaire redo path).
    /// </param>
    public static void Execute(
        Stage stage,
        StageDraws draws,
        DrawId drawId,
        DrawInputs inputs,
        IReadOnlyList<Stage> competitionStages,
        DrawInputsIntent configureIntent = DrawInputsIntent.Default,
        IReadOnlyList<Match>? stageMatches = null,
        IReadOnlySet<string>? rerunLaunchVacantSlotKeys = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(competitionStages);
        var matches = stageMatches ?? [];
        StructureOperationalExitEditGuard.Ensure(stage, matches, "Draw");

        var draw = draws.GetDraw(drawId);
        if (draw.Status != DrawStatus.Draft)
        {
            throw new ApplicationFailureException(
                $"Draw '{drawId}' must be Draft to configure inputs (status is '{draw.Status}').",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        inputs.EnsureCompatibleWith(draw.Kind);

        switch (configureIntent)
        {
            case DrawInputsIntent.Rerun:
                StageDrawRerunLaunchGuard.Ensure(
                    stage,
                    draws,
                    competitionStages,
                    draw.Kind,
                    rerunLaunchVacantSlotKeys);
                break;
            case DrawInputsIntent.Partial:
                EnsurePartialSlotInputs(stage, draws, draw, inputs, competitionStages);
                break;
        }

        if (draw.Kind == DrawResolutionKind.Group
            && configureIntent is DrawInputsIntent.Default or DrawInputsIntent.Rerun)
        {
            var decision = GroupDrawLaunchRules.Evaluate(stage, competitionStages);
            decision.EnsureAllowed();
            inputs = DrawInputs.ForGroup(
                inputs.Entries,
                potMembership: new PotMembership(decision.Pots!),
                fixedPlacements: configureIntent == DrawInputsIntent.Default ? decision.FixedGroups : []);
        }

        StageDrawService.ConfigureDrawInputs(stage, draws, drawId, inputs, configureIntent);
    }

    private static void EnsurePartialSlotInputs(
        Stage stage,
        StageDraws draws,
        Draw draw,
        DrawInputs inputs,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        if (draw.Kind != DrawResolutionKind.Slot)
        {
            throw new ApplicationFailureException(
                $"Partial draw supports Slot only (kind is '{draw.Kind}').",
                ApplicationErrorCodes.DrawKindNotSupported);
        }

        if (inputs.FixedSlots.Count > 0 || inputs.FixedGroups.Count > 0)
        {
            throw new ApplicationFailureException(
                "Partial draw inputs must not fix existing occupants.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        var scope = SlotPartialDrawPlanner.Compose(stage, draws, competitionStages);
        SlotPartialDrawPlanner.EnsureDrawable(scope);
        if (!SlotPartialDrawPlanner.EntriesMatch(inputs.Entries, scope.UnplacedEntries))
        {
            throw new ApplicationFailureException(
                "Partial draw inputs must be exactly the unplaced teams.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }
    }
}
