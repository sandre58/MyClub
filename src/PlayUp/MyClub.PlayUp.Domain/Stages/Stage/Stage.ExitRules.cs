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
        if (applyWitness?.SourceStageId.Equals(Id) == false)
        {
            throw new ArgumentException(
                "The qualification Apply witness belongs to a different stage.",
                nameof(applyWitness));
        }

        if (applyWitness?.ProvesAppliedResolutionFor(this) == true)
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
    /// <param name="finalRankingRules">The new placement award rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceFinalRankingRules(FinalRankingRules? finalRankingRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyFinalRankingRulesReplacement(finalRankingRules, clock);
    }

    private void ApplyFinalRankingRulesReplacement(FinalRankingRules? finalRankingRules, IClock clock)
    {
        if (finalRankingRules is not null)
        {
            foreach (var path in finalRankingRules.Paths)
            {
                EnsureStructuralConfrontationSource(
                    path.SourcePairKey,
                    RulesErrorCodes.FinalRankingRulesInvalid);
            }
        }

        Regulation = Regulation.WithFinalRankingRules(finalRankingRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Returns this stage's progression rules without the paths matching <paramref name="isRemoved"/>,
    /// dropping each affected intent as a whole.
    /// </summary>
    /// <param name="isRemoved">Selects the paths to remove.</param>
    /// <returns>Remaining rules, or <see langword="null"/> when nothing remains.</returns>
    public ProgressionRules? ProgressionRulesWithout(Func<ProgressionPath, bool> isRemoved)
    {
        ArgumentNullException.ThrowIfNull(isRemoved);
        return Regulation.ProgressionRules?.WithoutPaths(
            isRemoved,
            (intent, path) => intent.Outcome == path.Outcome && IsProgressionSource(path, intent.RoundId));
    }

    /// <summary>
    /// Tells whether <paramref name="path"/> starts from a confrontation of <paramref name="roundId"/>.
    /// Without a cup tree, an intent expands over every pair.
    /// </summary>
    /// <param name="path">A progression path of this stage.</param>
    /// <param name="roundId">The round of an intent.</param>
    /// <returns><see langword="true"/> when the path source belongs to the round.</returns>
    public bool IsProgressionSource(ProgressionPath path, RoundId roundId)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (CupShape is not { } shape)
        {
            return true;
        }

        var pair = FindBracketPair(path.SourcePairKey);
        return pair is not null
               && CupBracketRoundMapping.ResolveRoundOwningPair(_rounds, shape, _bracketPairs, pair)?.Id
                   .Equals(roundId) == true;
    }
}
