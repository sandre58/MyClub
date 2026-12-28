import { useTranslation } from 'react-i18next';

import { RatioMessageGauge } from '@myclub/design-system';
import type { StructureDiagnosticPresentationContext } from '../../../model/structure/issues/structureDiagnosticPresentationPolicy';
import {
  drawPoolToneToRatioGaugeTone,
  operationalStripPoolTone,
  resolvePlacementPoolTone,
} from '../../../model/structure/fiche/structureOperationalCopy';
import {
  isCompletedStageStatus,
  isDraftLikeStageStatus,
  isSuspendedStageStatus,
} from '../../../model/structure/fiche/structureOperationalMeterPresentation';
import { resolveCompositionPopulationMeterCopy } from '../../../model/structure/fiche/structureOperationalStripMessages';

/** Phase entries vs Places N — composition band (under Qualifiés / Équipes). */
export function CompositionPopulationGauge({
  current,
  capacity,
  className,
  presentationContext,
  structureIssues,
}: {
  current: number;
  capacity: number;
  className?: string;
  presentationContext?: StructureDiagnosticPresentationContext;
  /** Host verdict codes; see resolveCompositionPopulationMeterCopy. */
  structureIssues?: readonly string[];
}) {
  const { t } = useTranslation('structure');
  const meter = resolveCompositionPopulationMeterCopy({
    t,
    current,
    capacity,
    presentationContext,
    structureIssues,
  });
  const ratioTone = resolvePlacementPoolTone(current, capacity);
  const stageStatus = presentationContext?.stageStatus;
  const softenIncompleteChrome =
    meter.kind !== 'danger' &&
    (isDraftLikeStageStatus(stageStatus) ||
      isSuspendedStageStatus(stageStatus) ||
      isCompletedStageStatus(stageStatus));
  const ratioToneForPool = softenIncompleteChrome
    ? meter.kind === 'attention'
      ? 'attention'
      : 'neutral'
    : ratioTone;
  const poolTone = operationalStripPoolTone(meter.kind, ratioToneForPool);

  const rootClass = ['structure-phase-composition__population-gauge', className]
    .filter(Boolean)
    .join(' ');

  return (
    <div className={rootClass}>
      <RatioMessageGauge
        size="compact"
        current={current}
        capacity={capacity}
        ratioCaption={t('composition.gauge.entriesPlacesCaption')}
        message={meter.text}
        messageKind={meter.kind}
        ratioTone={drawPoolToneToRatioGaugeTone(poolTone)}
        ariaLabel={t('composition.gauge.populationAria', {
          current,
          capacity,
        })}
      />
    </div>
  );
}
