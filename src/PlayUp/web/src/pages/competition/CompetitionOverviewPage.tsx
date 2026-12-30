import { useQuery } from '@tanstack/react-query';
import { useMemo } from 'react';
import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { useParams } from 'react-router-dom';
import { fetchCompetitionOverview, fetchStructureView } from '../../api';
import { ConfirmDialog, PanelHead } from '@myclub/design-system';
import {
  OverviewAttentionIcon,
  PauseIcon,
  PlayIcon,
} from '../../playup-ui/icons/contentIcons';
import { AttentionSituationRow } from '../../shell/AttentionSituationRow';
import { queryKeys } from '../../queryKeys';
import { SwissNextRoundPreviewDialog } from '../structure/matchs/SwissNextRoundPreviewDialog';
import type {
  OverviewAction,
  OverviewSituation,
  OverviewView,
} from '../../types';
import { ErrorState, LoadingState, MutationError } from '../../ui';
import { closureHintHasContent } from './closureHintCopy';
import { overviewActionKey } from './overviewActions';
import {
  actionsForDraw,
  actionsForSlot,
  actionsForStage,
  findActionByCode,
  isTeamAdminAction,
  orderSituationsForDisplay,
  primaryTeamActions,
  secondaryActions,
  sortConstructionSlots,
  stageWideOperationalActions,
} from './overviewComposition';
import { DeleteCompetitionSection } from './DeleteCompetitionSection';
import {
  ClosureSection,
  MaterializeFollowUpBanner,
  NaturalProgressionSection,
} from './OverviewActionSections';
import {
  RegulationDimensionCard,
  StructurePanel,
  TeamsPanel,
} from './OverviewDimensionPanels';
import {
  CalendarSummaryPanel,
  OutcomePodiumPanel,
  SportUnitPanel,
  StandingCompactPanel,
} from './OverviewSportPanels';
import { useOverviewActionRunner } from './useOverviewActionRunner';
import '../plain.css';

/**
 * Competition Overview — GET /api/competitions/{id}/overview.
 * Composes Read facts (prominence, situations, actions); does not recompute domain rules.
 */
export function CompetitionOverviewPage() {
  const { competitionId = '' } = useParams();

  const query = useQuery({
    queryKey: queryKeys.competitions.overview(competitionId),
    queryFn: () => fetchCompetitionOverview(competitionId),
    enabled: competitionId.length > 0,
  });

  return (
    <main id="main" className="page">
      {query.isPending && !query.data && <LoadingState />}
      {query.isError && !query.data && <ErrorState error={query.error} />}
      {query.data && <OverviewViewBody data={query.data} />}
    </main>
  );
}

