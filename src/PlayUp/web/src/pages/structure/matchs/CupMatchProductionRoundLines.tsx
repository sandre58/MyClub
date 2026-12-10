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
    <details
      className="structure-phase-match-tile__cup-round-details"
      data-testid="cup-match-production-round-details"
    >
      <summary className="structure-phase-match-tile__cup-round-details-summary">
        {t('fiche.operational.production.cupRoundDetailsSummary')}
      </summary>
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
              <span className="structure-phase-match-tile__cup-round-name">
                {roundName}
              </span>
              <RatioMessageGauge
                size="compact"
                current={filled}
                capacity={capacity}
                ratioCaption=""
                message={t('fiche.operational.production.cupRoundLineMatches', {
                  filled,
                  capacity,
                })}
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
    </details>
  );
}
