// -----------------------------------------------------------------------
// <copyright file="GenerateDrawResolution.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: generate a Draw resolution and record it (or MarkNoSolution).
/// Does not Publish, Apply, or Cancel. Soft Preferred violations are returned, not persisted on Draw.
/// </summary>
public static class GenerateDrawResolution
{
    /// <summary>
    /// Generates a resolution for a Draft draw and records the outcome on the Stage.
    /// </summary>
    /// <param name="stage">Stage that owns the Draw.</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="drawId">Draw identity.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">
    /// When set, a Slot pool that is exactly the unplaced teams is drawn into free slots only.
    /// </param>
    /// <param name="slotTargets">Required for Slot kind (destination slot keys).</param>
    /// <param name="groupTargets">Required for Group kind (destination group identities).</param>
    /// <param name="constraintContext">Optional maps for Group (association) constraints.</param>
    /// <param name="seed">Optional RNG seed (Application builds <see cref="SeededRandomSource"/>).</param>
    /// <param name="randomSource">Optional injected source; when null, uses seed or <see cref="SystemRandomSource"/>.</param>
    /// <param name="stageMatches">Matches of stage.</param>
    /// <returns>The generation result (also recorded on the Draw; soft violations not persisted).</returns>
    public static DrawGenerationResult Execute(
        Stage stage,
        StageDraws draws,
        DrawId drawId,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<string>? slotTargets = null,
        IReadOnlyList<GroupId>? groupTargets = null,
        DrawConstraintContext? constraintContext = null,
        int? seed = null,
        IRandomSource? randomSource = null,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);
        var matches = stageMatches ?? [];
        StructureOperationalExitEditGuard.Ensure(stage, matches, "Draw");

        var draw = draws.GetDraw(drawId);
        EnsureDraftMutable(draw);

