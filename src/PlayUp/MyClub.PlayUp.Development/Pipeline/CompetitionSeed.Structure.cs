// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.Structure.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Pipeline;

public sealed partial class CompetitionSeed
{
    /// <summary>Replaces the regulation (<c>ReplaceRegulation</c>) from the current one.</summary>
    /// <param name="build">Builds the replacement from the current regulation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ReplaceRegulationAsync(
        Func<Regulation, Regulation> build,
        CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceRegulationAsync(Id, build, cancellationToken: cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Configures the primary stage (<c>ConfigureStructure</c>).</summary>
    /// <param name="intent">Structure intent (championship, groups, cup, swiss).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ConfigureAsync(
        StructureIntent intent,
        CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromMinutes(5));
        var (result, _) = await _useCases.ConfigureStructureAsync(Id, intent, cancellationToken).ConfigureAwait(false);
        PrimaryStageId = result.Stage.Id;
        CurrentStageId = result.Stage.Id;
        return this;
    }

    /// <summary>Appends a stage to the competition (<c>AddCompetitionStage</c>); focus is unchanged.</summary>
    /// <param name="intent">Structure of the new stage.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The new stage identity.</returns>
    public async Task<StageId> AddStageAsync(StructureIntent intent, CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromMinutes(5));
        var (stage, _) = await _useCases.AddCompetitionStageAsync(Id, intent, cancellationToken).ConfigureAwait(false);
        return stage.Id;
    }

    /// <summary>Sets the current stage's first round to a single leg decided on penalties (<c>ReplaceRoundTieFormat</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UseSingleLegAsync(CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        await _useCases.ReplaceRoundTieFormatAsync(
                stage.Id,
                stage.Rounds[0].Id,
                new TieFormat(TieFormat.SingleLeg, false, penaltyShootoutRule: new PenaltyShootoutRule()),
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Confrontation formats of the current knockout stage (<c>ReplaceStageDefaultTieFormat</c>, then
    /// <c>ReplaceRoundTieFormat</c> per round in bracket order).
    /// </summary>
    /// <param name="defaultTie">Stage default format.</param>
    /// <param name="roundTies">One format per round, first round first; fewer leaves later rounds on the default.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UseTieFormatsAsync(
        TieFormat defaultTie,
        IReadOnlyList<TieFormat> roundTies,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageDefaultTieFormatAsync(stage.Id, defaultTie, cancellationToken)
            .ConfigureAwait(false);
        var rounds = stage.Rounds.OrderBy(round => round.CupTreeRoundNumber ?? int.MaxValue).ToArray();
        for (var index = 0; index < roundTies.Count; index++)
        {
            await _useCases.ReplaceRoundTieFormatAsync(stage.Id, rounds[index].Id, roundTies[index], cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Standing rules of the current stage (<c>ReplaceStageStandingRules</c>).</summary>
    /// <param name="standingRules">Points policy and ranking criteria.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ReplaceStandingRulesAsync(
        StandingRules standingRules,
        CancellationToken cancellationToken = default)
    {
        await _useCases.ReplaceStageStandingRulesAsync(RequireStage(), standingRules, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// FORGED: applies a Domain mutation to <paramref name="stageId" /> directly, without the product's use cases
    /// and their gates. Only for QA anomalies the product refuses to build (e.g. a qualification aimed at a stage
    /// that does not exist); never for a state the product can reach. The only tracked load in the builder: every
    /// other read is read-only, because a use case refuses to start its locked write with a stage or match
    /// already tracked.
    /// </summary>
    /// <param name="stageId">Stage to mutate.</param>
    /// <param name="forge">The Domain mutation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ForgeStageAsync(
        StageId stageId,
        Action<Stage, IClock> forge,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(forge);
        var stage = await _context.Stages.GetByIdForUpdateAsync(stageId, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
        Tick(TimeSpan.FromMinutes(5));
        forge(stage, _context.Clock);
        await _context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // The forged stage stays tracked after the save: later use cases must load it inside their lock.
        _context.UnitOfWork.ClearTrackedChanges();
        return this;
    }

    /// <summary>Engages Random draw rules on the current stage (<c>ReplaceStageDrawRules</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UseRandomDrawRulesAsync(CancellationToken cancellationToken = default)
    {
        await _useCases.ReplaceStageDrawRulesAsync(RequireStage(), new DrawRules(DrawMode.Random), cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Random draw rules with <paramref name="potCount" /> pots (<c>ReplaceStageDrawRules</c>).</summary>
    /// <param name="potCount">Number of pots.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UsePotDrawRulesAsync(
        int potCount,
        CancellationToken cancellationToken = default) =>
        await UsePotDrawRulesAsync(potCount, null, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Random draw rules with <paramref name="potCount" /> pots and optional constraints
    /// (<c>ReplaceStageDrawRules</c>).
    /// </summary>
    /// <param name="potCount">Number of pots.</param>
    /// <param name="constraints">Optional draw constraints (e.g. <c>MaxSameAssociationPerGroup</c>).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UsePotDrawRulesAsync(
        int potCount,
        IReadOnlyList<DrawConstraint>? constraints,
        CancellationToken cancellationToken = default)
    {
        await _useCases.ReplaceStageDrawRulesAsync(
                RequireStage(),
                new DrawRules(DrawMode.Random, potRules: new PotRules(potCount), constraints: constraints),
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }
}
