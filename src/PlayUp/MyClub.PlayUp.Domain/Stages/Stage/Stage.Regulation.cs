// -----------------------------------------------------------------------
// <copyright file="Stage.Regulation.cs" company="Stéphane ANDRE">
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
    /// Resolves the effective TieFormat for a round using living inheritance.
    /// </summary>
    public static TieFormat ResolveEffectiveTieFormat(Round round, StageRegulation regulation) =>
        TieFormat.ResolveEffective(round.TieFormat, regulation.TieFormat);

    /// <summary>
    /// Resolves the effective TieFormat when no round is available (stage default, else
    /// <see cref="TieFormat.DefaultOneLeg"/>).
    /// </summary>
    public static TieFormat ResolveEffectiveDefault(StageRegulation regulation) =>
        TieFormat.ResolveEffective(null, regulation.TieFormat);

    /// <summary>
    /// Replaces the stage regulation as a whole (specialization). Unbinds heritable parts that change.
    /// Allowed in Draft only (structure locked from Ready).
    /// </summary>
    public void ReplaceRegulation(StageRegulation regulation, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(regulation);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        UnbindChangedMatchParts(Regulation.MatchRules, regulation.MatchRules);
        UnbindChangedStandingParts(Regulation.StandingRules, regulation.StandingRules);

        Regulation = regulation;
        EnsureStandingRulesInvariant();
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces match rules (specialization). Unbinds each Match part whose value changes.
    /// Allowed in Draft only (structure locked from Ready).
    /// </summary>
    public void ReplaceMatchRules(MatchRules matchRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(matchRules);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        UnbindChangedMatchParts(Regulation.MatchRules, matchRules);
        Regulation = Regulation.WithMatchRules(matchRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces standing rules only. Allowed after Start (calculation ≠ structure).
    /// Specialization: unbinds Points and RankingCriteria.
    /// </summary>
    public void ReplaceStandingRules(StandingRules standingRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(standingRules);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStandingRulesMutable();

        if (Regulation.StandingRules is null || StageClassification.IsNonClassifyingPhase(this))
        {
            throw new DomainException(
                "Standing rules cannot be replaced on a non-classifying stage (StandingRules absent).",
                StageErrorCodes.StandingRulesInvariant);
        }

        DefaultsBinding = DefaultsBinding
            .Unbind(HeritableRegulationPart.Points)
            .Unbind(HeritableRegulationPart.RankingCriteria);

        Regulation = Regulation.WithStandingRules(standingRules);
        Raise(new StageStandingRulesReplaced(Id, clock));
    }

    /// <summary>
    /// Gets a value indicating whether replacing the competition regulation updates the bound parts
    /// of this stage.
    /// </summary>
    public bool ReceivesCompetitionDefaults => Status is StageStatus.Draft;

    /// <summary>
    /// Copies bound heritable parts from Competition defaults into this stage's effective regulation.
    /// Never mutates <see cref="DefaultsBinding"/>. No-op when status is not Draft:
    /// a Ready stage is re-synchronised when it returns to Draft (see <see cref="RevertToDraft"/>).
    /// </summary>
    public void PropagateBoundDefaults(Regulation competitionRegulation, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        ArgumentNullException.ThrowIfNull(clock);

        if (!ReceivesCompetitionDefaults)
        {
            return;
        }

        var match = Regulation.MatchRules;
        var duration = DefaultsBinding.IsBound(HeritableRegulationPart.MatchDuration)
            ? CloneMatchDuration(competitionRegulation.MatchRules.Duration)
            : match.Duration;
        var administrative = DefaultsBinding.IsBound(HeritableRegulationPart.AdministrativeResult)
            ? CloneAdministrative(competitionRegulation.MatchRules.AdministrativeResultPolicy)
            : match.AdministrativeResultPolicy;
        var extraTime = DefaultsBinding.IsBound(HeritableRegulationPart.ExtraTime)
            ? CloneExtraTime(competitionRegulation.MatchRules.ExtraTimePolicy)
            : match.ExtraTimePolicy;
        var shootout = DefaultsBinding.IsBound(HeritableRegulationPart.PenaltyShootout)
            ? CloneShootout(competitionRegulation.MatchRules.PenaltyShootoutPolicy)
            : match.PenaltyShootoutPolicy;

        var nextMatch = new MatchRules(duration, administrative, extraTime, shootout);
        var nextStanding = Regulation.StandingRules;

        if (nextStanding is not null)
        {
            var points = DefaultsBinding.IsBound(HeritableRegulationPart.Points)
                ? ClonePoints(competitionRegulation.StandingRules.Points)
                : nextStanding.Points;
            var criteria = DefaultsBinding.IsBound(HeritableRegulationPart.RankingCriteria)
                ? competitionRegulation.StandingRules.RankingCriteria
                : nextStanding.RankingCriteria;
            var headToHeadMode = DefaultsBinding.IsBound(HeritableRegulationPart.RankingCriteria)
                ? competitionRegulation.StandingRules.HeadToHeadMode
                : nextStanding.HeadToHeadMode;
            nextStanding = new StandingRules(points, criteria, headToHeadMode);
        }

        var previous = Regulation;
        Regulation = previous.WithMatchRules(nextMatch);
        if (nextStanding is not null)
        {
            Regulation = Regulation.WithStandingRules(nextStanding);
        }

        if (!Regulation.Equals(previous))
        {
            Raise(new StageRegulationReplaced(Id, clock));
        }
    }

    /// <summary>
    /// Rebinds a heritable part to Competition defaults (copies value + marks bound).
    /// Domain primitive — no Host/SPA surface.
    /// </summary>
    public void BindToCompetition(HeritableRegulationPart part, Regulation competitionRegulation, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        switch (part)
        {
            case HeritableRegulationPart.MatchDuration:
                Regulation = Regulation.WithMatchRules(
                    new MatchRules(
                        CloneMatchDuration(competitionRegulation.MatchRules.Duration),
                        Regulation.MatchRules.AdministrativeResultPolicy,
                        Regulation.MatchRules.ExtraTimePolicy,
                        Regulation.MatchRules.PenaltyShootoutPolicy));
                break;
            case HeritableRegulationPart.ExtraTime:
                Regulation = Regulation.WithMatchRules(
                    new MatchRules(
                        Regulation.MatchRules.Duration,
                        Regulation.MatchRules.AdministrativeResultPolicy,
                        CloneExtraTime(competitionRegulation.MatchRules.ExtraTimePolicy),
                        Regulation.MatchRules.PenaltyShootoutPolicy));
                break;
            case HeritableRegulationPart.PenaltyShootout:
                Regulation = Regulation.WithMatchRules(
                    new MatchRules(
                        Regulation.MatchRules.Duration,
                        Regulation.MatchRules.AdministrativeResultPolicy,
                        Regulation.MatchRules.ExtraTimePolicy,
                        CloneShootout(competitionRegulation.MatchRules.PenaltyShootoutPolicy)));
                break;
            case HeritableRegulationPart.AdministrativeResult:
                Regulation = Regulation.WithMatchRules(
                    new MatchRules(
                        Regulation.MatchRules.Duration,
                        CloneAdministrative(competitionRegulation.MatchRules.AdministrativeResultPolicy),
                        Regulation.MatchRules.ExtraTimePolicy,
                        Regulation.MatchRules.PenaltyShootoutPolicy));
                break;
            case HeritableRegulationPart.Points:
                EnsureStandingPresentForBind();
                Regulation = Regulation.WithStandingRules(
                    new StandingRules(
                        ClonePoints(competitionRegulation.StandingRules.Points),
                        [.. Regulation.StandingRules!.RankingCriteria],
                        Regulation.StandingRules.HeadToHeadMode));
                break;
            case HeritableRegulationPart.RankingCriteria:
                EnsureStandingPresentForBind();
                Regulation = Regulation.WithStandingRules(
                    new StandingRules(
                        Regulation.StandingRules!.Points,
                        [.. competitionRegulation.StandingRules.RankingCriteria],
                        competitionRegulation.StandingRules.HeadToHeadMode));
                break;
            default:
                throw new DomainException(
                    $"Unknown heritable regulation part '{part}'.",
                    StageErrorCodes.RegulationPartInvalid);
        }

        DefaultsBinding = DefaultsBinding.Bind(part);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Clears standing rules (Cup/KO alignment). Draft only.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void ClearStandingRules(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        if (Regulation.StandingRules is null)
        {
            return;
        }

        Regulation = Regulation.WithStandingRules(null);
        EnsureStandingRulesInvariant();
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Seeds standing rules from competition defaults when absent (classifying phases).
    /// Allowed in Draft only (structure locked from Ready). No-op when standing already present.
    /// </summary>
    /// <param name="standingDefaults">Competition standing defaults .</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void SeedStandingRules(StandingRules standingDefaults, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(standingDefaults);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        if (Regulation.StandingRules is not null)
        {
            return;
        }

        Regulation = Regulation.WithStandingRules(standingDefaults);
        EnsureStandingRulesInvariant();
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces the stage default tie format. Rounds without an override inherit this value live;
    /// it is not copied when a round is added. Draft always when structure is mutable; Ready only
    /// when there is no effective change (see <see cref="EnsureTieFormatMutationAllowed"/>).
    /// The Application layer refuses Ready stages with attached matches via
    /// <c>Application.TieFormatFrozenByMatches</c>.
    /// </summary>
    /// <param name="tieFormat">The new default tie format, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceDefaultTieFormat(TieFormat? tieFormat, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureTieFormatMutationAllowed(
            true,
            tieFormat,
            EmptyRoundTieEdits);
        Regulation = Regulation.WithTieFormat(tieFormat);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Ensures a combined TieFormat edit is allowed: Draft always (structure mutable);
    /// Ready only when every effective default and round format stays unchanged; otherwise StructureLocked.
    /// </summary>
    public void EnsureTieFormatMutationAllowed(
        bool replaceDefault,
        TieFormat? defaultTieFormat,
        IReadOnlyDictionary<RoundId, TieFormat?> roundEdits)
    {
        ArgumentNullException.ThrowIfNull(roundEdits);

        switch (Status)
        {
            case StageStatus.Draft:
                EnsureStructureMutable();
                return;
            case StageStatus.Ready when AllEffectiveTieFormatsUnchanged(replaceDefault, defaultTieFormat, roundEdits):
                return;
            case StageStatus.Ready:
                throw new DomainException(
                    $"Structure cannot be modified when status is '{Status}'.",
                    StageErrorCodes.StructureLocked);
            default:
                EnsureStructureMutable();
                break;
        }
    }

    private static MatchDuration CloneMatchDuration(MatchDuration source) =>
        new(source.DurationPerPeriod, source.NumberOfPeriods, source.HalfTimeDuration);

    private static AdministrativeResultPolicy CloneAdministrative(AdministrativeResultPolicy source) =>
        new(source.ForfeitWinnerGoals, source.ForfeitLoserGoals);

    private static ExtraTimePolicy? CloneExtraTime(ExtraTimePolicy? source) =>
        source is null ? null : new ExtraTimePolicy(source.DurationPerPeriod, source.NumberOfPeriods);

    private static PenaltyShootoutPolicy? CloneShootout(PenaltyShootoutPolicy? source) =>
        source is null ? null : new PenaltyShootoutPolicy(source.InitialKicksPerTeam);

    private static PointsPolicy ClonePoints(PointsPolicy source) =>
        new(source.WinPoints, source.DrawPoints, source.LossPoints);

    private void UnbindChangedMatchParts(MatchRules before, MatchRules after)
    {
        if (!before.Duration.Equals(after.Duration))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.MatchDuration);
        }

        if (!Equals(before.ExtraTimePolicy, after.ExtraTimePolicy))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.ExtraTime);
        }

        if (!Equals(before.PenaltyShootoutPolicy, after.PenaltyShootoutPolicy))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.PenaltyShootout);
        }

        if (!before.AdministrativeResultPolicy.Equals(after.AdministrativeResultPolicy))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.AdministrativeResult);
        }
    }

    private void UnbindChangedStandingParts(StandingRules? before, StandingRules? after)
    {
        if (before is null && after is null)
        {
            return;
        }

        if (before is null || after is null)
        {
            DefaultsBinding = DefaultsBinding
                .Unbind(HeritableRegulationPart.Points)
                .Unbind(HeritableRegulationPart.RankingCriteria);
            return;
        }

        if (!before.Points.Equals(after.Points))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.Points);
        }

        if (!before.RankingCriteria.SequenceEqual(after.RankingCriteria)
            || before.HeadToHeadMode != after.HeadToHeadMode)
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.RankingCriteria);
        }
    }

    private void EnsureStandingPresentForBind()
    {
        if (Regulation.StandingRules is null)
        {
            throw new DomainException(
                "Standing rules cannot be bound on a stage without StandingRules.",
                StageErrorCodes.StandingRulesInvariant);
        }
    }

    private void EnsureStandingRulesMutable()
    {
        if (Capabilities.CanEditStandingRules)
        {
            return;
        }

        throw new DomainException(
            Status is StageStatus.Ready
                ? "Standing rules cannot be replaced while the stage is ready."
                : $"Standing rules cannot be modified when status is '{Status}'.",
            StageErrorCodes.StandingRulesLocked);
    }

    /// <summary>
    /// Enforces standing presence against current topology: classifying ⇒ Standing present; knockout ⇒ Standing absent.
    /// Unstructured stages impose no presence constraint (seed may exist before ConfigureStructure).
    /// </summary>
    private void EnsureStandingRulesInvariant()
    {
        if (StageClassification.IsClassifyingPhase(this) && Regulation.StandingRules is null)
        {
            throw new DomainException(
                "A classifying stage must have StandingRules.",
                StageErrorCodes.StandingRulesInvariant);
        }

        if (StageClassification.IsNonClassifyingPhase(this) && Regulation.StandingRules is not null)
        {
            throw new DomainException(
                "A non-classifying (knockout) stage must not have StandingRules.",
                StageErrorCodes.StandingRulesInvariant);
        }
    }
}