        if (draw.Inputs is null)
        {
            throw new ApplicationFailureException(
                $"Draw '{draw.Id}' requires configured inputs before generation.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        slotTargets = NarrowPartialSlotTargets(stage, draws, draw, slotTargets, competitionStages);
        EnsureSlotTargetsExistOnStage(stage, draw.Kind, slotTargets);
        EnsureGroupTargetsExistOnStage(stage, draw.Kind, groupTargets);

        var request = BuildRequest(
            stage,
            draw,
            stage.Regulation.DrawRules,
            slotTargets,
            groupTargets,
            constraintContext ?? DrawConstraintContext.Empty,
            ResolveRandomSource(seed, randomSource),
            competitionStages);

        var result = DrawResolutionGenerator.Generate(request);
        if (result.IsResolved
            && draw.Kind == DrawResolutionKind.Group
            && DrawConsumptionConformance.GroupResolutionDiverges(
                stage,
                draw.Inputs.FixedGroups,
                result.Resolution!.GroupResults))
        {
            throw new ApplicationFailureException(
                $"Draw '{draw.Id}' is obsolete for consumption on stage '{stage.Id}'.",
                ApplicationErrorCodes.DrawObsoleteForConsumption);
        }

        if (result.IsNoSolution)
        {
            StageDrawService.MarkDrawNoSolution(stage, draws, drawId, clock);
        }
        else
        {
            StageDrawService.RecordDrawResolution(stage, draws, drawId, result.Resolution!, clock);
        }

        return result;
    }

    /// <summary>
    /// When inputs intent is Partial, generation targets only free slots.
    /// Default and Rerun keep explicit caller targets even when the pool matches unplaced teams.
    /// </summary>
    private static IReadOnlyList<string>? NarrowPartialSlotTargets(
        Stage stage,
        StageDraws draws,
        Draw draw,
        IReadOnlyList<string>? slotTargets,
        IReadOnlyList<Stage>? competitionStages)
    {
        if (!SlotCupRedoPath.UsesPartialGeneration(draw)
            || competitionStages is null
            || draw.Inputs is null)
        {
            return slotTargets;
        }

        var scope = SlotPartialDrawPlanner.Compose(stage, draws, competitionStages);
        if (!SlotPartialDrawPlanner.EntriesMatch(draw.Inputs.Entries, scope.UnplacedEntries))
        {
            return slotTargets;
        }

        SlotPartialDrawPlanner.EnsureDrawable(scope);
        return scope.VacantSlotKeys;
    }

    private static void EnsureDraftMutable(Draw draw)
    {
        if (draw.Status != DrawStatus.Draft)
        {
            throw new ApplicationFailureException(
                $"Draw '{draw.Id}' must be Draft to generate (status is '{draw.Status}').",
                ApplicationErrorCodes.DrawGenerationFailure);
        }
    }

    private static void EnsureSlotTargetsExistOnStage(
        Stage stage,
        DrawResolutionKind kind,
        IReadOnlyList<string>? slotTargets)
    {
        if (kind != DrawResolutionKind.Slot || slotTargets is null || slotTargets.Count == 0)
        {
            return;
        }

        foreach (var target in slotTargets)
        {
            if (stage.FindSlot(target) is null)
            {
                throw new ApplicationFailureException(
                    $"Slot target '{target}' was not found on stage '{stage.Id}'.",
                    ApplicationErrorCodes.DrawGenerationFailure);
            }
        }
    }

    private static void EnsureGroupTargetsExistOnStage(
        Stage stage,
        DrawResolutionKind kind,
        IReadOnlyList<GroupId>? groupTargets)
    {
        if (kind != DrawResolutionKind.Group || groupTargets is null || groupTargets.Count == 0)
        {
            return;
        }

        foreach (var groupId in groupTargets)
        {
            if (stage.FindGroup(groupId) is null)
            {
                throw new ApplicationFailureException(
                    $"Group target '{groupId}' was not found on stage '{stage.Id}'.",
                    ApplicationErrorCodes.DrawGenerationFailure);
            }
        }
    }

    private static DrawGenerationRequest BuildRequest(
        Stage stage,
        Draw draw,
        DrawRules? drawRules,
        IReadOnlyList<string>? slotTargets,
        IReadOnlyList<GroupId>? groupTargets,
        DrawConstraintContext constraintContext,
        IRandomSource randomSource,
        IReadOnlyList<Stage> competitionStages)
    {
        var inputs = draw.Inputs!;
        var constraints = drawRules?.Constraints
                              .Where(c => IsConstraintApplicable(draw.Kind, c))
                              .ToArray()
                          ?? [];

        if (draw.Kind == DrawResolutionKind.Group && drawRules?.PotRules is null)
        {
            throw new ApplicationFailureException(
                $"Draw '{draw.Id}' requires PotRules on Stage regulation for Group generation.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        IReadOnlyList<int>? groupCapacities = null;
        IReadOnlyDictionary<GroupId, int>? reservedGroupSeats = null;
        if (draw.Kind != DrawResolutionKind.Group || groupTargets is not { Count: > 0 })
        {
            return new DrawGenerationRequest(
                draw.Kind,
                inputs.Entries,
                constraints,
                constraintContext,
                randomSource,
                slotTargets,
                inputs.FixedSlots,
                groupTargets,
                drawRules?.PotRules?.NumberOfPots,
                inputs.PotMembership,
                inputs.FixedGroups,
                groupCapacities,
                reservedGroupSeats);
        }

        groupCapacities =
        [
            .. groupTargets.Select(groupId => stage.GetGroup(groupId).Capacity)
        ];
        reservedGroupSeats = groupTargets.ToDictionary(
            groupId => groupId,
            groupId => GroupPendingFeeds.CountUnresolved(stage, competitionStages, groupId));

        return new DrawGenerationRequest(
            draw.Kind,
            inputs.Entries,
            constraints,
            constraintContext,
            randomSource,
            slotTargets,
            inputs.FixedSlots,
            groupTargets,
            drawRules?.PotRules?.NumberOfPots,
            inputs.PotMembership,
            inputs.FixedGroups,
            groupCapacities,
            reservedGroupSeats);
    }

    /// <summary>
    /// Filters DrawRules constraints to those applicable for the generation kind.
    /// Group: MaxSameAssociationPerGroup. SameAssociationAvoidance / SameGroup / SameTeam never passed.
    /// </summary>
    private static bool IsConstraintApplicable(DrawResolutionKind kind, DrawConstraint constraint) =>
        constraint.ConstraintType switch
        {
            DrawConstraintType.MaxSameAssociationPerGroup => kind == DrawResolutionKind.Group,
            DrawConstraintType.SameTeamAvoidance
                or DrawConstraintType.SameGroupAvoidance
                or DrawConstraintType.SameAssociationAvoidance => false,
            _ => false
        };

    private static IRandomSource ResolveRandomSource(int? seed, IRandomSource? randomSource) =>
        randomSource ?? (seed is null ? new SystemRandomSource() : new SeededRandomSource(seed.Value));
}
