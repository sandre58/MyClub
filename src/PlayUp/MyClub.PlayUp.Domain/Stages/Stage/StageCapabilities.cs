// -----------------------------------------------------------------------
// <copyright file="StageCapabilities.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Lifecycle capabilities of a stage, derived only from its status and topology.
/// A pure query: reading a flag does not throw.
/// </summary>
public readonly record struct StageCapabilities
{
    /// <summary>
    /// Builds capabilities for a status and topology.
    /// </summary>
    /// <param name="status">The stage status.</param>
    /// <param name="isProgressiveTopology">
    /// <see langword="true"/> when the stage has a cup shape or is Swiss.
    /// </param>
    /// <param name="isSwiss"><see langword="true"/> when Swiss settings are present.</param>
    /// <returns>The derived capabilities.</returns>
    public static StageCapabilities For(StageStatus status, bool isProgressiveTopology, bool isSwiss) =>
        new(status, isProgressiveTopology, isSwiss);

    private StageCapabilities(StageStatus status, bool isProgressiveTopology, bool isSwiss)
    {
        Status = status;
        IsProgressiveTopology = isProgressiveTopology;
        IsSwiss = isSwiss;
    }

    /// <summary>
    /// Gets the status these capabilities were derived from.
    /// </summary>
    public StageStatus Status { get; }

    /// <summary>
    /// Gets a value indicating whether the topology may keep producing matches after start
    /// (a persisted cup tree, or Swiss).
    /// </summary>
    public bool IsProgressiveTopology { get; }

    /// <summary>
    /// Gets a value indicating whether the stage is Swiss.
    /// </summary>
    public bool IsSwiss { get; }

    /// <summary>
    /// Gets a value indicating whether structure authoring is open. Draft only.
    /// </summary>
    public bool CanEditStructure => Status is StageStatus.Draft;

    /// <summary>
    /// Gets a value indicating whether operational authoring is open
    /// (draws, manual group seats, qualification while not yet applied). Draft or Ready.
    /// </summary>
    public bool CanEditOperationalAuthoring =>
        Status is StageStatus.Draft or StageStatus.Ready;

    /// <summary>
    /// Gets a value indicating whether qualification rules may be replaced after an applied resolution.
    /// Any status except Completed.
    /// </summary>
    public bool CanEditQualificationAfterApply => Status is not StageStatus.Completed;

    /// <summary>
    /// Gets a value indicating whether fixtures and match attachments may be added.
    /// Draft or Ready, and also Running on a progressive topology (cup tree or Swiss).
    /// </summary>
    public bool CanProduceMatches =>
        Status is StageStatus.Draft or StageStatus.Ready
        || (Status is StageStatus.Running && IsProgressiveTopology);

    /// <summary>
    /// Gets a value indicating whether match-production fixtures and matchdays may be removed.
    /// Draft or Ready. Running stays add-only, including on a progressive topology.
    /// </summary>
    public bool CanRemoveMatchProduction =>
        Status is StageStatus.Draft or StageStatus.Ready;

    /// <summary>
    /// Gets a value indicating whether standing rules may be replaced.
    /// Draft, Running, or Suspended. Ready and Completed refuse.
    /// </summary>
    public bool CanEditStandingRules =>
        Status is StageStatus.Draft or StageStatus.Running or StageStatus.Suspended;

    /// <summary>
    /// Gets a value indicating whether a slot occupant or form path may be resolved.
    /// Any status except Completed.
    /// </summary>
    public bool CanEditResolution => Status is not StageStatus.Completed;

    /// <summary>
    /// Gets a value indicating whether the display name may be renamed.
    /// Any status except Completed.
    /// </summary>
    public bool CanRenameDisplayName => Status is not StageStatus.Completed;

    /// <summary>
    /// Gets a value indicating whether standing penalties may be added or removed.
    /// Any status except Completed.
    /// </summary>
    public bool CanEditPenalties => Status is not StageStatus.Completed;

    /// <summary>
    /// Gets a value indicating whether a Swiss bye may be recorded.
    /// Swiss, and any status except Completed.
    /// </summary>
    public bool CanRecordSwissBye => IsSwiss && Status is not StageStatus.Completed;

    /// <summary>
    /// Gets a value indicating whether a Swiss round may be materialized or removed.
    /// Swiss, and Draft, Ready, or Running. Suspended and Completed refuse.
    /// </summary>
    public bool CanMaterializeSwissRound =>
        IsSwiss && Status is StageStatus.Draft or StageStatus.Ready or StageStatus.Running;

    /// <summary>
    /// Returns whether <paramref name="transition"/> is allowed from <see cref="Status"/>.
    /// </summary>
    /// <param name="transition">The lifecycle command.</param>
    /// <returns><see langword="true"/> when <see cref="StageLifecycleTransitions"/> allows it.</returns>
    public bool CanTransition(StageTransition transition) =>
        StageLifecycleTransitions.IsAllowed(Status, transition);
}
