// -----------------------------------------------------------------------
// <copyright file="InboundFeeds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Verified inbound progression and qualification feeds that target slots of one stage.
/// </summary>
public sealed class InboundFeeds
{
    private readonly HashSet<string> _progressionSlotKeys;
    private readonly HashSet<string> _qualificationSlotKeys;

    /// <summary>
    /// Initializes a new instance of the <see cref="InboundFeeds"/> class.
    /// Construction is limited to <see cref="Competitions.CompetitionStructure"/>.
    /// </summary>
    /// <param name="targetStageId">Stage whose slots the feeds target.</param>
    /// <param name="progressionSlotKeys">Normalized slot keys fed by inbound progression.</param>
    /// <param name="qualificationSlotKeys">Normalized slot keys fed by inbound qualification.</param>
    internal InboundFeeds(
        StageId targetStageId,
        IEnumerable<string> progressionSlotKeys,
        IEnumerable<string> qualificationSlotKeys)
    {
        ArgumentNullException.ThrowIfNull(progressionSlotKeys);
        ArgumentNullException.ThrowIfNull(qualificationSlotKeys);

        TargetStageId = targetStageId;
        _progressionSlotKeys = Normalize(progressionSlotKeys);
        _qualificationSlotKeys = Normalize(qualificationSlotKeys);
        ProgressionSlotKeys = _progressionSlotKeys;
        QualificationSlotKeys = _qualificationSlotKeys;
    }

    /// <summary>
    /// Gets the stage whose slots these inbound feeds target.
    /// </summary>
    public StageId TargetStageId { get; }

    /// <summary>
    /// Gets the slot keys of <see cref="TargetStageId"/> fed by inbound progression.
    /// </summary>
    public IReadOnlySet<string> ProgressionSlotKeys { get; }

    /// <summary>
    /// Gets slot keys of <see cref="TargetStageId"/> fed by inbound qualification from a source that is not <see cref="StageStatus.Completed"/>.
    /// </summary>
    public IReadOnlySet<string> QualificationSlotKeys { get; }

    /// <summary>
    /// Whether an inbound progression path targets <paramref name="slotKey"/>.
    /// </summary>
    /// <param name="slotKey">Slot key to inspect.</param>
    /// <returns><see langword="true"/> when a progression feed targets the slot.</returns>
    public bool IsFedByProgression(SlotKey slotKey) =>
        _progressionSlotKeys.Contains(SlotKey.Create(slotKey).Value);

    /// <summary>
    /// Whether an inbound qualification path from a non-completed source targets <paramref name="slotKey"/>.
    /// </summary>
    /// <param name="slotKey">Slot key to inspect.</param>
    /// <returns><see langword="true"/> when assignment must be refused for a qualification feed.</returns>
    public bool IsFedByQualification(SlotKey slotKey) =>
        _qualificationSlotKeys.Contains(SlotKey.Create(slotKey).Value);

    private static HashSet<string> Normalize(IEnumerable<string> slotKeys)
    {
        var normalized = new HashSet<string>(StringComparer.Ordinal);
        foreach (var slotKey in slotKeys)
        {
            normalized.Add(SlotKey.Create(slotKey).Value);
        }

        return normalized;
    }
}
