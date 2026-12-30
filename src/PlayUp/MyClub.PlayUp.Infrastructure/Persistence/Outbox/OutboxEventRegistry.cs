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
        [typeof(CompetitionDeleted)] = "playup.competition.deleted.v1",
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

    private static (string EventType, object Payload) Map<TEvent>(TEvent domainEvent, Func<TEvent, object> createPayload)
        where TEvent : IDomainEvent
        => (EventTypes[typeof(TEvent)], createPayload(domainEvent));

    internal static (string EventType, object Payload) Map(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return domainEvent switch
        {
            CompetitionDeleted e => Map(e, static ev => new CompetitionDeletedV1(ev.CompetitionId.Value.ToString())),
            CompetitionArchived e => Map(e, static ev => new CompetitionArchivedV1(ev.CompetitionId.Value.ToString())),
            CompetitionCompleted e => Map(e, static ev => new CompetitionCompletedV1(ev.CompetitionId.Value.ToString(), ev.Mode.ToString())),
            CompetitionCreated e => Map(e, static ev => new CompetitionCreatedV1(ev.CompetitionId.Value.ToString())),
            CompetitionDeclaredMemberAdded e => Map(e, static ev => new CompetitionDeclaredMemberAddedV1(ev.CompetitionId.Value.ToString(), ev.EntryId.Value.ToString(), ev.MemberId.Value.ToString(), ev.Role.ToString())),
            CompetitionDeclaredMemberRemoved e => Map(e, static ev => new CompetitionDeclaredMemberRemovedV1(ev.CompetitionId.Value.ToString(), ev.EntryId.Value.ToString(), ev.MemberId.Value.ToString())),
            CompetitionDeclaredMemberRenamed e => Map(e, static ev => new CompetitionDeclaredMemberRenamedV1(ev.CompetitionId.Value.ToString(), ev.EntryId.Value.ToString(), ev.MemberId.Value.ToString())),
            CompetitionEntryAdded e => Map(e, static ev => new CompetitionEntryAddedV1(ev.CompetitionId.Value.ToString(), ev.EntryId.Value.ToString(), ev.TeamId.Value.ToString())),
            CompetitionEntryDeleted e => Map(e, static ev => new CompetitionEntryDeletedV1(ev.CompetitionId.Value.ToString(), ev.EntryId.Value.ToString(), ev.TeamId.Value.ToString())),
            CompetitionEntryPresentationUpdated e => Map(e, static ev => new CompetitionEntryPresentationUpdatedV1(ev.CompetitionId.Value.ToString(), ev.EntryId.Value.ToString())),
            CompetitionEntryRenamed e => Map(e, static ev => new CompetitionEntryRenamedV1(ev.CompetitionId.Value.ToString(), ev.EntryId.Value.ToString())),
            CompetitionEntryWithdrawn e => Map(e, static ev => new CompetitionEntryWithdrawnV1(ev.CompetitionId.Value.ToString(), ev.EntryId.Value.ToString(), ev.TeamId.Value.ToString())),
            CompetitionPrepared e => Map(e, static ev => new CompetitionPreparedV1(ev.CompetitionId.Value.ToString())),
            CompetitionPresentationUpdated e => Map(e, static ev => new CompetitionPresentationUpdatedV1(ev.CompetitionId.Value.ToString(), ev.LogoMediaId?.ToString())),
            CompetitionRegulationReplaced e => Map(e, static ev => new CompetitionRegulationReplacedV1(ev.CompetitionId.Value.ToString())),
            CompetitionRenamed e => Map(e, static ev => new CompetitionRenamedV1(ev.CompetitionId.Value.ToString())),
            CompetitionResumed e => Map(e, static ev => new CompetitionResumedV1(ev.CompetitionId.Value.ToString())),
            CompetitionRevertedToDraft e => Map(e, static ev => new CompetitionRevertedToDraftV1(ev.CompetitionId.Value.ToString())),
            CompetitionScheduleSet e => Map(e, static ev => new CompetitionScheduleSetV1(ev.CompetitionId.Value.ToString(), ev.ScheduledStart, ev.ScheduledEnd)),
            CompetitionStageAdded e => Map(e, static ev => new CompetitionStageAddedV1(ev.CompetitionId.Value.ToString(), ev.StageId.Value.ToString())),
            CompetitionStageOrderChanged e => Map(e, static ev => new CompetitionStageOrderChangedV1(ev.CompetitionId.Value.ToString(), [.. ev.StageIds.Select(static id => id.Value.ToString())])),
            CompetitionStageRemoved e => Map(e, static ev => new CompetitionStageRemovedV1(ev.CompetitionId.Value.ToString(), ev.StageId.Value.ToString())),
            CompetitionStarted e => Map(e, static ev => new CompetitionStartedV1(ev.CompetitionId.Value.ToString())),
            CompetitionSuspended e => Map(e, static ev => new CompetitionSuspendedV1(ev.CompetitionId.Value.ToString())),
            MatchCancelled e => Map(e, static ev => new MatchCancelledV1(ev.MatchId.Value.ToString())),
            MatchCreated e => Map(e, static ev => new MatchCreatedV1(ev.MatchId.Value.ToString(), ev.CompetitionId.Value.ToString(), ev.StageId.Value.ToString(), ev.HomeEntryId?.Value.ToString(), ev.AwayEntryId?.Value.ToString())),
            MatchFinished e => Map(e, static ev => new MatchFinishedV1(ev.MatchId.Value.ToString(), ev.ResultType.ToString(), OutboxScoreV1.From(ev.Score))),
            MatchFinishedResultInvalidated e => Map(e, static ev => new MatchFinishedResultInvalidatedV1(ev.MatchId.Value.ToString())),
            MatchParticipantReplaced e => Map(e, static ev => new MatchParticipantReplacedV1(ev.MatchId.Value.ToString(), ev.Side.ToString(), ev.PreviousEntryId.Value.ToString(), ev.EntryId.Value.ToString())),
            MatchParticipantResolved e => Map(e, static ev => new MatchParticipantResolvedV1(ev.MatchId.Value.ToString(), ev.Side.ToString(), ev.EntryId.Value.ToString())),
            MatchParticipantUnresolved e => Map(e, static ev => new MatchParticipantUnresolvedV1(ev.MatchId.Value.ToString(), ev.Side.ToString(), ev.EntryId.Value.ToString())),
            MatchParticipationAdded e => Map(e, static ev => new MatchParticipationAddedV1(ev.MatchId.Value.ToString(), ev.MemberId.Value.ToString(), ev.Side.ToString(), ev.CompositionStatus.ToString(), ev.JerseyNumber)),
            MatchParticipationJerseyNumberChanged e => Map(e, static ev => new MatchParticipationJerseyNumberChangedV1(ev.MatchId.Value.ToString(), ev.MemberId.Value.ToString(), ev.JerseyNumber)),
            MatchParticipationRemoved e => Map(e, static ev => new MatchParticipationRemovedV1(ev.MatchId.Value.ToString(), ev.MemberId.Value.ToString())),
            MatchParticipationStatusChanged e => Map(e, static ev => new MatchParticipationStatusChangedV1(ev.MatchId.Value.ToString(), ev.MemberId.Value.ToString(), ev.CompositionStatus.ToString())),
            MatchPostponed e => Map(e, static ev => new MatchPostponedV1(ev.MatchId.Value.ToString())),
            MatchPostponementLifted e => Map(e, static ev => new MatchPostponementLiftedV1(ev.MatchId.Value.ToString())),
            MatchRecordedDisciplinaryEventAdded e => Map(e, static ev => new MatchRecordedDisciplinaryEventAddedV1(ev.MatchId.Value.ToString(), ev.DisciplinaryEventId.Value.ToString(), ev.MemberId.Value.ToString(), ev.Type.ToString())),
            MatchRecordedDisciplinaryEventCorrected e => Map(e, static ev => new MatchRecordedDisciplinaryEventCorrectedV1(ev.MatchId.Value.ToString(), ev.DisciplinaryEventId.Value.ToString(), ev.MemberId.Value.ToString(), ev.Type.ToString())),
            MatchRecordedDisciplinaryEventRemoved e => Map(e, static ev => new MatchRecordedDisciplinaryEventRemovedV1(ev.MatchId.Value.ToString(), ev.DisciplinaryEventId.Value.ToString())),
            MatchRecordedGoalAdded e => Map(e, static ev => new MatchRecordedGoalAddedV1(ev.MatchId.Value.ToString(), ev.GoalId.Value.ToString(), ev.ScorerMemberId.Value.ToString(), ev.CreditedSide.ToString(), ev.AssisterMemberId?.Value.ToString())),
            MatchRecordedGoalCorrected e => Map(e, static ev => new MatchRecordedGoalCorrectedV1(ev.MatchId.Value.ToString(), ev.GoalId.Value.ToString(), ev.ScorerMemberId.Value.ToString(), ev.CreditedSide.ToString(), ev.AssisterMemberId?.Value.ToString())),
            MatchRecordedGoalRemoved e => Map(e, static ev => new MatchRecordedGoalRemovedV1(ev.MatchId.Value.ToString(), ev.GoalId.Value.ToString())),
            MatchRecordedSubstitutionAdded e => Map(e, static ev => new MatchRecordedSubstitutionAddedV1(ev.MatchId.Value.ToString(), ev.SubstitutionId.Value.ToString(), ev.Side.ToString(), ev.OutMemberId.Value.ToString(), ev.InMemberId.Value.ToString())),
            MatchRecordedSubstitutionCorrected e => Map(e, static ev => new MatchRecordedSubstitutionCorrectedV1(ev.MatchId.Value.ToString(), ev.SubstitutionId.Value.ToString(), ev.Side.ToString(), ev.OutMemberId.Value.ToString(), ev.InMemberId.Value.ToString())),
            MatchRecordedSubstitutionRemoved e => Map(e, static ev => new MatchRecordedSubstitutionRemovedV1(ev.MatchId.Value.ToString(), ev.SubstitutionId.Value.ToString())),
            MatchResultCorrected e => Map(e, static ev => new MatchResultCorrectedV1(ev.MatchId.Value.ToString(), OutboxMatchResultV1.From(ev.Result))),
            MatchRunningScoreChanged e => Map(e, static ev => new MatchRunningScoreChangedV1(ev.MatchId.Value.ToString(), OutboxScoreV1.From(ev.RunningScore))),
            MatchStarted e => Map(e, static ev => new MatchStartedV1(ev.MatchId.Value.ToString())),
            StageCompleted e => Map(e, static ev => new StageCompletedV1(ev.StageId.Value.ToString())),
            StageCompositionEntriesReplaced e => Map(e, static ev => new StageCompositionEntriesReplacedV1(ev.StageId.Value.ToString())),
            StageCreated e => Map(e, static ev => new StageCreatedV1(ev.StageId.Value.ToString(), ev.CompetitionId.Value.ToString())),
            StageDrawCancelled e => Map(e, static ev => new StageDrawCancelledV1(ev.StageId.Value.ToString(), ev.DrawId.Value.ToString())),
            StageDrawCreated e => Map(e, static ev => new StageDrawCreatedV1(ev.StageId.Value.ToString(), ev.DrawId.Value.ToString(), ev.Kind.ToString())),
            StageDrawPublished e => Map(e, static ev => new StageDrawPublishedV1(ev.StageId.Value.ToString(), ev.DrawId.Value.ToString())),
            StageDrawResolutionRecorded e => Map(e, static ev => new StageDrawResolutionRecordedV1(ev.StageId.Value.ToString(), ev.DrawId.Value.ToString(), ev.ResolutionState.ToString())),
            StageFixtureAdded e => Map(e, static ev => new StageFixtureAddedV1(ev.StageId.Value.ToString(), ev.FixtureId.Value.ToString())),
            StageFixtureRemoved e => Map(e, static ev => new StageFixtureRemovedV1(ev.StageId.Value.ToString(), ev.FixtureId.Value.ToString())),
            StageGroupAdded e => Map(e, static ev => new StageGroupAddedV1(ev.StageId.Value.ToString(), ev.GroupId.Value.ToString())),
            StageGroupRemoved e => Map(e, static ev => new StageGroupRemovedV1(ev.StageId.Value.ToString(), ev.GroupId.Value.ToString())),
            StageManualEntriesReplaced e => Map(e, static ev => new StageManualEntriesReplacedV1(ev.StageId.Value.ToString())),
            StageMatchAttached e => Map(e, static ev => new StageMatchAttachedV1(ev.StageId.Value.ToString(), ev.FixtureId.Value.ToString(), ev.MatchId.Value.ToString(), ev.LegIndex)),
            StageMatchDetached e => Map(e, static ev => new StageMatchDetachedV1(ev.StageId.Value.ToString(), ev.FixtureId.Value.ToString(), ev.MatchId.Value.ToString())),
            StageMatchdayAdded e => Map(e, static ev => new StageMatchdayAddedV1(ev.StageId.Value.ToString(), ev.MatchdayId.Value.ToString())),
            StageMatchdayRemoved e => Map(e, static ev => new StageMatchdayRemovedV1(ev.StageId.Value.ToString(), ev.MatchdayId.Value.ToString())),
            StagePenaltyAdded e => Map(e, static ev => new StagePenaltyAddedV1(ev.StageId.Value.ToString(), ev.PenaltyId.Value.ToString(), ev.EntryId.Value.ToString(), ev.PointsDeducted)),
            StagePenaltyRemoved e => Map(e, static ev => new StagePenaltyRemovedV1(ev.StageId.Value.ToString(), ev.PenaltyId.Value.ToString(), ev.EntryId.Value.ToString(), ev.PointsDeducted)),
            StagePrepared e => Map(e, static ev => new StagePreparedV1(ev.StageId.Value.ToString())),
            StageRegulationReplaced e => Map(e, static ev => new StageRegulationReplacedV1(ev.StageId.Value.ToString())),
            StageResumed e => Map(e, static ev => new StageResumedV1(ev.StageId.Value.ToString())),
            StageRevertedToDraft e => Map(e, static ev => new StageRevertedToDraftV1(ev.StageId.Value.ToString())),
            StageRevertedToReady e => Map(e, static ev => new StageRevertedToReadyV1(ev.StageId.Value.ToString())),
            StageRoundAdded e => Map(e, static ev => new StageRoundAddedV1(ev.StageId.Value.ToString(), ev.RoundId.Value.ToString())),
            StageRoundRemoved e => Map(e, static ev => new StageRoundRemovedV1(ev.StageId.Value.ToString(), ev.RoundId.Value.ToString())),
            StageRoundTieFormatReplaced e => Map(e, static ev => new StageRoundTieFormatReplacedV1(ev.StageId.Value.ToString(), ev.RoundId.Value.ToString())),
            StageSlotOccupantChanged e => Map(e, static ev => new StageSlotOccupantChangedV1(ev.StageId.Value.ToString(), ev.SlotKey, ev.PreviousEntryId?.Value.ToString(), ev.EntryId?.Value.ToString())),
            StageStandingRulesReplaced e => Map(e, static ev => new StageStandingRulesReplacedV1(ev.StageId.Value.ToString())),
            StageStarted e => Map(e, static ev => new StageStartedV1(ev.StageId.Value.ToString())),
            StageSuspended e => Map(e, static ev => new StageSuspendedV1(ev.StageId.Value.ToString())),
            _ => throw new InvalidOperationException(
                $"No outbox v1 mapping exists for domain event '{domainEvent.GetType().FullName}'.")
        };
    }
}
