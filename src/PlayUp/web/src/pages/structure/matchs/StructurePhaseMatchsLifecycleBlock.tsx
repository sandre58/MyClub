import { useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';

import {
  CheckIcon,
  NextActionIcon,
  PauseIcon,
  PlayIcon,
  UndoIcon,
} from '../../../playup-ui/icons/contentIcons';
import type {
  CompetitionStatus,
  StructureStageHubSummary,
  StructureStageLifecycleRevertCode,
} from '../../../types';
import { Alert, Button, ConfirmDialog, Tooltip } from '@myclub/design-system';
import { EmptyState, PendingLabel } from '../../../ui';
import {
  mutationPendingLabel,
  revertActionLabel,
  transitionActionLabel,
} from '../../../model/structure/fiche/structurePhaseLifecycleActions';
import { structureDiagnosticIssueCopyFromStage } from '../../../model/structure/issues/structurePopulationShortfallPresentation';
import {
  remediationHref,
  isLiveCompetitionForDraftCopy,
  resolveDraftPrepareBodyMessage,
  resolveLifecycleAnticipatedMessage,
  resolveLifecycleMutationMessage,
  shouldShowDraftPrepareDisabledTooltip,
  resolveLifecycleRemediationLabel,
  shouldShowLifecycleRemediationLink,
  shouldShowPrimaryBlockMessage,
  shouldShowRevertDisabledParagraph,
} from '../../../model/structure/problems';
import {
  isLifecycleActionCode,
  isLifecycleRevertCode,
} from '../../../model/structure/fiche/structurePhaseStatusBandModel';
import { useStructureStageLifecycleMutation } from '../shared/useStructureStageLifecycleMutation';
import { shouldShowCupEntryMaterializedMatchesStartAlert } from '../../../model/structure/matchs/cupMatchProductionPresentation';

function revertActionIcon(code: StructureStageLifecycleRevertCode) {
  switch (code) {
    case 'SuspendStage':
      return <PauseIcon size="sm" aria-hidden="true" />;
    case 'ResumeStage':
      return <PlayIcon size="sm" aria-hidden="true" />;
    case 'RevertToDraftStage':
    case 'RevertToReadyStage':
      return <UndoIcon size="sm" aria-hidden="true" />;
    default:
      return null;
  }
}

function revertButtonVariant(
  code: StructureStageLifecycleRevertCode,
): 'attention' | 'secondary' {
  return code === 'SuspendStage' ? 'attention' : 'secondary';
}

function revertShowsLabelOnlyInTooltip(
  code: StructureStageLifecycleRevertCode,
): boolean {
  return (
    code === 'SuspendStage' ||
    code === 'ResumeStage' ||
    code === 'RevertToDraftStage' ||
    code === 'RevertToReadyStage'
  );
}

function revertPendingSpinner() {
  return <span className="ds-spinner ds-spinner--sm" aria-hidden="true" />;
}

function LifecycleRevertIconButton({
  code,
  enabled,
  busy,
  pending,
  tooltip,
  onActivate,
  t,
}: {
  code: StructureStageLifecycleRevertCode;
  enabled: boolean;
  busy: boolean;
  pending: boolean;
  tooltip: string;
  onActivate: () => void;
  t: ReturnType<typeof useTranslation<'structure'>>['t'];
}) {
  const iconOnlyControl = revertShowsLabelOnlyInTooltip(code);
  const revertLabel = revertActionLabel(t, code);
  const revertIcon =
    pending && iconOnlyControl
      ? revertPendingSpinner()
      : pending
        ? undefined
        : revertActionIcon(code);

  return (
    <Tooltip content={tooltip}>
      <span className="structure-operational-tile__action-wrap">
        {iconOnlyControl ? (
          <Button
            variant={revertButtonVariant(code)}
            size="sm"
            iconOnly
            disabled={busy || !enabled}
            aria-label={revertLabel}
            onClick={onActivate}
            icon={revertIcon ?? revertActionIcon(code)}
          />
        ) : (
          <Button
            variant={revertButtonVariant(code)}
            size="sm"
            disabled={busy || !enabled}
            aria-label={revertLabel}
            onClick={onActivate}
            icon={revertIcon}
          >
            {pending ? (
              <PendingLabel>{mutationPendingLabel(t, code)}</PendingLabel>
            ) : (
              revertLabel
            )}
          </Button>
        )}
      </span>
    </Tooltip>
  );
}

function transitionActionIcon(
  code: 'PrepareStage' | 'StartStage' | 'CompleteStage',
) {
  switch (code) {
    case 'PrepareStage':
      return <CheckIcon size="sm" aria-hidden="true" />;
    case 'StartStage':
      return <PlayIcon size="sm" aria-hidden="true" />;
    case 'CompleteStage':
      // Finish flag — the rounds stat uses a different glyph.
      return <NextActionIcon size="sm" aria-hidden="true" />;
    default:
      return null;
  }
}

type LifecycleChromePart = 'full' | 'actions' | 'messages' | 'header';

function LifecycleMutationAlert({
  error,
  t,
}: {
  error: unknown;
  t: ReturnType<typeof useTranslation<'structure'>>['t'];
}) {
  if (!error) {
    return null;
  }
  return (
    <Alert tone="danger" role="alert">
      {resolveLifecycleMutationMessage(t, error)}
    </Alert>
  );
}

/** Draft — single Prepare surface (empty state); no production, no duplicate CTA. */
export function StructurePhaseDraftMatchsPrepare({
  competitionId,
  stage,
  competitionStatus = null,
  part = 'full',
}: {
  competitionId: string;
  stage: StructureStageHubSummary;
  competitionStatus?: CompetitionStatus | null;
  part?: LifecycleChromePart;
}) {
  const { t } = useTranslation('structure');
  const rosterCopyContext = structureDiagnosticIssueCopyFromStage(stage);
  const transitionMutation = useStructureStageLifecycleMutation(
    competitionId,
    stage.stageId,
  );

  const transition = stage.lifecycle?.transition;
  const prepareProjected = transition?.code === 'PrepareStage';
  const actionEnabled = transition?.enabled ?? false;
  const disabledReason = transition?.disabledReasonCode ?? null;
  const lifecycleProblem = transition?.problem ?? null;
  const showBlockMessage =
    prepareProjected &&
    !actionEnabled &&
    shouldShowPrimaryBlockMessage(stage.status, disabledReason);

  const busy = transitionMutation.isPending;
  const statusMessage = resolveDraftPrepareBodyMessage(
    t,
    showBlockMessage,
    disabledReason,
    lifecycleProblem,
    rosterCopyContext,
    competitionStatus,
  );
  const liveStageNotReady =
    isLiveCompetitionForDraftCopy(competitionStatus) &&
    disabledReason === 'StageNotReady';
  const prepareDisabledTooltip =
    prepareProjected &&
    shouldShowDraftPrepareDisabledTooltip(disabledReason, actionEnabled)
      ? liveStageNotReady
        ? statusMessage
        : resolveLifecycleAnticipatedMessage(
            t,
            disabledReason!,
            lifecycleProblem,
            rosterCopyContext,
          )
      : null;

  const prepareButtonInner = (
    <Button
      variant="primary"
      size="sm"
      disabled={busy || !actionEnabled}
      aria-label={transitionActionLabel(t, 'PrepareStage')}
      onClick={() => transitionMutation.mutate('PrepareStage')}
      icon={
        transitionMutation.isPending
          ? undefined
          : transitionActionIcon('PrepareStage')
      }
    >
      {transitionMutation.isPending ? (
        <PendingLabel>{mutationPendingLabel(t, 'PrepareStage')}</PendingLabel>
      ) : (
        transitionActionLabel(t, 'PrepareStage')
      )}
    </Button>
  );

  const prepareButton =
    prepareDisabledTooltip && !actionEnabled ? (
      <Tooltip content={prepareDisabledTooltip}>
        <span className="structure-operational-tile__action-wrap">
          {prepareButtonInner}
        </span>
      </Tooltip>
    ) : (
      prepareButtonInner
    );

  const errorAlert = transitionMutation.isError ? (
    <LifecycleMutationAlert error={transitionMutation.error} t={t} />
  ) : null;

  if (part === 'header') {
    // Button and error share this instance, which owns the mutation.
    return (
      <>
        {prepareProjected ? (
          <div className="structure-fiche__header-lifecycle-panel">
            <div
              className="structure-fiche__header-lifecycle-toolbar"
              aria-label={t('lifecycle.state.Draft.lead')}
            >
              {prepareButton}
            </div>
          </div>
        ) : null}
        <div className="structure-fiche__header-lifecycle-messages">
          {errorAlert}
        </div>
      </>
    );
  }

  if (part === 'actions') {
    return prepareProjected ? prepareButton : null;
  }

  if (part === 'messages') {
    if (!statusMessage && !errorAlert) {
      return null;
    }
    return (
      <div
        className="structure-operational-strip__lifecycle"
        aria-label={t('lifecycle.state.Draft.lead')}
      >
        {statusMessage ? (
          <p className="structure-operational-strip__lifecycle-meta">
            {statusMessage}
          </p>
        ) : null}
        {errorAlert}
      </div>
    );
  }

  return (
    <div
      className="structure-operational-strip__lifecycle"
      aria-label={t('lifecycle.state.Draft.lead')}
    >
      <div className="structure-operational-strip__empty">
        <EmptyState
          variant="idle"
          icon={prepareProjected ? prepareButton : undefined}
          iconAccessible={prepareProjected}
        >
          {statusMessage}
        </EmptyState>
      </div>
      {errorAlert}
    </div>
  );
}

/** Ready / Running / Suspended — lifecycle messages and transition CTAs (no match progress gauge here). */
export function StructurePhaseMatchsLifecycleBlock({
  competitionId,
  stage,
  productionBusy = false,
  leadingActions,
  part = 'full',
}: {
  competitionId: string;
  stage: StructureStageHubSummary;
  productionBusy?: boolean;
  /** Materialize / dematerialize — leftmost on the lifecycle action row. */
  leadingActions?: ReactNode;
  part?: LifecycleChromePart;
}) {
  const status = stage.status;
  if (status === 'Draft' || status === 'Completed' || status === undefined) {
    return null;
  }

  return (
    <StructurePhaseMatchsLifecycleBlockBody
      competitionId={competitionId}
      stage={stage}
      productionBusy={productionBusy}
      leadingActions={leadingActions}
      part={part}
    />
  );
}

function StructurePhaseMatchsLifecycleBlockBody({
  competitionId,
  stage,
  productionBusy,
  leadingActions,
  part,
}: {
  competitionId: string;
  stage: StructureStageHubSummary;
  productionBusy: boolean;
  leadingActions?: ReactNode;
  part: LifecycleChromePart;
}) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const rosterCopyContext = structureDiagnosticIssueCopyFromStage(stage);
  const [pendingComplete, setPendingComplete] = useState(false);
  const transitionMutation = useStructureStageLifecycleMutation(
    competitionId,
    stage.stageId,
  );

  const lifecycle = stage.lifecycle;
  const transition = lifecycle?.transition;
  const transitionCode = transition?.code;
  const projectedAction = isLifecycleActionCode(transitionCode)
    ? transitionCode
    : null;
  const actionEnabled = transition?.enabled ?? false;
  const showPrimaryButton = projectedAction != null;

  const cancelStart = lifecycle?.cancelStartTransition;
  const cancelStartCode =
    isLifecycleRevertCode(cancelStart?.code) &&
    cancelStart.code === 'RevertToReadyStage'
      ? cancelStart.code
      : null;
  const cancelStartEnabled = cancelStart?.enabled ?? false;
  const showCancelStartControl = cancelStartCode != null;
  const cancelStartDisabledReason = cancelStart?.disabledReasonCode ?? null;
  const cancelStartTooltip =
    showCancelStartControl && !cancelStartEnabled && cancelStartDisabledReason
      ? resolveLifecycleAnticipatedMessage(
          t,
          cancelStartDisabledReason,
          cancelStart?.problem ?? null,
          rosterCopyContext,
        )
      : cancelStartCode
        ? revertActionLabel(t, cancelStartCode)
        : null;

  const revert = lifecycle?.revertTransition;
  const revertCode = isLifecycleRevertCode(revert?.code) ? revert.code : null;
  const revertEnabled = revert?.enabled ?? false;
  const pauseResumeCode =
    revertCode === 'SuspendStage' || revertCode === 'ResumeStage'
      ? revertCode
      : null;
  const backwardRevertCode =
    revertCode === 'RevertToDraftStage' ? revertCode : null;
  const showPauseResumeControl = pauseResumeCode != null;
  const showBackwardRevertControl = backwardRevertCode != null;

  const disabledReason = transition?.disabledReasonCode ?? null;
  const lifecycleProblem = transition?.problem ?? null;
  const showBlockMessage =
    projectedAction != null &&
    !actionEnabled &&
    shouldShowPrimaryBlockMessage(stage.status, disabledReason);

  const revertDisabledReason = revert?.disabledReasonCode ?? null;
  const pauseResumeTooltip =
    showPauseResumeControl && !revertEnabled && revertDisabledReason
      ? resolveLifecycleAnticipatedMessage(
          t,
          revertDisabledReason,
          revert?.problem ?? null,
          rosterCopyContext,
        )
      : null;
  const showRevertParagraph =
    showPauseResumeControl &&
    !revertEnabled &&
    shouldShowRevertDisabledParagraph(revertDisabledReason);

  const blockAriaLabel = t(`lifecycle.state.${stage.status}.lead`);
  const busy = transitionMutation.isPending || productionBusy;
  const pendingCode = transitionMutation.variables;

  const remediationTarget = remediationHref(stage);
  const remediationLabelKey = transition?.remediation?.labelKey ?? null;
  const showRemediationLink =
    showBlockMessage &&
    shouldShowLifecycleRemediationLink(
      disabledReason,
      remediationTarget,
      remediationLabelKey,
    );
  const cupEntryStartBannerActive =
    shouldShowCupEntryMaterializedMatchesStartAlert(stage);

  const hasCopy =
    (showBlockMessage && disabledReason && !cupEntryStartBannerActive) ||
    (showRevertParagraph && revertDisabledReason) ||
    transitionMutation.isError;

  const missingPlannedMatchCount =
    lifecycle?.matchProgress?.missingPlannedMatchCount ?? 0;
  const primaryDisabledTooltip =
    showPrimaryButton &&
    projectedAction &&
    !actionEnabled &&
    disabledReason &&
    !cupEntryStartBannerActive
      ? disabledReason === 'MissingPlannedMatches' &&
        missingPlannedMatchCount > 0
        ? t('problems.lifecycle.MissingPlannedMatchesCount', {
            count: missingPlannedMatchCount,
          })
        : resolveLifecycleAnticipatedMessage(
            t,
            disabledReason,
            lifecycleProblem,
            rosterCopyContext,
          )
      : null;

  const hasLifecycleActionsEnd =
    showPrimaryButton ||
    showPauseResumeControl ||
    showCancelStartControl ||
    showBackwardRevertControl;

  const hasActions = hasLifecycleActionsEnd || leadingActions != null;

  const messageStack = hasCopy ? (
    <div className="structure-operational-strip__message-stack">
      {showBlockMessage && disabledReason && !cupEntryStartBannerActive ? (
        <p className="structure-operational-strip__lifecycle-meta">
          {disabledReason === 'MissingPlannedMatches' &&
          missingPlannedMatchCount > 0
            ? t('problems.lifecycle.MissingPlannedMatchesCount', {
                count: missingPlannedMatchCount,
              })
            : resolveLifecycleAnticipatedMessage(
                t,
                disabledReason,
                lifecycleProblem,
                rosterCopyContext,
              )}
          {showRemediationLink && remediationTarget
            ? (() => {
                const label = resolveLifecycleRemediationLabel(
                  t,
                  remediationLabelKey,
                );
                return label ? (
                  <>
                    {' '}
                    <Link className="ds-text-link" to={remediationTarget}>
                      {label}
                    </Link>
                  </>
                ) : null;
              })()
            : null}
        </p>
      ) : null}
      {showRevertParagraph && revertDisabledReason ? (
        <p className="structure-operational-strip__lifecycle-meta">
          {resolveLifecycleAnticipatedMessage(
            t,
            revertDisabledReason,
            revert?.problem ?? null,
            rosterCopyContext,
          )}
        </p>
      ) : null}
      {transitionMutation.isError ? (
        <LifecycleMutationAlert error={transitionMutation.error} t={t} />
      ) : null}
    </div>
  ) : null;

  const lifecycleActionsEnd = hasLifecycleActionsEnd ? (
    <div className="structure-operational-strip__section-actions-end">
      {showPrimaryButton && projectedAction
        ? (() => {
            const primaryInner = (
              <Button
                variant="primary"
                size="sm"
                disabled={busy || !actionEnabled}
                aria-label={transitionActionLabel(t, projectedAction)}
                onClick={() => {
                  if (projectedAction === 'CompleteStage') {
                    setPendingComplete(true);
                    return;
                  }
                  transitionMutation.mutate(projectedAction);
                }}
                icon={
                  transitionMutation.isPending &&
                  pendingCode === projectedAction
                    ? undefined
                    : transitionActionIcon(projectedAction)
                }
              >
                {transitionMutation.isPending &&
                pendingCode === projectedAction ? (
                  <PendingLabel>
                    {mutationPendingLabel(t, projectedAction)}
                  </PendingLabel>
                ) : (
                  transitionActionLabel(t, projectedAction)
                )}
              </Button>
            );
            return primaryDisabledTooltip && !actionEnabled ? (
              <Tooltip content={primaryDisabledTooltip}>
                <span className="structure-operational-tile__action-wrap">
                  {primaryInner}
                </span>
              </Tooltip>
            ) : (
              primaryInner
            );
          })()
        : null}
      {showPauseResumeControl && pauseResumeCode ? (
        <LifecycleRevertIconButton
          code={pauseResumeCode}
          enabled={revertEnabled}
          busy={busy}
          pending={
            transitionMutation.isPending && pendingCode === pauseResumeCode
          }
          tooltip={pauseResumeTooltip ?? revertActionLabel(t, pauseResumeCode)}
          onActivate={() => transitionMutation.mutate(pauseResumeCode)}
          t={t}
        />
      ) : null}
      {showCancelStartControl && cancelStartCode ? (
        <LifecycleRevertIconButton
          code={cancelStartCode}
          enabled={cancelStartEnabled}
          busy={busy}
          pending={
            transitionMutation.isPending && pendingCode === cancelStartCode
          }
          tooltip={cancelStartTooltip ?? revertActionLabel(t, cancelStartCode)}
          onActivate={() => transitionMutation.mutate(cancelStartCode)}
          t={t}
        />
      ) : null}
      {showBackwardRevertControl && backwardRevertCode ? (
        <LifecycleRevertIconButton
          code={backwardRevertCode}
          enabled={revertEnabled}
          busy={busy}
          pending={
            transitionMutation.isPending && pendingCode === backwardRevertCode
          }
          tooltip={revertActionLabel(t, backwardRevertCode)}
          onActivate={() => transitionMutation.mutate(backwardRevertCode)}
          t={t}
        />
      ) : null}
    </div>
  ) : null;

  const actionsRow = hasActions ? (
    <div className="structure-operational-strip__section-actions">
      {leadingActions ? (
        <div className="structure-operational-strip__section-actions-start">
          {leadingActions}
        </div>
      ) : null}
      {lifecycleActionsEnd}
    </div>
  ) : null;

  if (part === 'header') {
    // Buttons and error share this instance, which owns the mutation.
    return (
      <>
        {hasLifecycleActionsEnd ? (
          <div className="structure-fiche__header-lifecycle-panel">
            <div
              className="structure-fiche__header-lifecycle-toolbar"
              aria-label={blockAriaLabel}
            >
              {lifecycleActionsEnd}
            </div>
          </div>
        ) : null}
        <div className="structure-fiche__header-lifecycle-messages">
          {transitionMutation.isError ? (
            <LifecycleMutationAlert error={transitionMutation.error} t={t} />
          ) : null}
        </div>
        {pendingComplete ? (
          <ConfirmDialog
            open
            title={t('lifecycle.toast.completeTitle')}
            message={t('lifecycle.toast.completeMessage')}
            confirmLabel={t('lifecycle.toast.completeConfirm')}
            cancelLabel={tCommon('cancel')}
            closeLabel={tCommon('close')}
            confirmPending={transitionMutation.isPending}
            onConfirm={() => {
              setPendingComplete(false);
              transitionMutation.mutate('CompleteStage');
            }}
            onCancel={() => setPendingComplete(false)}
          />
        ) : null}
      </>
    );
  }

  if (part === 'actions') {
    if (!hasLifecycleActionsEnd) {
      return null;
    }
    return (
      <div
        className="structure-fiche__header-lifecycle-toolbar"
        aria-label={blockAriaLabel}
      >
        {lifecycleActionsEnd}
      </div>
    );
  }

  if (part === 'messages') {
    if (!messageStack) {
      return null;
    }
    return (
      <div
        className="structure-operational-strip__lifecycle"
        aria-label={blockAriaLabel}
      >
        {messageStack}
      </div>
    );
  }

  if (!hasCopy && !hasActions) {
    return pendingComplete ? (
      <ConfirmDialog
        open
        title={t('lifecycle.toast.completeTitle')}
        message={t('lifecycle.toast.completeMessage')}
        confirmLabel={t('lifecycle.toast.completeConfirm')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        confirmPending={transitionMutation.isPending}
        onConfirm={() => {
          setPendingComplete(false);
          transitionMutation.mutate('CompleteStage');
        }}
        onCancel={() => setPendingComplete(false)}
      />
    ) : null;
  }

  return (
    <div
      className="structure-operational-strip__lifecycle"
      aria-label={blockAriaLabel}
    >
      {actionsRow}
      {messageStack}
      {pendingComplete ? (
        <ConfirmDialog
          open
          title={t('lifecycle.toast.completeTitle')}
          message={t('lifecycle.toast.completeMessage')}
          confirmLabel={t('lifecycle.toast.completeConfirm')}
          cancelLabel={tCommon('cancel')}
          closeLabel={tCommon('close')}
          confirmPending={transitionMutation.isPending}
          onConfirm={() => {
            setPendingComplete(false);
            transitionMutation.mutate('CompleteStage');
          }}
          onCancel={() => setPendingComplete(false)}
        />
      ) : null}
    </div>
  );
}
