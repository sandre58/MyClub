import { useTranslation } from 'react-i18next';
import { DropDownButton } from '@myclub/design-system';
import { RatioMessageGauge } from '@myclub/design-system';
import { PersonIcon } from '../../../playup-ui/icons/contentIcons';
import type { StructurePlacementOperationalSectionProps } from '../../../model/structure/fiche/structurePlacementOperationalProps';
import {
  drawPoolToneToRatioGaugeTone,
  operationalStripPoolTone,
  resolvePlaceOccupancyTone,
} from '../../../model/structure/fiche/structureOperationalCopy';
import {
  isCompletedStageStatus,
  isDraftLikeStageStatus,
  isSuspendedStageStatus,
} from '../../../model/structure/fiche/structureOperationalMeterPresentation';
import { resolvePlaceOccupancyMeterCopy } from '../../../model/structure/fiche/structureOperationalStripMessages';
import { StripSection } from './structureOperationalStripSection';
import {
  SectionUpdatingBody,
  secondaryBtn,
} from './structureOperationalStripMetrics';

export function StructureStripPlacesColumn(
  props: StructurePlacementOperationalSectionProps & {
    index: number;
    structureHubBackgroundRefresh?: boolean;
  },
) {
  const { t } = useTranslation('structure');
  const capacity = props.placesN;
  const unknownCapacity = capacity == null || capacity <= 0;
  const drawRulesEngaged = props.showDrawCta;
  const drawLaunchable = props.drawLaunchable ?? false;
  const drawLaunchSignal =
    drawRulesEngaged &&
    props.occupiedPlacesCount === 0 &&
    (drawLaunchable || props.drawExecutionBadge === 'ToLaunch');
  const occupancyTone =
    !unknownCapacity && capacity != null && props.occupiedPlacesCount != null
      ? resolvePlaceOccupancyTone(props.occupiedPlacesCount, capacity, {
          drawRulesEngaged,
          drawLaunchable,
          drawLaunchSignal,
        })
      : 'neutral';

  const ratioLabel = t('fiche.operational.placement.ratioLabel', {
    count: props.occupiedPlacesCount ?? 0,
  });

  const placeMeter = resolvePlaceOccupancyMeterCopy({
    t,
    occupancyReady: props.occupancyReady,
    unknownCapacity,
    capacity,
    occupiedPlacesCount: props.occupiedPlacesCount,
    slotFeedMissingActive: props.slotFeedMissingActive ?? false,
    drawRulesEngaged,
    drawLaunchable,
    drawExecutionBadge: props.drawExecutionBadge,
    stageStatus: props.stageStatus,
    slotFeedPresentationContext: props.slotFeedPresentationContext,
  });

  const softenPlacePoolTone =
    !drawLaunchSignal &&
    placeMeter.kind !== 'danger' &&
    (isDraftLikeStageStatus(props.stageStatus) ||
      isSuspendedStageStatus(props.stageStatus) ||
      isCompletedStageStatus(props.stageStatus));
  const occupancyToneForPool = drawLaunchSignal
    ? 'brand'
    : softenPlacePoolTone
      ? operationalStripPoolTone(
          placeMeter.kind,
          placeMeter.kind === 'attention' ? 'attention' : 'neutral',
        )
      : operationalStripPoolTone(placeMeter.kind, occupancyTone);

  const placesPoolTone = drawLaunchSignal
    ? 'brand'
    : operationalStripPoolTone(placeMeter.kind, occupancyToneForPool);

  const placementRatioTone = drawLaunchSignal
    ? 'brand'
    : drawPoolToneToRatioGaugeTone(placesPoolTone);

  const placesInitialLoading = !props.occupancyReady;
  const placesUpdatingLabel = t(
    'fiche.operational.placement.stateMessage.loading',
  );
  const showOccupancyRatio =
    !unknownCapacity &&
    props.occupancyReady &&
    props.occupiedPlacesCount != null;

  return (
    <StripSection
      index={props.index}
      title={t('fiche.operational.cluster.places')}
      titlePresentation="hidden"
    >
      <SectionUpdatingBody
        updating={
          placesInitialLoading &&
          !(props.structureHubBackgroundRefresh && props.occupancyReady)
        }
        label={placesUpdatingLabel}
      >
        <>
          {props.placesDiagnostics ? (
            <div className="structure-operational-strip__message-stack">
              {props.placesDiagnostics}
            </div>
          ) : null}
          <RatioMessageGauge
            size="default"
            current={showOccupancyRatio ? props.occupiedPlacesCount : null}
            capacity={showOccupancyRatio ? capacity : null}
            ratioCaption={ratioLabel}
            message={placeMeter.text}
            messageKind={placeMeter.kind}
            ratioTone={placementRatioTone}
            ariaLabel={t('fiche.operational.placement.meterAria')}
            loading={placesInitialLoading && !unknownCapacity}
            loadingMessage={placesUpdatingLabel}
            className="structure-operational-strip__ratio-gauge"
          />
          {props.canManualPlace ? (
            <div className="structure-operational-strip__section-actions">
              {props.manualPlacementMenuItems &&
              props.onManualPlacementTargetSelect ? (
                <DropDownButton
                  size="sm"
                  variant="secondary"
                  label={t('fiche.manualPlacementCta')}
                  aria-label={t('fiche.manualPlacementCta')}
                  leadingIcon={<PersonIcon size="sm" />}
                  items={[...props.manualPlacementMenuItems]}
                  onSelect={props.onManualPlacementTargetSelect}
                  open={props.manualPlacementMenuOpen}
                  onOpenChange={props.onManualPlacementMenuOpenChange}
                  emptyLabel={t('fiche.manualPlacementMenuEmpty')}
                />
              ) : (
                <button
                  type="button"
                  className={secondaryBtn}
                  onClick={props.onManualPlace}
                >
                  <PersonIcon size="sm" />
                  {t('fiche.manualPlacementCta')}
                </button>
              )}
            </div>
          ) : null}
        </>
      </SectionUpdatingBody>
    </StripSection>
  );
}