function OverviewViewBody({ data }: { data: OverviewView }) {
  const { t } = useTranslation('overview');
  const { t: tCommon } = useTranslation('common');
  const actionRunner = useOverviewActionRunner(data);

  const orgQuery = useQuery({
    queryKey: queryKeys.competitions.structure(data.competitionId),
    queryFn: () => fetchStructureView(data.competitionId),
  });

  const slotActions = (slot: Parameters<typeof actionsForSlot>[1]) => {
    const base = actionsForSlot(data.availableActions, slot);
    if (slot === 'teams') {
      return primaryTeamActions(base);
    }
    if (slot === 'operational') {
      // Stage/draw row actions are attached per object — not dumped here.
      return stageWideOperationalActions(base);
    }
    return base;
  };

  const renderedKeys = useMemo(() => {
    const keys = new Set<string>();
    const mark = (actions: OverviewAction[]) => {
      for (const action of actions) {
        keys.add(overviewActionKey(action));
      }
    };
    mark(slotActions('teams'));
    mark(slotActions('structure'));
    mark(slotActions('regulation'));
    mark(slotActions('matches'));
    mark(slotActions('operational'));
    mark(slotActions('closure'));
    for (const stage of data.operationalFocus.stages) {
      mark(actionsForStage(data.availableActions, stage.stageId));
    }
    for (const draw of data.operationalFocus.draws) {
      mark(actionsForDraw(data.availableActions, draw.stageId, draw.drawId));
    }
    for (const action of data.availableActions) {
      if (isTeamAdminAction(action.code)) {
        keys.add(overviewActionKey(action));
      }
    }
    const progression = data.naturalProgression?.code
      ? findActionByCode(data.availableActions, data.naturalProgression.code)
      : undefined;
    if (progression) {
      keys.add(overviewActionKey(progression));
    }
    return keys;
    // eslint-disable-next-line react-hooks/exhaustive-deps -- derived from data
  }, [data]);

  const leftover = secondaryActions(data.availableActions, renderedKeys);
  const lifecycleActions = leftover.filter(
    (action) =>
      action.code === 'PrepareCompetition' ||
      action.code === 'StartCompetition',
  );
  // Rendered here (not only on the informational situation) so Suspend/Resume
  // stay visible even when a structural tip occupies Prochaine action.
  const competitionCycleActions = leftover.filter(
    (action) =>
      action.code === 'SuspendCompetition' ||
      action.code === 'ResumeCompetition',
  );
  const inProgress = data.cycleReading.code === 'InProgress';
  const completedLike =
    data.cycleReading.code === 'Completed' ||
    data.cycleReading.code === 'Archived';
  /** In-progress + Completed share Config + Sport composition (not Preparation). */
  const operationalOverview = inProgress || completedLike;
  const generatedCalendar =
    !operationalOverview && data.preparationFocus === 'GeneratedCalendar';
  const slots = sortConstructionSlots(data).filter(
    (slot) => slot !== 'matches',
  );
  const teamsVisible = slots.includes('teams');
  const regulationVisible = slots.includes('regulation');
  const structureVisible = slots.includes('structure') && !generatedCalendar;
  const gameRules = data.operationalFocus.referenceStageGameRules;
  const gameRegulationVisible =
    operationalOverview && regulationVisible && gameRules != null;
  const structureHref = `/competitions/${data.competitionId}/structure`;
  const teamsHref = `/competitions/${data.competitionId}/teams`;
  const matchesHref = `/competitions/${data.competitionId}/matches`;
  const classementsHref = `/competitions/${data.competitionId}/classements`;
  const showProgression =
    Boolean(data.naturalProgression?.code) ||
    lifecycleActions.length > 0 ||
    competitionCycleActions.length > 0;
  const focus = data.operationalFocus;
  // In-progress + Completed: standingCompact when Host projects it (independent of Outcome).
  // Completed Result: Host presentation Winner|Podium — silence when Outcome null.
  const showStanding = operationalOverview && focus.standingCompact != null;
  const showOutcome =
    completedLike &&
    data.competitionOutcome != null &&
    data.competitionOutcome.places.length > 0;
  // In progress: always Recent + Upcoming (empty-state). Completed: Recent always; Upcoming only if nextUnit.
  const showRecentUnit = operationalOverview;
  const showNextUnit = inProgress || (completedLike && focus.nextUnit != null);
  const showTemporalUnits = showRecentUnit || showNextUnit;
  const showSport = showStanding || showOutcome || showTemporalUnits;
  const showCalendar = generatedCalendar && data.calendarSummary != null;

  const attentionItems = orderSituationsForDisplay(data.attentionSummary.items);
  const attentionCount = data.attentionSummary.count;
  const showAttention = attentionCount > 0 && attentionItems.length > 0;
  const showPrepConfig =
    !operationalOverview && (teamsVisible || regulationVisible);
  const showOperationalConfig =
    structureVisible || teamsVisible || gameRegulationVisible;
  const closureActions = slotActions('closure');
  // Construction stays quiet unless Host projects closure actions.
  const showClosure =
    closureActions.length > 0 ||
    (operationalOverview && closureHintHasContent(data.closureHint));

  const operationalConfigBand =
    operationalOverview && showOperationalConfig ? (
      <div className="plain-stack" data-testid="overview-region-config">
        {structureVisible && (
          <StructurePanel
            variant="condensed"
            dimension={data.constructionDimensions.structure}
            stages={data.operationalFocus.stages}
            matchTotal={data.operationalFocus.matchCounts.total}
            href={structureHref}
            hrefLabel={t('dimensions.openStructure')}
            actions={[]}
            actionRunner={actionRunner}
          />
        )}
        {teamsVisible && (
          <TeamsPanel
            variant="identity"
            dimension={data.constructionDimensions.teams}
            entries={orgQuery.data?.participants.entries ?? []}
            href={teamsHref}
            hrefLabel={t('dimensions.openTeams')}
            actions={[]}
            actionRunner={actionRunner}
          />
        )}
        {gameRegulationVisible && gameRules && (
          <RegulationDimensionCard
            variant="game"
            regulation={data.constructionDimensions.regulation}
            gameRules={gameRules}
            href={structureHref}
            hrefLabel={t('dimensions.openRegulation')}
            actions={[]}
            actionRunner={actionRunner}
          />
        )}
      </div>
    ) : null;

  const showResultColumn = showStanding || showOutcome;
  const sportBand = showSport ? (
    <div className="plain-stack" data-testid="overview-region-sport">
      {showResultColumn && (
        <div className="plain-stack" data-testid="overview-sport-result-column">
          {showOutcome && data.competitionOutcome && (
            <OutcomePodiumPanel
              outcome={data.competitionOutcome}
              href={classementsHref}
            />
          )}
          {showStanding && focus.standingCompact && (
            <StandingCompactPanel
              standing={focus.standingCompact}
              href={classementsHref}
            />
          )}
        </div>
      )}
      {showTemporalUnits && (
        <div
          className="plain-stack"
          data-testid="overview-sport-temporal-column"
        >
          {showRecentUnit && (
            <SportUnitPanel
              kind="recent"
              unit={focus.recentUnit}
              matchesHref={matchesHref}
              structure={orgQuery.data}
            />
          )}
          {showNextUnit && (
            <SportUnitPanel
              kind="next"
              unit={focus.nextUnit}
              matchesHref={matchesHref}
              structure={orgQuery.data}
            />
          )}
        </div>
      )}
    </div>
  ) : null;

  return (
    <div className="ds-page" data-testid="overview-page">
      {operationalOverview ? (
        <>
          {showAttention && (
            <div
              className="plain-stack"
              data-testid="overview-region-attention"
            >
              <AttentionSignalSection
                items={attentionItems}
                count={attentionCount}
                competitionId={data.competitionId}
              />
            </div>
          )}
          {operationalConfigBand}
          {showProgression && (
            <div
              className="plain-stack"
              data-testid="overview-region-progression"
            >
              <NaturalProgressionSection
                data={data}
                actionRunner={actionRunner}
                lifecycleActions={lifecycleActions}
                competitionCycleActions={competitionCycleActions}
              />
            </div>
          )}
          {sportBand}
        </>
      ) : (
        <>
          {showProgression && (
            <div
              className="plain-stack"
              data-testid="overview-region-progression"
            >
              <NaturalProgressionSection
                data={data}
                actionRunner={actionRunner}
                lifecycleActions={lifecycleActions}
                competitionCycleActions={competitionCycleActions}
              />
            </div>
          )}

          {showAttention && (
            <div
              className="plain-stack"
              data-testid="overview-region-attention"
            >
              <AttentionSignalSection
                items={attentionItems}
                count={attentionCount}
                competitionId={data.competitionId}
              />
            </div>
          )}

          {showCalendar && data.calendarSummary && (
            <div className="plain-stack" data-testid="overview-region-calendar">
              <CalendarSummaryPanel
                summary={data.calendarSummary}
                matchesHref={matchesHref}
              />
            </div>
          )}

          {showPrepConfig && (
            <div className="plain-stack" data-testid="overview-region-config">
              {teamsVisible && (
                <TeamsPanel
                  variant={generatedCalendar ? 'identity' : 'construction'}
                  dimension={data.constructionDimensions.teams}
                  entries={orgQuery.data?.participants.entries ?? []}
                  href={teamsHref}
                  hrefLabel={t('dimensions.openTeams')}
                  actions={generatedCalendar ? [] : slotActions('teams')}
                  actionRunner={actionRunner}
                />
              )}
              {regulationVisible && (
                <RegulationDimensionCard
                  variant="construction"
                  regulation={data.constructionDimensions.regulation}
                  href={structureHref}
                  hrefLabel={t('dimensions.openRegulation')}
                  actions={generatedCalendar ? [] : slotActions('regulation')}
                  actionRunner={actionRunner}
                />
              )}
            </div>
          )}

          {structureVisible && (
            <div
              className="plain-stack"
              data-testid="overview-region-structure"
            >
              <StructurePanel
                variant="construction"
                dimension={data.constructionDimensions.structure}
                stages={data.operationalFocus.stages}
                matchTotal={data.operationalFocus.matchCounts.total}
                href={structureHref}
                hrefLabel={t('dimensions.openStructure')}
                actions={slotActions('structure')}
                actionRunner={actionRunner}
              />
            </div>
          )}
        </>
      )}

      {showClosure && (
        <div className="plain-stack" data-testid="overview-region-closure">
          <ClosureSection
            hint={data.closureHint}
            actions={closureActions}
            actionRunner={actionRunner}
            emphasizeFirst={!showProgression}
          />
        </div>
      )}

      <DeleteCompetitionSection data={data} />

      {actionRunner.materializeFollowUp && (
        <MaterializeFollowUpBanner
          competitionId={data.competitionId}
          followUp={actionRunner.materializeFollowUp}
          onDismiss={actionRunner.clearMaterializeFollowUp}
        />
      )}

      {actionRunner.pendingCycleAction && (
        <ConfirmDialog
          open
          title={t(
            cycleConfirmCopy(actionRunner.pendingCycleAction.code).title,
          )}
          message={cycleConfirmMessage(
            t,
            actionRunner.pendingCycleAction.code,
            data.closureHint.placesLockedByCompletion ?? 0,
          )}
          confirmLabel={t(
            cycleConfirmCopy(actionRunner.pendingCycleAction.code).confirm,
          )}
          cancelLabel={tCommon('cancel')}
          closeLabel={tCommon('close')}
          confirmIcon={
            actionRunner.pendingCycleAction.code === 'ResumeCompetition' ? (
              <PlayIcon size="sm" />
            ) : actionRunner.pendingCycleAction.code ===
              'SuspendCompetition' ? (
              <PauseIcon size="sm" />
            ) : undefined
          }
          confirmPending={actionRunner.mutation.isPending}
          onConfirm={actionRunner.confirmPendingCycle}
          onCancel={actionRunner.dismissPendingCycle}
        />
      )}

      {actionRunner.mutation.isError && (
        <MutationError error={actionRunner.mutation.error} />
      )}

      {actionRunner.swissPreviewStageId && (
        <SwissNextRoundPreviewDialog
          open
          competitionId={data.competitionId}
          stageId={actionRunner.swissPreviewStageId}
          onClose={actionRunner.closeSwissPreview}
          returnFocusRef={actionRunner.swissPreviewReturnRef}
        />
      )}
    </div>
  );
}

