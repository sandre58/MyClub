// -----------------------------------------------------------------------
// <copyright file="CompetitionStructure.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.Competitions;

/// <summary>
/// Competition-level view of loaded stages used to compute verified inbound feeds
/// and to orchestrate cross-stage feed mutations.
/// </summary>
public sealed partial class CompetitionStructure
{
    private readonly IReadOnlyList<Stage> _stages;

    private CompetitionStructure(IReadOnlyList<Stage> stages) => _stages = stages;

    /// <summary>
    /// Gets the loaded stages that form this competition topology.
    /// </summary>
    public IReadOnlyList<Stage> Stages => _stages;

    /// <summary>
    /// Builds a structure from a competition and the stages loaded for it.
    /// </summary>
    /// <param name="competition">Competition whose <see cref="Competition.StageIds"/> must all be present.</param>
    /// <param name="stages">Loaded competition stages, including read-only loads.</param>
    /// <returns>A verified competition structure.</returns>
    /// <exception cref="DomainException">A stage referenced by the competition is missing from <paramref name="stages"/>.</exception>
    public static CompetitionStructure Create(Competition competition, IReadOnlyList<Stage> stages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);

        if (competition.StageIds.Any(stageId => stages.All(stage => !stage.Id.Equals(stageId))))
        {
            throw new DomainException(
                "Competition stage context is incomplete.",
                StageErrorCodes.CompetitionContextIncomplete);
        }

        return new CompetitionStructure(stages);
    }

    /// <summary>
    /// Builds a structure holding only <paramref name="stage"/>, to materialize a stage that no slot feed can target yet.
    /// </summary>
    /// <param name="stage">Stage without any slot.</param>
    /// <returns>A competition structure limited to <paramref name="stage"/>.</returns>
    /// <exception cref="DomainException">The stage already has slots, so the full competition context is required.</exception>
    public static CompetitionStructure CreateForUnfedStage(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return stage.Slots.Count == 0
            ? new CompetitionStructure([stage])
            : throw new DomainException(
                "Competition stage context is incomplete.",
                StageErrorCodes.CompetitionContextIncomplete);
    }

    /// <summary>
    /// Builds a structure from already-loaded stages without competition completeness validation.
    /// </summary>
    /// <param name="stages">Loaded stages that participate in feed topology.</param>
    /// <returns>A competition structure over <paramref name="stages"/>.</returns>
    internal static CompetitionStructure FromLoadedStages(IReadOnlyList<Stage> stages)
    {
        ArgumentNullException.ThrowIfNull(stages);
        return new CompetitionStructure(stages);
    }

    /// <summary>
    /// Aggregates inbound feeds from loaded stages without competition completeness validation.
    /// </summary>
    internal static InboundFeeds ComputeInboundFeeds(IReadOnlyList<Stage> stages, StageId targetStageId)
    {
        ArgumentNullException.ThrowIfNull(stages);
        return FromLoadedStages(stages).GetInboundFeedsFor(targetStageId);
    }

    /// <summary>
    /// Aggregates inbound progression and qualification feeds that target <paramref name="targetStageId"/>.
    /// </summary>
    /// <param name="targetStageId">Stage whose inbound feeds are requested.</param>
    /// <returns>Verified inbound feeds bound to <paramref name="targetStageId"/>.</returns>
    public InboundFeeds GetInboundFeedsFor(StageId targetStageId)
    {
        var progressionSlotKeys = new HashSet<string>(StringComparer.Ordinal);
        var qualificationSlotKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var source in _stages)
        {
            if (source.Id.Equals(targetStageId))
            {
                continue;
            }

            CollectProgressionSlotKeys(source, targetStageId, progressionSlotKeys);
            CollectQualificationSlotKeys(source, targetStageId, qualificationSlotKeys);
        }

        return new InboundFeeds(targetStageId, progressionSlotKeys, qualificationSlotKeys);
    }

    private static void CollectProgressionSlotKeys(
        Stage source,
        StageId targetStageId,
        HashSet<string> slotKeys)
    {
        if (source.Regulation.ProgressionRules is not { } rules)
        {
            return;
        }

        foreach (var path in rules.Paths)
        {
            if (path.Destination.StageId.Equals(targetStageId) && path.Destination.SlotKey is not null)
            {
                slotKeys.Add(SlotKey.Create(path.Destination.SlotKey).Value);
            }
        }
    }

    private static void CollectQualificationSlotKeys(
        Stage source,
        StageId targetStageId,
        HashSet<string> slotKeys)
    {
        if (source.Status == StageStatus.Completed)
        {
            return;
        }

        if (source.Regulation.QualificationRules is not { } rules)
        {
            return;
        }

        foreach (var path in rules.Paths)
        {
            if (path.Destination.StageId.Equals(targetStageId) && path.Destination.SlotKey is not null)
            {
                slotKeys.Add(SlotKey.Create(path.Destination.SlotKey).Value);
            }
        }
    }
}
