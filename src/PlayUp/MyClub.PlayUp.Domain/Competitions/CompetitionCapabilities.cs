// -----------------------------------------------------------------------
// <copyright file="CompetitionCapabilities.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Competitions;

/// <summary>
/// Stage-write capabilities of a competition, derived only from its status.
/// They apply on top of <see cref="Stages.StageCapabilities"/>. A pure query: reading a flag does not throw.
/// </summary>
public readonly record struct CompetitionCapabilities
{
    /// <summary>
    /// Builds capabilities for a status.
    /// </summary>
    /// <param name="status">The competition status.</param>
    /// <returns>The derived capabilities.</returns>
    public static CompetitionCapabilities For(CompetitionStatus status) => new(status);

    private CompetitionCapabilities(CompetitionStatus status) => Status = status;

    /// <summary>
    /// Gets the status these capabilities were derived from.
    /// </summary>
    public CompetitionStatus Status { get; }

    /// <summary>
    /// Gets a value indicating whether the stage list and the form of a stage may change. Draft or Ready.
    /// </summary>
    public bool CanChangeStructure => Status is CompetitionStatus.Draft or CompetitionStatus.Ready;

    /// <summary>
    /// Gets a value indicating whether a progressive topology (cup tree or Swiss) may produce or remove
    /// matches. Draft, Ready, or Running.
    /// </summary>
    public bool CanProgress =>
        Status is CompetitionStatus.Draft or CompetitionStatus.Ready or CompetitionStatus.Running;

    /// <summary>
    /// Gets a value indicating whether stages accept writes other than a rename.
    /// Any status except Completed and Archived.
    /// </summary>
    public bool CanOperate => Status is not (CompetitionStatus.Completed or CompetitionStatus.Archived);

    /// <summary>
    /// Gets a value indicating whether a stage may be renamed. Any status except Archived.
    /// </summary>
    public bool CanRenameStage => Status is not CompetitionStatus.Archived;
}
