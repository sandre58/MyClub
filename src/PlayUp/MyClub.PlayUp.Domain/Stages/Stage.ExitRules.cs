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
    /// Replaces qualification rules. Draft or Ready while no qualification Apply is proved.
    /// Destinations target peer-stage population or Place — cannot target this stage.
    /// Caller enforces production and downstream-consumer guards.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceQualificationRules(QualificationRules? qualificationRules, IClock clock) =>
        ReplaceQualificationRules(qualificationRules, clock, applyWitness: null);

    /// <summary>
    /// Replaces qualification rules. Without a verified Apply witness, Draft or Ready.
    /// With a witness that currently proves this stage has applied downstream qualification
    /// resolution, any status except Completed. A witness that does not prove Apply cannot
    /// widen the operational gate.
    /// Destinations target peer-stage population or Place — cannot target this stage.
    /// Caller enforces production and downstream-consumer guards.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="applyWitness">
    /// Verified Apply proof for this stage, or <see langword="null"/> when no proof is supplied.
    /// </param>
    public void ReplaceQualificationRules(
        QualificationRules? qualificationRules,
        IClock clock,
        QualificationResolutionApplyWitness? applyWitness)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureQualificationRulesMutable(applyWitness);
        ApplyQualificationRulesReplacement(qualificationRules, clock);
    }

    private void EnsureQualificationRulesMutable(QualificationResolutionApplyWitness? applyWitness)
    {
        if (applyWitness is not null && !applyWitness.SourceStageId.Equals(Id))
        {
            throw new ArgumentException(
                "The qualification Apply witness belongs to a different stage.",
                nameof(applyWitness));
        }

        if (applyWitness is not null && applyWitness.ProvesAppliedResolutionFor(this))
        {
            if (Capabilities.CanEditQualificationAfterApply)
            {
                return;
            }

            throw new DomainException(
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
                StageErrorCodes.StructureLocked);
        }

        EnsureOperationalExitRulesMutable();
    }

    private void ApplyQualificationRulesReplacement(QualificationRules? qualificationRules, IClock clock)
    {
        if (qualificationRules is not null)
        {
            if (qualificationRules.Paths.Any(path => path.Destination.StageId.Equals(Id)))
            {
                throw new DomainException(
                    "Qualification destination cannot target the source stage.",
                    RulesErrorCodes.QualificationSameStageDestination);
            }

            QualificationGroupCapacityGuard.Ensure(
                [.. _groups.Select(group => (group.Id, group.Capacity))],
                qualificationRules);
        }

        Regulation = Regulation.WithQualificationRules(qualificationRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces progression rules. Draft or Ready.
    /// Each path source must be a known <see cref="BracketPair.PairKey"/> (Cup structural identity).
    /// Destinations cannot target this stage. Cross-stage Place destinations are validated by
    /// <see cref="Competitions.CompetitionStructure"/>.
    /// Caller enforces production and downstream-consumer guards.
    /// </summary>
    /// <param name="progressionRules">The new progression rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceProgressionRules(ProgressionRules? progressionRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureProgressionRulesReplacementAllowed(progressionRules);
        Regulation = Regulation.WithProgressionRules(progressionRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Rejects a progression replacement that violates local stage invariants.
    /// </summary>
    /// <param name="progressionRules">The proposed progression rules, or <see langword="null" />.</param>
    internal void EnsureProgressionRulesReplacementAllowed(ProgressionRules? progressionRules)
    {
        EnsureOperationalExitRulesMutable();

        if (progressionRules is null)
        {
            return;
        }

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
    }

    /// <summary>
    /// Replaces placement award rules. Draft or Ready.
    /// Each path fixture must belong to this stage.
    /// Distinct from <see cref="ReplaceProgressionRules"/> — awards final ranks, does not feed slots.
    /// </summary>
    /// <param name="placementAwardRules">The new placement award rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplacePlacementAwardRules(PlacementAwardRules? placementAwardRules, IClock clock)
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
