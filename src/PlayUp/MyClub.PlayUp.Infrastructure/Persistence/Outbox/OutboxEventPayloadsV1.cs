// -----------------------------------------------------------------------
// <copyright file="OutboxEventPayloadsV1.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Infrastructure.Persistence.Outbox;

internal static class OutboxEventPayloadsV1;

internal sealed record CompetitionArchivedV1(string CompetitionId);

internal sealed record CompetitionCompletedV1(string CompetitionId, string Mode);

internal sealed record CompetitionCreatedV1(string CompetitionId);

internal sealed record CompetitionDeletedV1(string CompetitionId);

internal sealed record CompetitionDeclaredMemberAddedV1(string CompetitionId, string EntryId, string MemberId, string Role);

internal sealed record CompetitionDeclaredMemberRemovedV1(string CompetitionId, string EntryId, string MemberId);

internal sealed record CompetitionDeclaredMemberRenamedV1(string CompetitionId, string EntryId, string MemberId);

internal sealed record CompetitionEntryAddedV1(string CompetitionId, string EntryId, string TeamId);

internal sealed record CompetitionEntryDeletedV1(string CompetitionId, string EntryId, string TeamId);

internal sealed record CompetitionEntryPresentationUpdatedV1(string CompetitionId, string EntryId);

internal sealed record CompetitionEntryRenamedV1(string CompetitionId, string EntryId);

internal sealed record CompetitionEntryWithdrawnV1(string CompetitionId, string EntryId, string TeamId);

internal sealed record CompetitionPreparedV1(string CompetitionId);

internal sealed record CompetitionPresentationUpdatedV1(string CompetitionId, string? LogoMediaId);

internal sealed record CompetitionRegulationReplacedV1(string CompetitionId);

internal sealed record CompetitionRenamedV1(string CompetitionId);

internal sealed record CompetitionResumedV1(string CompetitionId);

internal sealed record CompetitionRevertedToDraftV1(string CompetitionId);

internal sealed record CompetitionScheduleSetV1(string CompetitionId, DateTimeOffset? ScheduledStart, DateTimeOffset? ScheduledEnd);

internal sealed record CompetitionStageAddedV1(string CompetitionId, string StageId);

internal sealed record CompetitionStageOrderChangedV1(string CompetitionId, IReadOnlyList<string> StageIds);

internal sealed record CompetitionStageRemovedV1(string CompetitionId, string StageId);

internal sealed record CompetitionStartedV1(string CompetitionId);

internal sealed record CompetitionSuspendedV1(string CompetitionId);

internal sealed record MatchCancelledV1(string MatchId);

internal sealed record MatchCreatedV1(string MatchId, string CompetitionId, string StageId, string? HomeEntryId, string? AwayEntryId);

internal sealed record MatchFinishedV1(string MatchId, string ResultType, OutboxScoreV1 Score);

internal sealed record MatchFinishedResultInvalidatedV1(string MatchId);

internal sealed record MatchParticipantReplacedV1(string MatchId, string Side, string PreviousEntryId, string EntryId);

internal sealed record MatchParticipantResolvedV1(string MatchId, string Side, string EntryId);

internal sealed record MatchParticipantUnresolvedV1(string MatchId, string Side, string EntryId);

internal sealed record MatchParticipationAddedV1(string MatchId, string MemberId, string Side, string CompositionStatus, int? JerseyNumber);

internal sealed record MatchParticipationJerseyNumberChangedV1(string MatchId, string MemberId, int? JerseyNumber);

internal sealed record MatchParticipationRemovedV1(string MatchId, string MemberId);

internal sealed record MatchParticipationStatusChangedV1(string MatchId, string MemberId, string CompositionStatus);

internal sealed record MatchPostponedV1(string MatchId);

internal sealed record MatchPostponementLiftedV1(string MatchId);

internal sealed record MatchRecordedDisciplinaryEventAddedV1(string MatchId, string DisciplinaryEventId, string MemberId, string Type);

internal sealed record MatchRecordedDisciplinaryEventCorrectedV1(string MatchId, string DisciplinaryEventId, string MemberId, string Type);

internal sealed record MatchRecordedDisciplinaryEventRemovedV1(string MatchId, string DisciplinaryEventId);

internal sealed record MatchRecordedGoalAddedV1(string MatchId, string GoalId, string ScorerMemberId, string CreditedSide, string? AssisterMemberId);

internal sealed record MatchRecordedGoalCorrectedV1(string MatchId, string GoalId, string ScorerMemberId, string CreditedSide, string? AssisterMemberId);

internal sealed record MatchRecordedGoalRemovedV1(string MatchId, string GoalId);

internal sealed record MatchRecordedSubstitutionAddedV1(string MatchId, string SubstitutionId, string Side, string OutMemberId, string InMemberId);

internal sealed record MatchRecordedSubstitutionCorrectedV1(string MatchId, string SubstitutionId, string Side, string OutMemberId, string InMemberId);

internal sealed record MatchRecordedSubstitutionRemovedV1(string MatchId, string SubstitutionId);

internal sealed record MatchResultCorrectedV1(string MatchId, OutboxMatchResultV1 Result);

internal sealed record MatchRunningScoreChangedV1(string MatchId, OutboxScoreV1 RunningScore);

internal sealed record MatchStartedV1(string MatchId);

internal sealed record StageCompletedV1(string StageId);

internal sealed record StageCompositionEntriesReplacedV1(string StageId);

internal sealed record StageCreatedV1(string StageId, string CompetitionId);

internal sealed record StageDrawCancelledV1(string StageId, string DrawId);

internal sealed record StageDrawCreatedV1(string StageId, string DrawId, string Kind);

internal sealed record StageDrawPublishedV1(string StageId, string DrawId);

internal sealed record StageDrawResolutionRecordedV1(string StageId, string DrawId, string ResolutionState);

internal sealed record StageFixtureAddedV1(string StageId, string FixtureId);

internal sealed record StageFixtureRemovedV1(string StageId, string FixtureId);

internal sealed record StageGroupAddedV1(string StageId, string GroupId);

internal sealed record StageGroupRemovedV1(string StageId, string GroupId);

internal sealed record StageManualEntriesReplacedV1(string StageId);

internal sealed record StageMatchAttachedV1(string StageId, string FixtureId, string MatchId, int LegIndex);

internal sealed record StageMatchDetachedV1(string StageId, string FixtureId, string MatchId);

internal sealed record StageMatchdayAddedV1(string StageId, string MatchdayId);

internal sealed record StageMatchdayRemovedV1(string StageId, string MatchdayId);

internal sealed record StagePenaltyAddedV1(string StageId, string PenaltyId, string EntryId, int PointsDeducted);

internal sealed record StagePenaltyRemovedV1(string StageId, string PenaltyId, string EntryId, int PointsDeducted);

internal sealed record StagePreparedV1(string StageId);

internal sealed record StageRegulationReplacedV1(string StageId);

internal sealed record StageResumedV1(string StageId);

internal sealed record StageRevertedToDraftV1(string StageId);

internal sealed record StageRevertedToReadyV1(string StageId);

internal sealed record StageRoundAddedV1(string StageId, string RoundId);

internal sealed record StageRoundRemovedV1(string StageId, string RoundId);

internal sealed record StageRoundTieFormatReplacedV1(string StageId, string RoundId);

internal sealed record StageSlotOccupantChangedV1(string StageId, string SlotKey, string? PreviousEntryId, string? EntryId);

internal sealed record StageStandingRulesReplacedV1(string StageId);

internal sealed record StageStartedV1(string StageId);

internal sealed record StageSuspendedV1(string StageId);
