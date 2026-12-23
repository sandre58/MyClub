// -----------------------------------------------------------------------
// <copyright file="OutboxEventRegistry.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions.Events;
using MyClub.PlayUp.Domain.Matches.Events;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Infrastructure.Persistence.Outbox;

/// <summary>
/// Maps every Play'Up domain event to its frozen v1 logical name and payload DTO.
/// </summary>
internal static class OutboxEventRegistry
{
    internal static IReadOnlyDictionary<Type, string> EventTypes { get; } =
        new Dictionary<Type, string>
        {
        [typeof(CompetitionArchived)] = "playup.competition.archived.v1",
        [typeof(CompetitionCompleted)] = "playup.competition.completed.v1",
        [typeof(CompetitionCreated)] = "playup.competition.created.v1",
        [typeof(CompetitionDeclaredMemberAdded)] = "playup.competition.declared-member-added.v1",
        [typeof(CompetitionDeclaredMemberRemoved)] = "playup.competition.declared-member-removed.v1",
        [typeof(CompetitionDeclaredMemberRenamed)] = "playup.competition.declared-member-renamed.v1",
        [typeof(CompetitionEntryAdded)] = "playup.competition.entry-added.v1",
        [typeof(CompetitionEntryDeleted)] = "playup.competition.entry-deleted.v1",
        [typeof(CompetitionEntryPresentationUpdated)] = "playup.competition.entry-presentation-updated.v1",
        [typeof(CompetitionEntryRenamed)] = "playup.competition.entry-renamed.v1",
        [typeof(CompetitionEntryWithdrawn)] = "playup.competition.entry-withdrawn.v1",
        [typeof(CompetitionPrepared)] = "playup.competition.prepared.v1",
        [typeof(CompetitionPresentationUpdated)] = "playup.competition.presentation-updated.v1",
        [typeof(CompetitionRegulationReplaced)] = "playup.competition.regulation-replaced.v1",
        [typeof(CompetitionRenamed)] = "playup.competition.renamed.v1",
        [typeof(CompetitionResumed)] = "playup.competition.resumed.v1",
        [typeof(CompetitionRevertedToDraft)] = "playup.competition.reverted-to-draft.v1",
        [typeof(CompetitionScheduleSet)] = "playup.competition.schedule-set.v1",
        [typeof(CompetitionStageAdded)] = "playup.competition.stage-added.v1",
        [typeof(CompetitionStageOrderChanged)] = "playup.competition.stage-order-changed.v1",
        [typeof(CompetitionStageRemoved)] = "playup.competition.stage-removed.v1",
        [typeof(CompetitionStarted)] = "playup.competition.started.v1",
        [typeof(CompetitionSuspended)] = "playup.competition.suspended.v1",
        [typeof(MatchCancelled)] = "playup.match.cancelled.v1",
        [typeof(MatchCreated)] = "playup.match.created.v1",
        [typeof(MatchFinished)] = "playup.match.finished.v1",
        [typeof(MatchFinishedResultInvalidated)] = "playup.match.finished-result-invalidated.v1",
        [typeof(MatchParticipantReplaced)] = "playup.match.participant-replaced.v1",
        [typeof(MatchParticipantResolved)] = "playup.match.participant-resolved.v1",
        [typeof(MatchParticipantUnresolved)] = "playup.match.participant-unresolved.v1",
        [typeof(MatchParticipationAdded)] = "playup.match.participation-added.v1",
        [typeof(MatchParticipationJerseyNumberChanged)] = "playup.match.participation-jersey-number-changed.v1",
        [typeof(MatchParticipationRemoved)] = "playup.match.participation-removed.v1",
        [typeof(MatchParticipationStatusChanged)] = "playup.match.participation-status-changed.v1",
        [typeof(MatchPostponed)] = "playup.match.postponed.v1",
        [typeof(MatchPostponementLifted)] = "playup.match.postponement-lifted.v1",
        [typeof(MatchRecordedDisciplinaryEventAdded)] = "playup.match.recorded-disciplinary-event-added.v1",
        [typeof(MatchRecordedDisciplinaryEventCorrected)] = "playup.match.recorded-disciplinary-event-corrected.v1",
        [typeof(MatchRecordedDisciplinaryEventRemoved)] = "playup.match.recorded-disciplinary-event-removed.v1",
        [typeof(MatchRecordedGoalAdded)] = "playup.match.recorded-goal-added.v1",
        [typeof(MatchRecordedGoalCorrected)] = "playup.match.recorded-goal-corrected.v1",
        [typeof(MatchRecordedGoalRemoved)] = "playup.match.recorded-goal-removed.v1",
        [typeof(MatchRecordedSubstitutionAdded)] = "playup.match.recorded-substitution-added.v1",
        [typeof(MatchRecordedSubstitutionCorrected)] = "playup.match.recorded-substitution-corrected.v1",
        [typeof(MatchRecordedSubstitutionRemoved)] = "playup.match.recorded-substitution-removed.v1",
        [typeof(MatchResultCorrected)] = "playup.match.result-corrected.v1",
        [typeof(MatchRunningScoreChanged)] = "playup.match.running-score-changed.v1",
        [typeof(MatchStarted)] = "playup.match.started.v1",
        [typeof(StageCompleted)] = "playup.stage.completed.v1",
        [typeof(StageCompositionEntriesReplaced)] = "playup.stage.composition-entries-replaced.v1",
        [typeof(StageCreated)] = "playup.stage.created.v1",
        [typeof(StageDrawCancelled)] = "playup.stage.draw-cancelled.v1",
        [typeof(StageDrawCreated)] = "playup.stage.draw-created.v1",
        [typeof(StageDrawPublished)] = "playup.stage.draw-published.v1",
        [typeof(StageDrawResolutionRecorded)] = "playup.stage.draw-resolution-recorded.v1",
        [typeof(StageFixtureAdded)] = "playup.stage.fixture-added.v1",
        [typeof(StageFixtureRemoved)] = "playup.stage.fixture-removed.v1",
        [typeof(StageGroupAdded)] = "playup.stage.group-added.v1",
        [typeof(StageGroupRemoved)] = "playup.stage.group-removed.v1",
        [typeof(StageManualEntriesReplaced)] = "playup.stage.manual-entries-replaced.v1",
        [typeof(StageMatchAttached)] = "playup.stage.match-attached.v1",
        [typeof(StageMatchDetached)] = "playup.stage.match-detached.v1",
        [typeof(StageMatchdayAdded)] = "playup.stage.matchday-added.v1",
        [typeof(StageMatchdayRemoved)] = "playup.stage.matchday-removed.v1",
        [typeof(StagePenaltyAdded)] = "playup.stage.penalty-added.v1",
        [typeof(StagePenaltyRemoved)] = "playup.stage.penalty-removed.v1",
        [typeof(StagePrepared)] = "playup.stage.prepared.v1",
        [typeof(StageRegulationReplaced)] = "playup.stage.regulation-replaced.v1",
        [typeof(StageResumed)] = "playup.stage.resumed.v1",
        [typeof(StageRevertedToDraft)] = "playup.stage.reverted-to-draft.v1",
        [typeof(StageRevertedToReady)] = "playup.stage.reverted-to-ready.v1",
        [typeof(StageRoundAdded)] = "playup.stage.round-added.v1",
        [typeof(StageRoundRemoved)] = "playup.stage.round-removed.v1",
        [typeof(StageRoundTieFormatReplaced)] = "playup.stage.round-tie-format-replaced.v1",
        [typeof(StageSlotOccupantChanged)] = "playup.stage.slot-occupant-changed.v1",
        [typeof(StageStandingRulesReplaced)] = "playup.stage.standing-rules-replaced.v1",
        [typeof(StageStarted)] = "playup.stage.started.v1",
        [typeof(StageSuspended)] = "playup.stage.suspended.v1"
        };

