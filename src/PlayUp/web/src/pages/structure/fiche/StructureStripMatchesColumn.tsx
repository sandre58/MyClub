import { type UseMutationResult } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { useId, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';
import type { TFunction } from 'i18next';
import { RatioMessageGauge } from '@myclub/design-system';
import { Button, Tooltip } from '@myclub/design-system';
import {
  CreateMatchesIcon,
  TrashIcon,
} from '../../../playup-ui/icons/contentIcons';
import type {
  StructureMatchProductionGauge,
  StructureStageHubSummary,
} from '../../../types';
import { MutationError, PendingLabel } from '../../../ui';
import { StructureOperationalRatioGauge } from '../shared/StructureOperationalGauge';
import type { StructurePlacementOperationalSectionProps } from '../../../model/structure/fiche/structurePlacementOperationalProps';
import {
  materializeDisabledCaption,
  shouldConfirmCupMaterializeWithIncompleteEntryRound,
  type MaterializePresentation,
} from '../../../model/structure/fiche/structureMaterializeCopy';
import {
  drawPoolToneToRatioGaugeTone,
  operationalStripPoolTone,
} from '../../../model/structure/fiche/structureOperationalCopy';
import { resolveDrawCtaPoolTone } from '../../../model/structure/draw/structureDrawCtaPool';
import { CupMatchProductionFoldableSection } from '../matchs/CupMatchProductionFoldableSection';
import { cupMatchProductionShowsPerRoundBreakdown } from '../../../model/structure/matchs/cupMatchProductionPresentation';
import { shouldShowCupEntryMaterializedMatchesStartAlert } from '../../../model/structure/matchs/cupMatchProductionPresentation';
import { StructureMatchPhaseProgressGauge } from '../matchs/StructureMatchPhaseProgressGauge';
import {
  resolveAsideMatchsStripContent,
  shouldShowProductionInMatchsSection,
} from '../../../model/structure/matchs/structureMatchsSectionUi';
import { CupEntryRoundPlacementGauge } from './CupEntryRoundPlacementGauge';
import { CompositionInboundResolvedGauge } from '../shared/CompositionInboundResolvedGauge';
import type { CompositionTileMode } from '../../../model/structure/composition/compositionTilePresentation';
import {
  mapMessageKind,
  matchProductionDematerializeEnabled,
  matchProductionDematerializeScope,
  matchProductionDematerializeVisible,
  matchProductionDematerializeDisabledCaption,
  matchProductionCupMaterializeButtonCopy,
  matchProductionMaterializeActionLabel,
  matchProductionMaterializeDisabledCaption,
  matchProductionMaterializeEnabled,
  matchProductionMaterializeVisible,
  resolveMatchProductionFollowUpText,
  resolveMatchProductionFrozenPartialText,
  resolveMatchProductionGaugeView,
  resolveMatchProductionMeterText,
  resolveMatchProductionPoolTone,
  toRatioMessageGaugeKind,
} from '../../../model/structure/matchs/structureMatchProductionPresentation';
import {
  formatSwissMatchProgressCaption,
  resolveSwissMatchsGuidance,
} from '../../../model/structure/matchs/swissMatchsGuidance';
import { StructureSwissGenerateNextRoundBlock } from '../matchs/StructureSwissGenerateNextRoundBlock';
import {
  swissGenerateDisplayedBlockers,
  swissReadyGenerateGuidanceBlockers,
  swissShowsGenerateButtonInCluster,
} from '../../../model/structure/matchs/swissGenerateNextRoundStructure';
import { swissServerBlockersDisplayedInMatchs } from '../../../model/structure/matchs/swissGenerateNextRoundStructure';
import { resolveMatchExploitationProgress } from '../../../model/structure/matchs/structureMatchsSectionUi';
import { resolveGroupsPlacementMeterCopy } from '../../../model/structure/fiche/structureOperationalStripMessages';
import { StripSection } from './structureOperationalStripSection';
import {
  StripOperationalMessage,
  type StripOperationalMessageKind,
} from '../shared/structureOperationalStripUi';
import {
  RatioAside,
  MetricRow,
  MetricGaugeBlock,
} from './structureOperationalStripMetrics';

type MaterializeMutationResult = UseMutationResult<
  {
    createdCount: number;
    attachedMatchIds: string[];
    alreadyComplete: boolean;
  },
  Error,
  void
>;

type DematerializeMutationResult = UseMutationResult<
  {
    removedMatchCount: number;
    removedRoundNumber: number | null;
  },
  Error,
  void
>;

function renderMatchProductionPrerequisiteGauge(
  t: TFunction<'structure'>,
  gauge: StructureMatchProductionGauge,
  compositionMode: CompositionTileMode,
): ReactNode {
  switch (gauge.messageCode) {
    case 'PrerequisiteComposition':
    case 'PrerequisiteInboundFeed':
      return (
        <CompositionInboundResolvedGauge
          resolved={gauge.current}
          total={gauge.capacity}
          mode={compositionMode}
          className="structure-phase-match-tile__roster-resolution-gauge"
        />
      );
    case 'PrerequisiteCupEntryRound':
      return (
        <CupEntryRoundPlacementGauge
          filled={gauge.current}
          capacity={gauge.capacity}
          blocksPhaseStart={gauge.blocksPhaseStart === true}
          presentationKind={mapMessageKind(gauge.messageKind)}
        />
      );
    case 'PrerequisiteGroupsPlacement': {
      const messageKind = mapMessageKind(gauge.messageKind);
      const placementMeter = resolveGroupsPlacementMeterCopy({
        t,
        gaugeRatio: { filled: gauge.current, capacity: gauge.capacity },
        presentationKind: messageKind,
      });
      const poolTone = operationalStripPoolTone(
        placementMeter.kind,
        resolveDrawCtaPoolTone(gauge.current, gauge.capacity),
      );
      return (
        <RatioMessageGauge
          size="compact"
          current={gauge.current}
          capacity={gauge.capacity}
          messageKind={toRatioMessageGaugeKind(placementMeter.kind)}
          ratioTone={drawPoolToneToRatioGaugeTone(poolTone)}
          ratioCaption={t(
            'fiche.operational.production.groupsPlacementRatioCaption',
          )}
          message={placementMeter.text}
          ariaLabel={t('fiche.operational.production.meterAriaGroupsPlacement')}
        />
      );
    }
    default:
      return null;
  }
}

export function StructureStripMatchesColumn({
  index,
  stage,
  structureStages,
  presentation,
  materializeMutation,
  dematerializeMutation,
  dematerializeConfirmOpen: _dematerializeConfirmOpen,
  setDematerializeConfirmOpen,
  materializeConfirmOpen: _materializeConfirmOpen,
  setMaterializeConfirmOpen,
  onOpenSwissPreview,
  placement: _placement = null,
}: {
  index: number;
  stage: StructureStageHubSummary;
  structureStages: readonly StructureStageHubSummary[];
  presentation: MaterializePresentation | null;
  materializeMutation: MaterializeMutationResult;
  dematerializeMutation: DematerializeMutationResult;
  dematerializeConfirmOpen: boolean;
  setDematerializeConfirmOpen: (open: boolean) => void;
  materializeConfirmOpen: boolean;
  setMaterializeConfirmOpen: (open: boolean) => void;
  onOpenSwissPreview: (returnFocusRef: RefObject<HTMLElement | null>) => void;
  placement?: StructurePlacementOperationalSectionProps | null;
}) {
  const { t } = useTranslation('structure');
  const { t: tActions } = useTranslation('actions');
  const { t: tEnums } = useTranslation('enums');
  const swissGaugeLegendId = useId();

  const materialize = stage.materialize;
  const hubProduction = stage.matchProductionPresentation;
  const gaugeView = resolveMatchProductionGaugeView(stage);
  const gaugeRatio = gaugeView?.ratio ?? null;
  const productionGaugeMode = gaugeView?.mode ?? null;
  const productionPoolTone = resolveMatchProductionPoolTone(gaugeView);
  const showMaterializeCta = matchProductionMaterializeVisible(stage);
  const showDematerializeCta = matchProductionDematerializeVisible(stage);
  const asideStripContent = resolveAsideMatchsStripContent(stage, presentation);

  const showProduction = shouldShowProductionInMatchsSection(stage);

  const prerequisiteGauge = hubProduction?.prerequisiteGauge ?? null;
  const frozenPartial = hubProduction?.frozenPartial ?? null;

  const dematerializeScope = matchProductionDematerializeScope(stage);
  const dematerializeTitle =
    dematerializeScope === 'LastSwissRound'
      ? tActions('DematerializeLastSwissRound')
      : tActions('DematerializePhase');

  const matchMeter =
    hubProduction && gaugeView
      ? {
          text: resolveMatchProductionMeterText(
            t,
            hubProduction.primaryGauge,
            gaugeView.mode,
            stage,
          ),
          kind: gaugeView.messageKind,
        }
      : { text: '', kind: 'info' as StripOperationalMessageKind };

  const ratioLabel =
    productionGaugeMode === 'determined'
      ? t('fiche.operational.production.determinedRatioLabel')
      : t('fiche.operational.production.ratioLabel', {
          count: gaugeRatio?.filled ?? 0,
        });

  const meterCaption =
    productionGaugeMode === 'determined'
      ? t('fiche.operational.production.meterCaptionDetermined')
      : t('fiche.operational.production.meterCaptionMatches');

  const canShowMetric =
    showProduction && gaugeRatio != null && hubProduction != null;
  const frozenPartialPoolTone = frozenPartial
    ? resolveMatchProductionPoolTone({
        ratio: {
          filled: frozenPartial.current,
          capacity: frozenPartial.capacity,
        },
        messageKind: mapMessageKind(frozenPartial.messageKind),
        messageCode: frozenPartial.messageCode,
        mode: 'materialized',
      })
    : 'neutral';

  const materializeNeedsConfirm =
    materialize != null &&
    shouldConfirmCupMaterializeWithIncompleteEntryRound(materialize);

  const materializeDisabledTitle = matchProductionMaterializeDisabledCaption(
    stage,
    t,
  );
  const dematerializeDisabledTitle =
    matchProductionDematerializeDisabledCaption(stage, t);

  const requestMaterialize = () => {
    if (materializeNeedsConfirm) {
      setMaterializeConfirmOpen(true);
      return;
    }

    materializeMutation.mutate(undefined);
  };

  const asideCompositionMode: CompositionTileMode =
    stage.status === 'Completed'
      ? 'historical'
      : stage.status === 'Draft'
        ? 'prep'
        : 'exploitation';

  const showAsideProductionBody = asideStripContent.showProductionBody;

  let productionGauge: ReactNode = null;

  const swissGuidanceOnly = asideStripContent.showSwissGuidanceOnly
    ? resolveSwissMatchsGuidance(stage)
    : null;

  const productionGaugePhrasingRoot: 'div' | 'span' =
    showProduction &&
    frozenPartial == null &&
    swissGuidanceOnly == null &&
    gaugeRatio != null &&
    cupMatchProductionShowsPerRoundBreakdown(stage)
      ? 'span'
      : 'div';

  if (showAsideProductionBody) {
    if (frozenPartial != null) {
      productionGauge = (
        <MetricRow
          aside={
            <RatioAside
              current={frozenPartial.current}
              capacity={frozenPartial.capacity}
              label={t('fiche.operational.production.ratioLabel', {
                count: frozenPartial.current,
              })}
              poolTone={frozenPartialPoolTone}
            />
          }
          meter={
            <MetricGaugeBlock
              message={resolveMatchProductionFrozenPartialText(
                t,
                frozenPartial.messageCode,
                frozenPartial.current,
                frozenPartial.capacity,
              )}
              messageKind={mapMessageKind(frozenPartial.messageKind)}
              gauge={
                <StructureOperationalRatioGauge
                  current={frozenPartial.current}
                  capacity={frozenPartial.capacity}
                  caption={t(
                    'fiche.operational.production.meterCaptionMatches',
                  )}
                  ariaLabel={t('fiche.operational.production.meterAria')}
                  poolTone={frozenPartialPoolTone}
                  layout="trackOnly"
                />
              }
            />
          }
        />
      );
    } else if (swissGuidanceOnly != null) {
      productionGauge = (
        <StripOperationalMessage kind="info">
          {formatSwissMatchProgressCaption(t, swissGuidanceOnly)}
        </StripOperationalMessage>
      );
    } else if (canShowMetric && gaugeRatio != null) {
      productionGauge = (
        <MetricRow
          as={productionGaugePhrasingRoot}
          aside={
            <RatioAside
              as={productionGaugePhrasingRoot}
              current={gaugeRatio.filled}
              capacity={gaugeRatio.capacity}
              label={ratioLabel}
              poolTone={productionPoolTone}
            />
          }
          meter={
            <MetricGaugeBlock
              phrasingRoot={productionGaugePhrasingRoot}
              message={matchMeter.text}
              messageKind={matchMeter.kind}
              gauge={
                <StructureOperationalRatioGauge
                  current={gaugeRatio.filled}
                  capacity={gaugeRatio.capacity}
                  caption={meterCaption}
                  ariaLabel={t('fiche.operational.production.meterAria')}
                  poolTone={productionPoolTone}
                  layout="trackOnly"
                  rootAs={productionGaugePhrasingRoot}
                />
              }
            />
          }
        />
      );
    }
  }

  const followUpMessage =
    hubProduction?.followUp != null ? (
      <div className="structure-operational-strip__production-follow-up">
        <StripOperationalMessage
          kind={mapMessageKind(hubProduction.followUp.messageKind)}
        >
          {resolveMatchProductionFollowUpText(
            t,
            hubProduction.followUp.messageCode,
          )}
        </StripOperationalMessage>
      </div>
    ) : null;

  const prerequisiteGaugeSection =
    prerequisiteGauge != null
      ? renderMatchProductionPrerequisiteGauge(
          t,
          prerequisiteGauge,
          asideCompositionMode,
        )
      : null;

  const asideBlockedCompactMessage =
    showProduction &&
    hubProduction?.showPrimaryGauge !== false &&
    frozenPartial == null &&
    materialize &&
    gaugeRatio == null &&
    prerequisiteGauge == null ? (
      <StripOperationalMessage kind="attention">
        {presentation === 'blocked'
          ? materializeDisabledCaption(materialize, t, stage)
          : t('fiche.operational.production.emptyStructuralTitle')}
      </StripOperationalMessage>
    ) : null;

  const asideCompactProblemSlot = asideBlockedCompactMessage ? (
    <div className="structure-operational-strip__aside-problem">
      {asideBlockedCompactMessage}
    </div>
  ) : null;

  const asidePrerequisiteSlot = prerequisiteGaugeSection ? (
    <div className="structure-operational-strip__aside-problem">
      {prerequisiteGaugeSection}
    </div>
  ) : null;

  const productionLeadingActions =
    asideStripContent.showProductionLeadingActions ? (
      <>
        {showMaterializeCta
          ? (() => {
              const cupMaterializeCopy =
                matchProductionCupMaterializeButtonCopy(stage, tActions, t);
              const accessibleName = matchProductionMaterializeActionLabel(
                stage,
                tActions,
                t,
              );
              const disabled =
                !matchProductionMaterializeEnabled(stage) ||
                materializeMutation.isPending;
              const materializeLabelContent = cupMaterializeCopy?.hint ? (
                <span className="structure-operational-strip__materialize-btn-copy">
                  <span className="structure-operational-strip__materialize-btn-label">
                    {cupMaterializeCopy.label}
                  </span>
                  <span className="structure-operational-strip__materialize-btn-hint">
                    {cupMaterializeCopy.hint}
                  </span>
                </span>
              ) : (
                (cupMaterializeCopy?.label ?? accessibleName)
              );
              const button = (
                <Button
                  variant="primary"
                  size="sm"
                  disabled={disabled}
                  aria-label={accessibleName}
                  onClick={requestMaterialize}
                  icon={
                    materializeMutation.isPending ? undefined : (
                      <CreateMatchesIcon size="sm" aria-hidden="true" />
                    )
                  }
                >
                  {materializeMutation.isPending ? (
                    <PendingLabel>{materializeLabelContent}</PendingLabel>
                  ) : (
                    materializeLabelContent
                  )}
                </Button>
              );
              const wrapClass =
                'structure-operational-tile__action-wrap structure-operational-strip__materialize-action-wrap';
              return disabled && materializeDisabledTitle ? (
                <Tooltip content={materializeDisabledTitle}>
                  <span className={wrapClass}>{button}</span>
                </Tooltip>
              ) : (
                <span className={wrapClass}>{button}</span>
              );
            })()
          : null}
        {showDematerializeCta
          ? (() => {
              const disabled =
                !matchProductionDematerializeEnabled(stage) ||
                dematerializeMutation.isPending;
              const swissGenerateInCluster =
                swissShowsGenerateButtonInCluster(stage);
              const iconOnly =
                showMaterializeCta ||
                (stage.formatKind === 'Swiss' &&
                  swissGenerateInCluster &&
                  showDematerializeCta);
              const button =
                iconOnly && !dematerializeMutation.isPending ? (
                  <Button
                    variant="destructive"
                    size="sm"
                    iconOnly
                    className="structure-operational-strip__dematerialize-btn structure-operational-strip__dematerialize-btn--icon"
                    disabled={disabled}
                    aria-label={dematerializeTitle}
                    onClick={() => setDematerializeConfirmOpen(true)}
                    icon={<TrashIcon size="sm" aria-hidden="true" />}
                  />
                ) : iconOnly ? (
                  <Button
                    variant="destructive"
                    size="sm"
                    className="structure-operational-strip__dematerialize-btn structure-operational-strip__dematerialize-btn--icon"
                    disabled={disabled}
                    aria-label={dematerializeTitle}
                    onClick={() => setDematerializeConfirmOpen(true)}
                  >
                    <PendingLabel>{dematerializeTitle}</PendingLabel>
                  </Button>
                ) : (
                  <Button
                    variant="destructive"
                    size="sm"
                    className="structure-operational-strip__dematerialize-btn structure-operational-strip__dematerialize-btn--full"
                    disabled={disabled}
                    aria-label={dematerializeTitle}
                    onClick={() => setDematerializeConfirmOpen(true)}
                    icon={
                      dematerializeMutation.isPending ? undefined : (
                        <TrashIcon size="sm" aria-hidden="true" />
                      )
                    }
                  >
                    {dematerializeMutation.isPending ? (
                      <PendingLabel>{dematerializeTitle}</PendingLabel>
                    ) : (
                      dematerializeTitle
                    )}
                  </Button>
                );
              const tooltipContent =
                disabled && dematerializeDisabledTitle
                  ? dematerializeDisabledTitle
                  : iconOnly
                    ? dematerializeTitle
                    : dematerializeDisabledTitle;
              if (tooltipContent && (iconOnly || disabled)) {
                return (
                  <Tooltip content={tooltipContent}>
                    <span
                      className={
                        iconOnly
                          ? 'structure-operational-tile__action-wrap structure-operational-strip__dematerialize-icon-wrap'
                          : 'structure-operational-tile__action-wrap structure-operational-strip__dematerialize-full-wrap'
                      }
                    >
                      {button}
                    </span>
                  </Tooltip>
                );
              }
              return button;
            })()
          : null}
      </>
    ) : null;

  const cupProductionFoldable =
    showProduction &&
    productionGauge != null &&
    frozenPartial == null &&
    swissGuidanceOnly == null &&
    gaugeRatio != null &&
    cupMatchProductionShowsPerRoundBreakdown(stage);

  const productionGaugeBlock = cupProductionFoldable ? (
    <CupMatchProductionFoldableSection stage={stage} gauge={productionGauge} />
  ) : (
    productionGauge
  );

  const entryMaterializedMatchesStartAlert =
    shouldShowCupEntryMaterializedMatchesStartAlert(stage) ? (
      <div className="structure-operational-strip__message-stack">
        <StripOperationalMessage kind="danger">
          {t(
            'fiche.operational.production.entryMaterializedMatchesIncompleteBeforeStart',
          )}
        </StripOperationalMessage>
      </div>
    ) : null;

  const productionErrors =
    showProduction &&
    (materializeMutation.isError || dematerializeMutation.isError) ? (
      <>
        {materializeMutation.isError ? (
          <MutationError
            error={materializeMutation.error}
            structureStages={structureStages}
          />
        ) : null}
        {dematerializeMutation.isError ? (
          <MutationError
            error={dematerializeMutation.error}
            structureStages={structureStages}
          />
        ) : null}
      </>
    ) : null;

  let matchesContent: ReactNode;

  if (stage.status === 'Draft') {
    matchesContent = null;
  } else if (stage.status === 'Completed') {
    const progress = stage.lifecycle?.matchProgress;
    matchesContent =
      asideStripContent.showExploitationProgress && progress ? (
        <StructureMatchPhaseProgressGauge
          finished={progress.finished}
          total={progress.total}
          open={progress.open}
          cancelled={progress.cancelled}
          layout="finishedTotal"
          phaseStatus={stage.status}
        />
      ) : null;
  } else {
    const progress = resolveMatchExploitationProgress(stage);
    const swissGaugeBlockerCodes =
      stage.formatKind === 'Swiss' &&
      asideStripContent.showSwissNextRoundCluster &&
      stage.swissGenerateNextRound != null &&
      !stage.swissGenerateNextRound.ready
        ? swissGenerateDisplayedBlockers(stage)
        : [];
    const swissBlockersOnGauge = swissGaugeBlockerCodes.length > 0;
    const swissProgressCaption =
      stage.formatKind === 'Swiss' &&
      !swissServerBlockersDisplayedInMatchs(stage) &&
      !swissBlockersOnGauge
        ? resolveSwissMatchsGuidance(stage)
        : null;
    const swissGenerateInCluster = swissShowsGenerateButtonInCluster(stage);
    const swissReadyGenerateGuidance =
      swissReadyGenerateGuidanceBlockers(stage);
    const swissDualRow =
      stage.formatKind === 'Swiss' &&
      showDematerializeCta &&
      asideStripContent.showSwissNextRoundCluster &&
      swissGenerateInCluster;
    const swissNextRoundBlock =
      asideStripContent.showSwissNextRoundCluster && swissGenerateInCluster ? (
        <StructureSwissGenerateNextRoundBlock
          stage={stage}
          onOpenPreview={onOpenSwissPreview}
          dualRowEmbed={swissDualRow}
          disabledButtonDescribedBy={
            swissBlockersOnGauge ? swissGaugeLegendId : null
          }
        />
      ) : null;
    const swissReadyGenerateGuidanceBlock =
      swissReadyGenerateGuidance.length > 0 ? (
        <div className="structure-operational-strip__message-stack">
          {swissReadyGenerateGuidance.map((code) => (
            <StripOperationalMessage key={code} kind="info">
              {tEnums(`attentionSource.${code}`)}
            </StripOperationalMessage>
          ))}
        </div>
      ) : null;
    const exploitationGauge =
      asideStripContent.showExploitationProgress && progress ? (
        <StructureMatchPhaseProgressGauge
          finished={progress.finished}
          total={progress.total}
          open={progress.open}
          cancelled={progress.cancelled}
          layout="finishedTotal"
          phaseStatus={stage.status}
          swissProgressCaption={swissProgressCaption}
          exploitationEnumsLegend={
            swissBlockersOnGauge
              ? {
                  id: swissGaugeLegendId,
                  codes: swissGaugeBlockerCodes,
                }
              : undefined
          }
        />
      ) : null;

    matchesContent = (
      <>
        {productionGaugeBlock}
        {entryMaterializedMatchesStartAlert}
        {asideCompactProblemSlot}
        {productionErrors}
        {exploitationGauge}
        {swissReadyGenerateGuidanceBlock}
        {swissDualRow ? (
          <>
            <div className="structure-operational-strip__production-actions structure-operational-strip__production-actions--tile structure-operational-strip__production-actions--tile-dual">
              {swissNextRoundBlock}
              {productionLeadingActions}
            </div>
          </>
        ) : (
          <>
            {swissNextRoundBlock}
            {productionLeadingActions ? (
              <div
                className={
                  showMaterializeCta && showDematerializeCta
                    ? 'structure-operational-strip__production-actions structure-operational-strip__production-actions--tile structure-operational-strip__production-actions--tile-dual'
                    : 'structure-operational-strip__production-actions structure-operational-strip__production-actions--tile'
                }
              >
                {productionLeadingActions}
              </div>
            ) : null}
          </>
        )}
        {asidePrerequisiteSlot}
        {followUpMessage}
      </>
    );
  }

  return (
    <StripSection
      index={index}
      sectionId="operational-matchs"
      title={t('fiche.operational.cluster.matches')}
      titlePresentation="hidden"
    >
      {matchesContent}
    </StripSection>
  );
}
