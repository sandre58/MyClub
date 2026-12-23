// -----------------------------------------------------------------------
// <copyright file="QualificationResolutionApplyWitness.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Verified proof that a qualification Apply has written downstream provenance for a source stage.
/// Only <see cref="Verify"/> can construct an instance. The proof is re-checked against the
/// competition graph at mutation time.
/// </summary>
public sealed class QualificationResolutionApplyWitness
{
    private readonly Stage _source;
    private readonly IReadOnlyList<Stage>? _competitionStages;

    private QualificationResolutionApplyWitness(Stage source, IReadOnlyList<Stage>? competitionStages)
    {
        _source = source;
        _competitionStages = competitionStages;
        SourceStageId = source.Id;
    }

    /// <summary>
    /// Gets the source stage this proof was verified for.
    /// </summary>
    public StageId SourceStageId { get; }

    /// <summary>
    /// Gets a value indicating whether the competition graph currently stores qualification
    /// provenance sourced from <see cref="SourceStageId"/>.
    /// </summary>
    public bool HasAppliedResolution => Detect(_source, _competitionStages);

    /// <summary>
    /// Inspects slots, composition entries, and group resolution provenances for qualification
    /// provenance sourced from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">The stage whose qualification Apply is being proved.</param>
    /// <param name="competitionStages">Competition stages that may hold the Apply, or <see langword="null"/>.</param>
    /// <returns>A witness bound to <paramref name="source"/>.</returns>
    public static QualificationResolutionApplyWitness Verify(
        Stage source,
        IReadOnlyList<Stage>? competitionStages)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new QualificationResolutionApplyWitness(source, competitionStages);
    }

    /// <summary>
    /// Returns whether this proof currently demonstrates an applied qualification resolution for
    /// <paramref name="stage"/>.
    /// </summary>
    /// <param name="stage">The stage attempting the qualification replacement.</param>
    /// <returns>
    /// <see langword="true"/> only when the proof belongs to <paramref name="stage"/> and the
    /// competition graph still stores matching qualification provenance.
    /// </returns>
    internal bool ProvesAppliedResolutionFor(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return SourceStageId.Equals(stage.Id) && Detect(stage, _competitionStages);
    }

    private static bool Detect(Stage source, IReadOnlyList<Stage>? competitionStages)
    {
        if (competitionStages is null)
        {
            return false;
        }

        var prefix = ResolutionPathPrefixBuilder.BuildQualificationSourcePrefix(source.Id);
        foreach (var stage in competitionStages)
        {
            if (stage.Slots.Any(slot => IsQualificationFromSource(slot.ResolutionProvenance, prefix)))
            {
                return true;
            }

            if (stage.CompositionEntries.Any(entry => IsQualificationFromSource(entry.ResolutionProvenance, prefix)))
            {
                return true;
            }

            if (stage.GroupResolutionProvenances.Any(row =>
                    row.ProvenanceKind == ResolutionProvenanceKind.Qualification
                    && row.SourcePathId.StartsWith(prefix, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsQualificationFromSource(ResolutionProvenance? provenance, string prefix) =>
        provenance is { Kind: ResolutionProvenanceKind.Qualification } &&
        provenance.SourcePathId.StartsWith(prefix, StringComparison.Ordinal);
}