function AttentionSignalSection({
  items,
  count,
  competitionId,
}: {
  items: OverviewSituation[];
  count: number;
  competitionId: string;
}) {
  const { t } = useTranslation('overview');
  const preview = items.slice(0, 2);

  if (count === 0 || preview.length === 0) {
    return null;
  }

  return (
    <section className="ds-panel" aria-labelledby="overview-situations">
      <PanelHead
        id="overview-situations"
        title={t('situations.heading')}
        icon={<OverviewAttentionIcon size="md" />}
      />
      <ul className="shell-attention-drawer__list">
        {preview.map((situation) => (
          <AttentionSituationRow
            key={`${situation.source}:${situation.targetType}:${situation.targetId}`}
            item={situation}
            competitionId={competitionId}
          />
        ))}
      </ul>
      {count > 2 && (
        <p className="caption">{t('attention.triageHint', { count })}</p>
      )}
    </section>
  );
}

function cycleConfirmCopy(code: string): {
  title: string;
  confirm: string;
} {
  switch (code) {
    case 'ResumeCompetition':
      return {
        title: 'competitionCycle.resumeTitle',
        confirm: 'competitionCycle.resumeConfirm',
      };
    case 'CompleteCompetition':
      return {
        title: 'competitionCycle.completeTitle',
        confirm: 'competitionCycle.completeConfirm',
      };
    case 'ArchiveCompetition':
      return {
        title: 'competitionCycle.archiveTitle',
        confirm: 'competitionCycle.archiveConfirm',
      };
    default:
      return {
        title: 'competitionCycle.suspendTitle',
        confirm: 'competitionCycle.suspendConfirm',
      };
  }
}

function cycleConfirmMessage(
  t: TFunction<'overview'>,
  code: string,
  placesLockedByCompletion: number,
): string {
  if (code === 'ResumeCompetition') {
    return t('competitionCycle.resumeMessage');
  }
  if (code === 'CompleteCompetition') {
    const locked =
      placesLockedByCompletion > 0
        ? ` ${t('competitionCycle.completeLockedPlaces', {
            count: placesLockedByCompletion,
          })}`
        : '';
    return `${t('competitionCycle.completeMessage')}${locked}`;
  }
  if (code === 'ArchiveCompetition') {
    return t('competitionCycle.archiveMessage');
  }
  return t('competitionCycle.suspendMessage');
}
