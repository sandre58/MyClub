// -----------------------------------------------------------------------
// <copyright file="OrganizerProblemSemanticsResolver.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Maps existing read-model codes to organizer-problem semantics, including shared lifecycle gates.
/// </summary>
public static class OrganizerProblemSemanticsResolver
{
    private const string CycleDetectedCanon = CompetitionFlowAnalyzer.CycleDetected;

    public static OrganizerProblemReadDto? TryFromLifecycleTransition(
        string? transitionCode,
        string? disabledReasonCode,
        IReadOnlyList<string>? structureIssues)
    {
        if (string.IsNullOrEmpty(transitionCode) || string.IsNullOrEmpty(disabledReasonCode))
        {
            return null;
        }

        switch (transitionCode)
        {
            case OverviewAssembler.ActionCompleteStage
                when disabledReasonCode == CompleteStage.ReasonOpenMatches:
                return new OrganizerProblemReadDto(
                    CompleteStage.ReasonOpenMatches,
                    OrganizerProblemSemanticLevels.Gate,
                    [OverviewAssembler.ActionCompleteStage],
                    CompleteStage.ReasonOpenMatches);
            case OverviewAssembler.ActionPrepareStage
                when disabledReasonCode == StructureStageLifecycleAssembler.DisabledStructureGraphInvalid:
                {
                    var canon = ResolveFirstGraphGateIssue(structureIssues)
                                ?? StructureViewAssembler.BlockerStructureGraphInvalid;
                    return new OrganizerProblemReadDto(
                        canon,
                        OrganizerProblemSemanticLevels.Gate,
                        [OverviewAssembler.ActionPrepareStage],
                        StructureStageLifecycleAssembler.DisabledStructureGraphInvalid);
                }

            case OverviewAssembler.ActionPrepareStage when disabledReasonCode == CompetitionFlowAnalyzer.CycleDetected:
                return PrepareGate(CycleDetectedCanon, disabledReasonCode);
            case OverviewAssembler.ActionPrepareStage
                when disabledReasonCode == CompetitionFlowAnalyzer.OverCapacityEdge:
                return PrepareGate(CompetitionFlowAnalyzer.OverCapacityEdge, disabledReasonCode);
            default:
                return null;
        }
    }

    public static OrganizerProblemReadDto? TryFromAttentionSource(string source) =>
        source switch
        {
            NeedsAttentionAssembler.SourceQualificationPending => new OrganizerProblemReadDto(
                NeedsAttentionAssembler.SourceQualificationPending,
                OrganizerProblemSemanticLevels.Attention,
                [],
                NeedsAttentionAssembler.SourceQualificationPending,
                OverviewAssembler.ActionApplyQualification),
            StructurePresentedStageDiagnostics.PresentedAwaitingInboundQualification =>
                new OrganizerProblemReadDto(
                    StructurePresentedStageDiagnostics.PresentedAwaitingInboundQualification,
                    OrganizerProblemSemanticLevels.Attention,
                    [],
                    StructurePresentedStageDiagnostics.PresentedAwaitingInboundQualification),
            StructureStageLifecycleAssembler.DisabledIncompleteEntryRound
                or StructureStageLifecycleAssembler.DisabledNoDeterminedConfrontations
                or StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations
                or StructureStageLifecycleAssembler.DisabledNoExploitableInitialConfrontations
                or StructureStageLifecycleAssembler.DisabledPhaseRosterIncomplete
                or StructureStageLifecycleAssembler.DisabledGroupsNotReady
                or StructureStageLifecycleAssembler.DisabledCompetitionBelowMinimumTeams =>
                TryFromStartTransitionBlocker(source),
            _ => null
        };

    public static OrganizerProblemReadDto? TryFromStartTransitionBlocker(string disabledReasonCode) =>
        disabledReasonCode switch
        {
            StructureStageLifecycleAssembler.DisabledIncompleteEntryRound
                or StructureStageLifecycleAssembler.DisabledNoDeterminedConfrontations =>
                new OrganizerProblemReadDto(
                    disabledReasonCode,
                    OrganizerProblemSemanticLevels.Gate,
                    [OverviewAssembler.ActionStartStage],
                    disabledReasonCode),
            StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations
                or StructureStageLifecycleAssembler.DisabledNoExploitableInitialConfrontations
                or StructureStageLifecycleAssembler.DisabledPhaseRosterIncomplete
                or StructureStageLifecycleAssembler.DisabledGroupsNotReady
                or StructureStageLifecycleAssembler.DisabledCompetitionBelowMinimumTeams =>
                new OrganizerProblemReadDto(
                    disabledReasonCode,
                    OrganizerProblemSemanticLevels.Gate,
                    [OverviewAssembler.ActionStartStage],
                    disabledReasonCode),
            _ => null
        };

    public static OrganizerProblemReadDto? TryFromStructureIssue(string issueCode) =>
        issueCode == CompetitionFlowAnalyzer.CycleDetected
            ? new OrganizerProblemReadDto(
                CycleDetectedCanon,
                OrganizerProblemSemanticLevels.Gate,
                [OverviewAssembler.ActionPrepareStage],
                issueCode)
            : null;

    public static IReadOnlyList<OrganizerProblemReadDto> CollectStructureIssueSemantics(
        IReadOnlyList<string>? structureIssues) =>
        structureIssues is not { Count: > 0 }
            ? []
            : structureIssues.Distinct(StringComparer.Ordinal).Select(TryFromStructureIssue)
                .OfType<OrganizerProblemReadDto>().ToList();

    private static OrganizerProblemReadDto PrepareGate(string canon, string transport) =>
        new(
            canon,
            OrganizerProblemSemanticLevels.Gate,
            [OverviewAssembler.ActionPrepareStage],
            transport);

    private static string? ResolveFirstGraphGateIssue(IReadOnlyList<string>? structureIssues) =>
        structureIssues?.FirstOrDefault(CompetitionFlowAnalyzer.IsStructureGraphGateIssue);
}
