// -----------------------------------------------------------------------
// <copyright file="Stage.ExitRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Replaces qualification rules. Draft only (structure locked from Ready).
    /// Destinations target peer-stage population or Place — cannot target this stage.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceQualificationRules(QualificationRules? qualificationRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        ApplyQualificationRulesReplacement(qualificationRules, clock);
    }

    /// <summary>
    /// Replaces qualification rules while the stage is <see cref="StageStatus.Draft"/> or
    /// <see cref="StageStatus.Ready"/> (operational exit edit). Caller enforces production and downstream-consumer
    /// guards.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceQualificationRulesOperationally(QualificationRules? qualificationRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyQualificationRulesReplacement(qualificationRules, clock);
    }

    /// <summary>
    /// Replaces qualification rules on a non-completed stage after a qualification Apply.
    /// Caller proves the Apply and still enforces downstream-consumer and applied-draw guards.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceQualificationRulesAfterAppliedResolution(QualificationRules? qualificationRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (Status is StageStatus.Completed)
        {
            throw new DomainException(
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
                StageErrorCodes.StructureLocked);
        }

        ApplyQualificationRulesReplacement(qualificationRules, clock);
    }

    private void ApplyQualificationRulesReplacement(QualificationRules? qualificationRules, IClock clock)
    {
        if (qualificationRules is not null)
        {
            if (qualificationRules.Paths.Any(path => path.Destination.StageId.Equals(Id)))
            {
                throw new DomainException(
                    "Qualification destination cannot target the source stage.",
                    RulesErrorCodes.QualificationRulesInvalid);
            }

            QualificationGroupCapacityGuard.Ensure(
                [.. _groups.Select(group => (group.Id, group.Capacity))],
                qualificationRules);
        }

        Regulation = Regulation.WithQualificationRules(qualificationRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces progression rules. Draft only (structure locked from Ready).
    /// Each path source must be a known <see cref="BracketPair.PairKey"/> (Cup structural identity).
    /// Local Place destinations must reference an existing slot and must not conflict with a direct assignment.
    /// Cross-stage Place is allowed when SlotKey exists on the destination stage form (validated at Prepare/Apply).
    /// </summary>
    /// <param name="progressionRules">The new progression rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="competitionStages">Sibling stages for cross-phase slot validation.</param>
    public void ReplaceProgressionRules(
        ProgressionRules? progressionRules,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        ApplyProgressionRulesReplacement(progressionRules, clock, competitionStages);
    }

    /// <summary>
    /// Replaces progression rules while the stage is <see cref="StageStatus.Draft"/> or
    /// <see cref="StageStatus.Ready"/> (operational exit edit). Caller enforces production and downstream-consumer
    /// guards.
    /// </summary>
    /// <param name="progressionRules">The new progression rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="competitionStages">Sibling stages for cross-phase slot validation.</param>
    public void ReplaceProgressionRulesOperationally(
        ProgressionRules? progressionRules,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyProgressionRulesReplacement(progressionRules, clock, competitionStages);
    }

    private void ApplyProgressionRulesReplacement(
        ProgressionRules? progressionRules,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (progressionRules is not null)
        {
            foreach (var path in progressionRules.Paths)
            {
                EnsureStructuralConfrontationSource(path.SourcePairKey);
                EnsureProgressionThirdPlaceExitForbidden(path.SourcePairKey);
                EnsureWinnerPathOnChampionshipTerminal(path);

                if (path.Destination.StageId.Equals(Id))
                {
                    throw new DomainException(
                        "Progression destination cannot target the source stage.",
                        RulesErrorCodes.ProgressionSameStageDestination);
                }
            }

            validateCrossStageSlotDestinations(progressionRules, competitionStages);
        }

        SyncCrossPhaseProgressionRegistrations(progressionRules, competitionStages);

        Regulation = Regulation.WithProgressionRules(progressionRules);
        Raise(new StageRegulationReplaced(Id, clock));
        return;

        void validateCrossStageSlotDestinations(ProgressionRules rules, IReadOnlyList<Stage> stages)
        {
            foreach (var path in rules.Paths)
            {
                var destination = path.Destination;
                if (destination.SlotKey is null)
                {
                    continue;
                }

                var destinationStage = stages.FirstOrDefault(s => s.Id.Equals(destination.StageId));
                if (destinationStage is null)
                {
                    throw new DomainException(
                        $"Stage '{destination.StageId}' was not found in the competition context.",
                        StageErrorCodes.InvalidConfiguration);
                }

                var slotKey = SlotKey.Create(destination.SlotKey).Value;
                if (destinationStage.FindSlot(slotKey) is null)
                {
                    throw new DomainException(
                        $"Slot '{slotKey}' was not found.",
                        StageErrorCodes.SlotNotFound);
                }

                if (destinationStage.DirectAssignments.Any(a =>
                        string.Equals(a.SlotKey, slotKey, StringComparison.Ordinal)))
                {
                    throw new DomainException(
                        $"Slot '{slotKey}' already has a direct assignment.",
                        StageErrorCodes.SlotFeedConflict);
                }

                destinationStage.EnsurePlaceableSlotTarget(slotKey);
            }
        }
    }

    /// <summary>
    /// Replaces placement award rules. Draft only (structure locked from Ready).
    /// Each path fixture must belong to this stage.
    /// Distinct from <see cref="ReplaceProgressionRules"/> — awards final ranks, does not feed slots.
    /// </summary>
    /// <param name="placementAwardRules">The new placement award rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplacePlacementAwardRules(PlacementAwardRules? placementAwardRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        ApplyPlacementAwardRulesReplacement(placementAwardRules, clock);
    }

    /// <summary>
    /// Replaces placement award rules while the stage is Draft or Ready (operational attribution edit).
    /// </summary>
    /// <param name="placementAwardRules">The new placement award rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplacePlacementAwardRulesOperationally(PlacementAwardRules? placementAwardRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyPlacementAwardRulesReplacement(placementAwardRules, clock);
    }

    private void ApplyPlacementAwardRulesReplacement(PlacementAwardRules? placementAwardRules, IClock clock)
    {
        if (placementAwardRules is not null)
        {
            foreach (var path in placementAwardRules.Paths)
            {
                EnsureStructuralConfrontationSource(
                    path.SourcePairKey,
                    RulesErrorCodes.PlacementAwardRulesInvalid);
            }
        }

        Regulation = Regulation.WithPlacementAwardRules(placementAwardRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }
}
