import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Tooltip } from '@myclub/design-system';
import {
  DrawPendingIcon,
  TrashIcon,
  UnlockIcon,
} from '../../../playup-ui/icons/contentIcons';
import { SettingsNavIcon } from '../../../playup-ui/icons/shellIcons';
import type { StructureStageHubSummary } from '../../../types';
import { PendingLabel } from '../../../ui';
import { StructureDrawReadinessChecklist } from '../draw/StructureDrawReadinessChecklist';
import type { StructurePlacementOperationalSectionProps } from '../../../model/structure/fiche/structurePlacementOperationalProps';
import { StripSection } from './structureOperationalStripSection';
import { StripOperationalMessage } from '../shared/structureOperationalStripUi';
import { Link } from 'react-router-dom';
import { shouldShowCompositionPrepActions } from '../../../model/structure/composition/compositionTilePresentation';
import {
  SectionUpdatingBody,
  primaryBtn,
  secondaryBtn,
} from './structureOperationalStripMetrics';

export function StructureStripDrawColumn(
  props: StructurePlacementOperationalSectionProps & {
    index: number;
    drawApplied: boolean;
    titleChipRefreshing?: boolean;
    titlePresentation?: 'subtitle' | 'hidden';
    structureHubBackgroundRefresh?: boolean;
    formatKind?: StructureStageHubSummary['formatKind'];
  },
) {
  const compactDangerIcon =
    'ds-btn ds-btn--destructive ds-icon-button ds-icon-button--compact';

  const { t } = useTranslation('structure');
  const { t: tDraw } = useTranslation('draw');

  const showActivate = props.showActivateDrawCta;
  const drawEngaged = props.showDrawCta;
  const deactivateBlocked =
    props.hasNonCancelledDraw || props.deactivateDrawPending;

  const drawBlockedNote =
    props.showCreateBlockedCaption && props.createBlockedShort ? (
      <StripOperationalMessage kind="attention">
        {props.createBlockedShort}
        {(props.createBlockedNamedLines ?? []).map((line, index) => (
          <span key={index} className="ds-body">
            <br />
            {line}
          </span>
        ))}
        {props.createBlockedReason === 'belowMinimumTeams' ? (
          <>
            {' '}
            <Link
              className="ds-text-link"
              to={`/competitions/${props.competitionId}/teams`}
            >
              {t('fiche.drawWorkflow.createBlocked.echoTeams')}
            </Link>
          </>
        ) : null}
      </StripOperationalMessage>
    ) : null;

  const drawInitialLoading =
    props.showDrawCta && props.drawOperationalReady === false;
  const drawUpdatingLabel = t('fiche.operational.draw.loading');

  const compositionDrawDeactivate = (
    <Tooltip
      content={
        props.hasNonCancelledDraw
          ? t('regulation.deactivateDrawBlockedHint')
          : t('fiche.deactivateDraw')
      }
    >
      <span className="structure-operational-tile__action-wrap">
        <button
          type="button"
          className={`${compactDangerIcon} structure-operational-strip__composition-draw-deactivate`}
          disabled={deactivateBlocked}
          aria-label={t('fiche.deactivateDraw')}
          onClick={props.onDeactivateDraw}
        >
          {props.deactivateDrawPending ? (
            <span className="ds-spinner ds-spinner--sm" aria-hidden="true" />
          ) : (
            <TrashIcon size="sm" />
          )}
        </button>
      </span>
    </Tooltip>
  );

  const compositionLaunchButton = (
    label: string,
    onClick: () => void,
    options?: {
      disabled?: boolean;
      disabledTitle?: string;
      variant?: 'primary' | 'secondary';
      viewDrawWorkflow?: boolean;
    },
  ) => {
    const btnClass =
      options?.variant === 'secondary' ? secondaryBtn : primaryBtn;
    const disabled = options?.disabled ?? false;
    const disabledTitle = options?.disabledTitle;
    const viewDrawAttrs = options?.viewDrawWorkflow
      ? { 'data-action': 'view-draw-workflow' as const }
      : {};
    return disabled ? (
      <Tooltip content={disabledTitle ?? label}>
        <span className="structure-operational-tile__action-wrap structure-operational-strip__composition-draw-cta-wrap">
          <button
            type="button"
            className={btnClass}
            disabled
            {...viewDrawAttrs}
          >
            <DrawPendingIcon size="sm" />
            {label}
          </button>
        </span>
      </Tooltip>
    ) : (
      <button
        type="button"
        className={btnClass}
        onClick={onClick}
        {...viewDrawAttrs}
      >
        <DrawPendingIcon size="sm" />
        {label}
      </button>
    );
  };

  let body: ReactNode;

  const readOnlyCompletedFinal = props.stageStatus === 'Completed';
  const compositionExploitation = !shouldShowCompositionPrepActions(
    props.compositionTileMode ?? 'prep',
  );

  const showDrawReadinessChecklist =
    shouldShowCompositionPrepActions(props.compositionTileMode ?? 'prep') &&
    drawEngaged &&
    !props.drawApplied &&
    (props.stageStatus === 'Ready' || props.canEditDraw) &&
    props.drawReadinessChecklist != null &&
    props.drawReadinessChecklist.length > 0;

  const drawReadinessList = showDrawReadinessChecklist ? (
    <StructureDrawReadinessChecklist items={props.drawReadinessChecklist!} />
  ) : null;

  if (compositionExploitation && drawEngaged) {
    body = (
      <div className="structure-operational-strip__composition-draw">
        {props.staleDrawResolutionPanel}
        {!props.staleDrawResolutionPanel && props.drawApplied ? (
          <StripOperationalMessage kind="success">
            {t('fiche.operational.draw.appliedMessage')}
          </StripOperationalMessage>
        ) : null}
        {compositionLaunchButton(
          t('fiche.viewDrawWorkflow'),
          props.onOpenDrawWorkflow,
          { variant: 'secondary', viewDrawWorkflow: true },
        )}
      </div>
    );
  } else if (readOnlyCompletedFinal && drawEngaged) {
    if (props.drawApplied) {
      body = (
        <div className="structure-operational-strip__composition-draw">
          <StripOperationalMessage kind="success">
            {t('fiche.operational.draw.appliedMessage')}
          </StripOperationalMessage>
          {compositionLaunchButton(
            t('fiche.viewDrawWorkflow'),
            props.onOpenDrawWorkflow,
            { variant: 'secondary', viewDrawWorkflow: true },
          )}
        </div>
      );
    } else {
      body = (
        <StripOperationalMessage kind="info">
          {t('fiche.operational.draw.unavailable')}
        </StripOperationalMessage>
      );
    }
  } else if (showActivate) {
    body = (
      <div className="structure-operational-strip__composition-draw">
        {compositionLaunchButton(t('fiche.activateDraw'), props.onActivateDraw)}
      </div>
    );
  } else if (drawEngaged) {
    const launchLabel = props.drawApplied
      ? t('fiche.viewDrawWorkflow')
      : t('fiche.performDraw');
    const drawSetupEditable = props.canEditDraw && !props.drawApplied;
    const showNamedGroupsNote =
      props.formatKind === 'Groups' &&
      (props.createBlockedNamedLines?.length ?? 0) > 0;
    body = (
      <div className="structure-operational-strip__composition-draw">
        {(!showDrawReadinessChecklist || showNamedGroupsNote) &&
        drawBlockedNote ? (
          <div className="structure-operational-strip__message-stack">
            {drawBlockedNote}
          </div>
        ) : null}
        {props.staleDrawResolutionPanel}
        {!props.staleDrawResolutionPanel && props.drawApplied ? (
          <StripOperationalMessage kind="success">
            {t('fiche.operational.draw.appliedMessage')}
          </StripOperationalMessage>
        ) : null}
        <div className="structure-operational-strip__composition-draw-stack">
          {props.showDrawCta
            ? compositionLaunchButton(launchLabel, props.onOpenDrawWorkflow, {
                disabled: props.blockPerformDrawCta,
                disabledTitle: props.createBlockedShort ?? launchLabel,
                variant: props.drawApplied ? 'secondary' : 'primary',
                viewDrawWorkflow: props.drawApplied,
              })
            : null}
          {drawSetupEditable ? (
            <div className="structure-operational-strip__composition-draw-toolbar">
              <button
                type="button"
                className={`${secondaryBtn} structure-operational-strip__composition-draw-params`}
                onClick={props.onEditDrawParams}
              >
                <SettingsNavIcon size="sm" />
                {t('fiche.drawParamsAction')}
              </button>
              {compositionDrawDeactivate}
            </div>
          ) : null}
          {props.showReleaseCta ? (
            <button
              type="button"
              className={secondaryBtn}
              disabled={props.releasePending || props.releaseDisabled}
              title={props.releaseDisabledReason ?? undefined}
              onClick={props.onReleasePlacements}
            >
              {props.releasePending ? (
                <PendingLabel>{tDraw('releasingPlacements')}</PendingLabel>
              ) : (
                <>
                  <UnlockIcon size="sm" />
                  {props.releaseButtonLabel}
                </>
              )}
            </button>
          ) : null}
        </div>
        {drawReadinessList}
      </div>
    );
  } else {
    body = (
      <StripOperationalMessage kind="info">
        {t('fiche.operational.draw.unavailable')}
      </StripOperationalMessage>
    );
  }

  return (
    <StripSection
      index={props.index}
      title={t('fiche.operational.cluster.draw')}
      titlePresentation={props.titlePresentation}
      titleIcon={
        props.titlePresentation === 'subtitle' ? (
          <DrawPendingIcon size="sm" />
        ) : undefined
      }
      titleChipRefreshing={props.titleChipRefreshing}
    >
      <SectionUpdatingBody
        updating={
          drawInitialLoading &&
          !(
            props.structureHubBackgroundRefresh &&
            props.drawOperationalReady === true
          )
        }
        label={drawUpdatingLabel}
      >
        {body}
      </SectionUpdatingBody>
    </StripSection>
  );
}
