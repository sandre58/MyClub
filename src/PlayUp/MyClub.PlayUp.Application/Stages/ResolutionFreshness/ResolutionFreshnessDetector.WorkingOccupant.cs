// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessDetector.WorkingOccupant.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

public static partial class ResolutionFreshnessDetector
{
    private sealed class WorkingOccupant
    {
        public required Guid StageId { get; init; }

        public required StructureResolutionOccupantTarget Target { get; init; }

        public required Guid EntryId { get; init; }

        public required ResolutionProvenanceKind Kind { get; init; }

        public required string SourcePathId { get; set; }

        public required string Fingerprint { get; init; }

        public string? SlotKey { get; private init; }

        public Guid? GroupId { get; private init; }

        public StructureResolutionFreshness State { get; set; }

        public StructureResolutionStalenessCause? Cause { get; set; }

        public StructureResolutionIndeterminacyCause? Indeterminacy { get; set; }

        public Guid? ActionMatchId { get; set; }

        public string? ActionMatchLabel { get; set; }

        public Guid? DependsOnStageId { get; set; }

        /// <summary>
        /// Gets or sets the phase the organizer should open. Distinct from
        /// <see cref="DependsOnStageId"/>, which also carries draw propagation edges.
        /// </summary>
        public Guid? UpstreamStageId { get; set; }

        public HashSet<Guid> DependsOnEntryIds { get; } = [];

        private Guid? ReplayEntryId { get; set; }

        private string? ReplayFingerprint { get; set; }

        public ResolutionSourceAbsence? SourceAbsence { get; set; }

        public Guid? ParsedSourceStageId { get; set; }

        public static WorkingOccupant Create(
            Guid stageId,
            StructureResolutionOccupantTarget target,
            Guid entryId,
            ResolutionProvenance provenance,
            string? slotKey,
            Guid? groupId) =>
            new()
            {
                StageId = stageId,
                Target = target,
                EntryId = entryId,
                Kind = provenance.Kind,
                SourcePathId = provenance.SourcePathId,
                Fingerprint = provenance.UpstreamResultFingerprint,
                SlotKey = slotKey,
                GroupId = groupId
            };

        public void RememberReplay(Guid entryId, string fingerprint)
        {
            ReplayEntryId = entryId;
            ReplayFingerprint = fingerprint;
        }

        public void RememberPath(string sourcePathId) => SourcePathId = sourcePathId;

        public void ClearReplay()
        {
            ReplayEntryId = null;
            ReplayFingerprint = null;
        }

        public void ClearGuidance()
        {
            Indeterminacy = null;
            ActionMatchId = null;
            ActionMatchLabel = null;
        }

        public StructureResolutionOccupantDto ToDto(bool releasable, bool definitive, Stage? stage)
        {
            var cascadeReplaceable = State == StructureResolutionFreshness.Perime
                                     && Kind is ResolutionProvenanceKind.Qualification
                                         or ResolutionProvenanceKind.Progression
                                     && Cause != StructureResolutionStalenessCause.AmontPerime
                                     && ReplayEntryId is not null
                                     && ReplayFingerprint is not null
                                     && !BlocksCascadeReplace(stage);
            return new StructureResolutionOccupantDto(
                Target,
                EntryId,
                Kind,
                SourcePathId,
                State,
                SlotKey,
                GroupId,
                Cause,
                UpstreamStageId,
                Indeterminacy,
                ActionMatchId,
                ActionMatchLabel,
                cascadeReplaceable,
                releasable,
                definitive);
        }

        /// <summary>
        /// True when the clicked slot carries a direct assignment (same rule as cascade origin guard).
        /// Does not walk downstream closure members; preview may still refuse and the client shows a toast.
        /// </summary>
        private bool BlocksCascadeReplace(Stage? stage) =>
            stage is not null
            && Target == StructureResolutionOccupantTarget.Slot
            && SlotKey is not null
                && stage.DirectAssignments.Any(assignment =>
                    string.Equals(assignment.SlotKey, SlotKey, StringComparison.Ordinal));

        public ResolutionOccupantAssessment ToAssessment() =>
            new(
                StageId,
                Target,
                EntryId,
                Kind,
                SourcePathId,
                State,
                Cause,
                SlotKey,
                GroupId,
                DependsOnStageId,
                [.. DependsOnEntryIds],
                ReplayEntryId,
                ReplayFingerprint,
                Indeterminacy,
                ActionMatchId,
                ActionMatchLabel,
                SourceAbsence,
                ParsedSourceStageId);
    }
}
