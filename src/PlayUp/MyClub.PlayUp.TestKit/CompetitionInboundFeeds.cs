// -----------------------------------------------------------------------
// <copyright file="CompetitionInboundFeeds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.TestKit;

/// <summary>
/// Builds verified <see cref="InboundFeeds"/> through <see cref="CompetitionStructure"/> for tests.
/// </summary>
public static class CompetitionInboundFeeds
{
    private static readonly DateTimeOffset DefaultEpoch =
        new(2026, 8, 16, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Computes inbound feeds for <paramref name="target"/> from the given competition stages.
    /// </summary>
    /// <param name="target">Stage whose inbound feeds are requested.</param>
    /// <param name="competitionStages">Stages that participate in the competition context.</param>
    /// <returns>Verified inbound feeds bound to <paramref name="target"/>.</returns>
    public static InboundFeeds For(Stage target, IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var stages = competitionStages.Any(stage => stage.Id.Equals(target.Id))
            ? competitionStages
            : [target, .. competitionStages];
        var clock = new FixedClock(DefaultEpoch);
        var competition = Competition.Create(
            new CompetitionName("Test"),
            RegulationPacks.Standard(),
            target.CompetitionId,
            clock);
        foreach (var stage in stages)
        {
            if (!competition.StageIds.Contains(stage.Id))
            {
                competition.AddStage(stage.Id, clock);
            }
        }

        return CompetitionStructure.Create(competition, stages).GetInboundFeedsFor(target.Id);
    }

    private static CompetitionStructure StructureFor(
        Stage anchor,
        IReadOnlyList<Stage> competitionStages,
        IClock clock)
    {
        var stages = competitionStages.Any(stage => stage.Id.Equals(anchor.Id))
            ? competitionStages
            : [anchor, .. competitionStages];
        return CompetitionStructure.Create(CompetitionOwning(clock, stages), stages);
    }

    /// <summary>
    /// Computes inbound feeds for <paramref name="target"/> from the given competition stages.
    /// </summary>
    /// <param name="target">Stage whose inbound feeds are requested.</param>
    /// <param name="competitionStages">Stages that participate in the competition context.</param>
    /// <returns>Verified inbound feeds bound to <paramref name="target"/>.</returns>
    public static InboundFeeds For(Stage target, params Stage[] competitionStages) =>
        For(target, (IReadOnlyList<Stage>)competitionStages);

    /// <summary>
    /// Replaces progression rules through <see cref="CompetitionStructure"/>.
    /// </summary>
    public static void ReplaceProgressionRules(
        Stage source,
        ProgressionRules? rules,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);
        StructureFor(source, competitionStages, clock).ReplaceProgressionRules(source, rules, clock);
    }

    /// <summary>
    /// Materializes a cup tree through <see cref="CompetitionStructure"/>.
    /// </summary>
    public static void MaterializeCupTree(
        Stage stage,
        CupShape shape,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);
        StructureFor(stage, competitionStages, clock).MaterializeCupTree(stage, shape, clock);
    }

    /// <summary>
    /// Replaces a cup-tree shape through <see cref="CompetitionStructure"/>.
    /// </summary>
    public static void ReplaceCupTreeShape(
        Stage stage,
        CupShape shape,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);
        StructureFor(stage, competitionStages, clock).ReplaceCupTreeShape(stage, shape, clock);
    }

    /// <summary>
    /// Creates a Draft competition that owns <paramref name="stages"/>.
    /// </summary>
    public static Competition CompetitionOwning(IClock clock, IReadOnlyList<Stage> stages) =>
        CompetitionOwning(clock, [.. stages]);

    /// <summary>
    /// Creates a Draft competition that owns <paramref name="stages"/> so Application use cases
    /// can build <see cref="CompetitionStructure"/>.
    /// </summary>
    /// <param name="clock">Clock used for competition events.</param>
    /// <param name="stages">Stages to attach; the first stage supplies the competition identity.</param>
    /// <returns>A competition whose <see cref="Competition.StageIds"/> match <paramref name="stages"/>.</returns>
    public static Competition CompetitionOwning(IClock clock, params Stage[] stages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(stages);
        if (stages.Length == 0)
        {
            throw new ArgumentException("At least one stage is required.", nameof(stages));
        }

        var competition = Competition.Create(
            new CompetitionName("Test"),
            RegulationPacks.Standard(),
            stages[0].CompetitionId,
            clock);
        foreach (var stage in stages)
        {
            if (!competition.StageIds.Contains(stage.Id))
            {
                competition.AddStage(stage.Id, clock);
            }
        }

        return competition;
    }
}
