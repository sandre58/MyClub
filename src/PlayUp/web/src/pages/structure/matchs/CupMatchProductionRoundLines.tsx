import { useTranslation } from 'react-i18next';

import { RatioMessageGauge } from '../../../design-system/components/RatioMessageGauge';
import type { StructureStageHubSummary } from '../../../types';
import { resolveDrawCtaPoolTone } from '../draw/structureDrawCtaPool';
import {
  drawPoolToneToRatioGaugeTone,
  operationalStripPoolTone,
} from '../fiche/structureOperationalCopy';
import {
  cupMatchProductionRoundRows,
  cupMatchProductionShowsPerRoundBreakdown,
} from './cupMatchProductionPresentation';

export function CupMatchProductionRoundLines({
  stage,
}: {
  stage: StructureStageHubSummary;
}) {
  const { t } = useTranslation('structure');

  if (!cupMatchProductionShowsPerRoundBreakdown(stage)) {
    return null;
  }

  const rows = cupMatchProductionRoundRows(stage);
  if (rows.length === 0) {
    return null;
  }

  return (
    <ul
      className="structure-phase-match-tile__cup-round-lines"
      aria-label={t('fiche.operational.production.cupRoundLinesAria')}
    >
      {rows.map((round) => {
        const capacity = round.matchSlotCapacity ?? 0;
        const filled = round.materializedMatchSlotCount ?? 0;
        const complete = capacity > 0 && filled >= capacity;
        const poolTone = operationalStripPoolTone(
          complete ? 'success' : 'info',
          complete ? 'complete' : resolveDrawCtaPoolTone(filled, capacity),
        );
        const roundName =
          round.name?.trim() ||
          t('fiche.operational.production.cupRoundFallbackName', {
            roundNumber: round.cupTreeRoundNumber,
          });
        return (
          <li
            key={round.roundId}
            className="structure-phase-match-tile__cup-round-line"
          >
            <RatioMessageGauge
              size="compact"
              current={filled}
              capacity={capacity}
              ratioCaption={t(
                'fiche.operational.production.cupRoundCreatedCaption',
              )}
              message={roundName}
              messageKind={complete ? 'success' : 'info'}
              ratioTone={drawPoolToneToRatioGaugeTone(poolTone)}
              ariaLabel={t('fiche.operational.production.cupRoundLineAria', {
                round: roundName,
              })}
              className="structure-phase-match-tile__cup-round-gauge"
            />
          </li>
        );
      })}
    </ul>
  );
}