    internal static IReadOnlySet<string> ExcludedFreeTextFields { get; } =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "Name",
            "ShortName",
            "DisplayName",
            "Reason"
        };

    internal static (string EventType, object Payload) Map(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return domainEvent switch
        {
            CompetitionArchived e => ("playup.competition.archived.v1", new CompetitionArchivedV1(e.CompetitionId.Value.ToString())),
            CompetitionCompleted e => ("playup.competition.completed.v1", new CompetitionCompletedV1(e.CompetitionId.Value.ToString(), e.Mode.ToString())),
            CompetitionCreated e => ("playup.competition.created.v1", new CompetitionCreatedV1(e.CompetitionId.Value.ToString())),
            CompetitionDeclaredMemberAdded e => ("playup.competition.declared-member-added.v1", new CompetitionDeclaredMemberAddedV1(e.CompetitionId.Value.ToString(), e.EntryId.Value.ToString(), e.MemberId.Value.ToString(), e.Role.ToString())),
            CompetitionDeclaredMemberRemoved e => ("playup.competition.declared-member-removed.v1", new CompetitionDeclaredMemberRemovedV1(e.CompetitionId.Value.ToString(), e.EntryId.Value.ToString(), e.MemberId.Value.ToString())),
            CompetitionDeclaredMemberRenamed e => ("playup.competition.declared-member-renamed.v1", new CompetitionDeclaredMemberRenamedV1(e.CompetitionId.Value.ToString(), e.EntryId.Value.ToString(), e.MemberId.Value.ToString())),
            CompetitionEntryAdded e => ("playup.competition.entry-added.v1", new CompetitionEntryAddedV1(e.CompetitionId.Value.ToString(), e.EntryId.Value.ToString(), e.TeamId.Value.ToString())),
            CompetitionEntryDeleted e => ("playup.competition.entry-deleted.v1", new CompetitionEntryDeletedV1(e.CompetitionId.Value.ToString(), e.EntryId.Value.ToString(), e.TeamId.Value.ToString())),
            CompetitionEntryPresentationUpdated e => ("playup.competition.entry-presentation-updated.v1", new CompetitionEntryPresentationUpdatedV1(e.CompetitionId.Value.ToString(), e.EntryId.Value.ToString())),
            CompetitionEntryRenamed e => ("playup.competition.entry-renamed.v1", new CompetitionEntryRenamedV1(e.CompetitionId.Value.ToString(), e.EntryId.Value.ToString())),
            CompetitionEntryWithdrawn e => ("playup.competition.entry-withdrawn.v1", new CompetitionEntryWithdrawnV1(e.CompetitionId.Value.ToString(), e.EntryId.Value.ToString(), e.TeamId.Value.ToString())),
            CompetitionPrepared e => ("playup.competition.prepared.v1", new CompetitionPreparedV1(e.CompetitionId.Value.ToString())),
            CompetitionPresentationUpdated e => ("playup.competition.presentation-updated.v1", new CompetitionPresentationUpdatedV1(e.CompetitionId.Value.ToString(), e.LogoMediaId?.ToString())),
            CompetitionRegulationReplaced e => ("playup.competition.regulation-replaced.v1", new CompetitionRegulationReplacedV1(e.CompetitionId.Value.ToString())),
            CompetitionRenamed e => ("playup.competition.renamed.v1", new CompetitionRenamedV1(e.CompetitionId.Value.ToString())),
            CompetitionResumed e => ("playup.competition.resumed.v1", new CompetitionResumedV1(e.CompetitionId.Value.ToString())),
            CompetitionRevertedToDraft e => ("playup.competition.reverted-to-draft.v1", new CompetitionRevertedToDraftV1(e.CompetitionId.Value.ToString())),
            CompetitionScheduleSet e => ("playup.competition.schedule-set.v1", new CompetitionScheduleSetV1(e.CompetitionId.Value.ToString(), e.ScheduledStart, e.ScheduledEnd)),
            CompetitionStageAdded e => ("playup.competition.stage-added.v1", new CompetitionStageAddedV1(e.CompetitionId.Value.ToString(), e.StageId.Value.ToString())),
            CompetitionStageOrderChanged e => ("playup.competition.stage-order-changed.v1", new CompetitionStageOrderChangedV1(e.CompetitionId.Value.ToString(), [.. e.StageIds.Select(static id => id.Value.ToString())])),
            CompetitionStageRemoved e => ("playup.competition.stage-removed.v1", new CompetitionStageRemovedV1(e.CompetitionId.Value.ToString(), e.StageId.Value.ToString())),
            CompetitionStarted e => ("playup.competition.started.v1", new CompetitionStartedV1(e.CompetitionId.Value.ToString())),
            CompetitionSuspended e => ("playup.competition.suspended.v1", new CompetitionSuspendedV1(e.CompetitionId.Value.ToString())),
            MatchCancelled e => ("playup.match.cancelled.v1", new MatchCancelledV1(e.MatchId.Value.ToString())),
            MatchCreated e => ("playup.match.created.v1", new MatchCreatedV1(e.MatchId.Value.ToString(), e.CompetitionId.Value.ToString(), e.StageId.Value.ToString(), e.HomeEntryId?.Value.ToString(), e.AwayEntryId?.Value.ToString())),
            MatchFinished e => ("playup.match.finished.v1", new MatchFinishedV1(e.MatchId.Value.ToString(), e.ResultType.ToString(), OutboxScoreV1.From(e.Score))),
            MatchFinishedResultInvalidated e => ("playup.match.finished-result-invalidated.v1", new MatchFinishedResultInvalidatedV1(e.MatchId.Value.ToString())),
            MatchParticipantReplaced e => ("playup.match.participant-replaced.v1", new MatchParticipantReplacedV1(e.MatchId.Value.ToString(), e.Side.ToString(), e.PreviousEntryId.Value.ToString(), e.EntryId.Value.ToString())),
            MatchParticipantResolved e => ("playup.match.participant-resolved.v1", new MatchParticipantResolvedV1(e.MatchId.Value.ToString(), e.Side.ToString(), e.EntryId.Value.ToString())),
            MatchParticipantUnresolved e => ("playup.match.participant-unresolved.v1", new MatchParticipantUnresolvedV1(e.MatchId.Value.ToString(), e.Side.ToString(), e.EntryId.Value.ToString())),
            MatchParticipationAdded e => ("playup.match.participation-added.v1", new MatchParticipationAddedV1(e.MatchId.Value.ToString(), e.MemberId.Value.ToString(), e.Side.ToString(), e.CompositionStatus.ToString(), e.JerseyNumber)),
            MatchParticipationJerseyNumberChanged e => ("playup.match.participation-jersey-number-changed.v1", new MatchParticipationJerseyNumberChangedV1(e.MatchId.Value.ToString(), e.MemberId.Value.ToString(), e.JerseyNumber)),
            MatchParticipationRemoved e => ("playup.match.participation-removed.v1", new MatchParticipationRemovedV1(e.MatchId.Value.ToString(), e.MemberId.Value.ToString())),
            MatchParticipationStatusChanged e => ("playup.match.participation-status-changed.v1", new MatchParticipationStatusChangedV1(e.MatchId.Value.ToString(), e.MemberId.Value.ToString(), e.CompositionStatus.ToString())),
            MatchPostponed e => ("playup.match.postponed.v1", new MatchPostponedV1(e.MatchId.Value.ToString())),
            MatchPostponementLifted e => ("playup.match.postponement-lifted.v1", new MatchPostponementLiftedV1(e.MatchId.Value.ToString())),
            MatchRecordedDisciplinaryEventAdded e => ("playup.match.recorded-disciplinary-event-added.v1", new MatchRecordedDisciplinaryEventAddedV1(e.MatchId.Value.ToString(), e.DisciplinaryEventId.Value.ToString(), e.MemberId.Value.ToString(), e.Type.ToString())),
            MatchRecordedDisciplinaryEventCorrected e => ("playup.match.recorded-disciplinary-event-corrected.v1", new MatchRecordedDisciplinaryEventCorrectedV1(e.MatchId.Value.ToString(), e.DisciplinaryEventId.Value.ToString(), e.MemberId.Value.ToString(), e.Type.ToString())),
            MatchRecordedDisciplinaryEventRemoved e => ("playup.match.recorded-disciplinary-event-removed.v1", new MatchRecordedDisciplinaryEventRemovedV1(e.MatchId.Value.ToString(), e.DisciplinaryEventId.Value.ToString())),
            MatchRecordedGoalAdded e => ("playup.match.recorded-goal-added.v1", new MatchRecordedGoalAddedV1(e.MatchId.Value.ToString(), e.GoalId.Value.ToString(), e.ScorerMemberId.Value.ToString(), e.CreditedSide.ToString(), e.AssisterMemberId?.Value.ToString())),
            MatchRecordedGoalCorrected e => ("playup.match.recorded-goal-corrected.v1", new MatchRecordedGoalCorrectedV1(e.MatchId.Value.ToString(), e.GoalId.Value.ToString(), e.ScorerMemberId.Value.ToString(), e.CreditedSide.ToString(), e.AssisterMemberId?.Value.ToString())),
            MatchRecordedGoalRemoved e => ("playup.match.recorded-goal-removed.v1", new MatchRecordedGoalRemovedV1(e.MatchId.Value.ToString(), e.GoalId.Value.ToString())),
            MatchRecordedSubstitutionAdded e => ("playup.match.recorded-substitution-added.v1", new MatchRecordedSubstitutionAddedV1(e.MatchId.Value.ToString(), e.SubstitutionId.Value.ToString(), e.Side.ToString(), e.OutMemberId.Value.ToString(), e.InMemberId.Value.ToString())),
            MatchRecordedSubstitutionCorrected e => ("playup.match.recorded-substitution-corrected.v1", new MatchRecordedSubstitutionCorrectedV1(e.MatchId.Value.ToString(), e.SubstitutionId.Value.ToString(), e.Side.ToString(), e.OutMemberId.Value.ToString(), e.InMemberId.Value.ToString())),
            MatchRecordedSubstitutionRemoved e => ("playup.match.recorded-substitution-removed.v1", new MatchRecordedSubstitutionRemovedV1(e.MatchId.Value.ToString(), e.SubstitutionId.Value.ToString())),
            MatchResultCorrected e => ("playup.match.result-corrected.v1", new MatchResultCorrectedV1(e.MatchId.Value.ToString(), OutboxMatchResultV1.From(e.Result))),
            MatchRunningScoreChanged e => ("playup.match.running-score-changed.v1", new MatchRunningScoreChangedV1(e.MatchId.Value.ToString(), OutboxScoreV1.From(e.RunningScore))),
            MatchStarted e => ("playup.match.started.v1", new MatchStartedV1(e.MatchId.Value.ToString())),
            StageCompleted e => ("playup.stage.completed.v1", new StageCompletedV1(e.StageId.Value.ToString())),
            StageCompositionEntriesReplaced e => ("playup.stage.composition-entries-replaced.v1", new StageCompositionEntriesReplacedV1(e.StageId.Value.ToString())),
            StageCreated e => ("playup.stage.created.v1", new StageCreatedV1(e.StageId.Value.ToString(), e.CompetitionId.Value.ToString())),
            StageDrawCancelled e => ("playup.stage.draw-cancelled.v1", new StageDrawCancelledV1(e.StageId.Value.ToString(), e.DrawId.Value.ToString())),
            StageDrawCreated e => ("playup.stage.draw-created.v1", new StageDrawCreatedV1(e.StageId.Value.ToString(), e.DrawId.Value.ToString(), e.Kind.ToString())),
            StageDrawPublished e => ("playup.stage.draw-published.v1", new StageDrawPublishedV1(e.StageId.Value.ToString(), e.DrawId.Value.ToString())),
            StageDrawResolutionRecorded e => ("playup.stage.draw-resolution-recorded.v1", new StageDrawResolutionRecordedV1(e.StageId.Value.ToString(), e.DrawId.Value.ToString(), e.ResolutionState.ToString())),
            StageFixtureAdded e => ("playup.stage.fixture-added.v1", new StageFixtureAddedV1(e.StageId.Value.ToString(), e.FixtureId.Value.ToString())),
            StageFixtureRemoved e => ("playup.stage.fixture-removed.v1", new StageFixtureRemovedV1(e.StageId.Value.ToString(), e.FixtureId.Value.ToString())),
            StageGroupAdded e => ("playup.stage.group-added.v1", new StageGroupAddedV1(e.StageId.Value.ToString(), e.GroupId.Value.ToString())),
            StageGroupRemoved e => ("playup.stage.group-removed.v1", new StageGroupRemovedV1(e.StageId.Value.ToString(), e.GroupId.Value.ToString())),
            StageManualEntriesReplaced e => ("playup.stage.manual-entries-replaced.v1", new StageManualEntriesReplacedV1(e.StageId.Value.ToString())),
            StageMatchAttached e => ("playup.stage.match-attached.v1", new StageMatchAttachedV1(e.StageId.Value.ToString(), e.FixtureId.Value.ToString(), e.MatchId.Value.ToString(), e.LegIndex)),
            StageMatchDetached e => ("playup.stage.match-detached.v1", new StageMatchDetachedV1(e.StageId.Value.ToString(), e.FixtureId.Value.ToString(), e.MatchId.Value.ToString())),
            StageMatchdayAdded e => ("playup.stage.matchday-added.v1", new StageMatchdayAddedV1(e.StageId.Value.ToString(), e.MatchdayId.Value.ToString())),
            StageMatchdayRemoved e => ("playup.stage.matchday-removed.v1", new StageMatchdayRemovedV1(e.StageId.Value.ToString(), e.MatchdayId.Value.ToString())),
            StagePenaltyAdded e => ("playup.stage.penalty-added.v1", new StagePenaltyAddedV1(e.StageId.Value.ToString(), e.PenaltyId.Value.ToString(), e.EntryId.Value.ToString(), e.PointsDeducted)),
            StagePenaltyRemoved e => ("playup.stage.penalty-removed.v1", new StagePenaltyRemovedV1(e.StageId.Value.ToString(), e.PenaltyId.Value.ToString(), e.EntryId.Value.ToString(), e.PointsDeducted)),
            StagePrepared e => ("playup.stage.prepared.v1", new StagePreparedV1(e.StageId.Value.ToString())),
            StageRegulationReplaced e => ("playup.stage.regulation-replaced.v1", new StageRegulationReplacedV1(e.StageId.Value.ToString())),
            StageResumed e => ("playup.stage.resumed.v1", new StageResumedV1(e.StageId.Value.ToString())),
            StageRevertedToDraft e => ("playup.stage.reverted-to-draft.v1", new StageRevertedToDraftV1(e.StageId.Value.ToString())),
            StageRevertedToReady e => ("playup.stage.reverted-to-ready.v1", new StageRevertedToReadyV1(e.StageId.Value.ToString())),
            StageRoundAdded e => ("playup.stage.round-added.v1", new StageRoundAddedV1(e.StageId.Value.ToString(), e.RoundId.Value.ToString())),
            StageRoundRemoved e => ("playup.stage.round-removed.v1", new StageRoundRemovedV1(e.StageId.Value.ToString(), e.RoundId.Value.ToString())),
            StageRoundTieFormatReplaced e => ("playup.stage.round-tie-format-replaced.v1", new StageRoundTieFormatReplacedV1(e.StageId.Value.ToString(), e.RoundId.Value.ToString())),
            StageSlotOccupantChanged e => ("playup.stage.slot-occupant-changed.v1", new StageSlotOccupantChangedV1(e.StageId.Value.ToString(), e.SlotKey, e.PreviousEntryId?.Value.ToString(), e.EntryId?.Value.ToString())),
            StageStandingRulesReplaced e => ("playup.stage.standing-rules-replaced.v1", new StageStandingRulesReplacedV1(e.StageId.Value.ToString())),
            StageStarted e => ("playup.stage.started.v1", new StageStartedV1(e.StageId.Value.ToString())),
            StageSuspended e => ("playup.stage.suspended.v1", new StageSuspendedV1(e.StageId.Value.ToString())),
            _ => throw new InvalidOperationException(
                $"No outbox v1 mapping exists for domain event '{domainEvent.GetType().FullName}'.")
        };
    }
}
