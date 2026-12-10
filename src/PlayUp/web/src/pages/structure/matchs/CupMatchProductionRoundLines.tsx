import { useTranslation } from 'react-i18next';

import {
  CheckCircleIcon,
  InfoIcon,
} from '../../../design-system/icons/contentIcons';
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

function roundLineMessageKind(
  filled: number,
  capacity: number,
): 'success' | 'info' {
  if (capacity > 0 && filled >= capacity) {
    return 'success';
  }
  return 'info';
}

function roundLineMeterTone(
  filled: number,
  capacity: number,
  messageKind: 'success' | 'info',
): 'brand' | 'success' | 'attention' | 'error' | 'neutral' {
  if (capacity <= 0) {
    return filled > 0 ? 'attention' : 'neutral';
  }
  if (filled > capacity) {
    return 'attention';
  }
  switch (messageKind) {
    case 'success':
      return 'success';
    default:
      return 'brand';
  }
}

function roundLineFillRatio(current: number, capacity: number): number {
  if (capacity <= 0) {
    return current > 0 ? 1 : 0;
  }
  return Math.min(1, Math.max(0, current / capacity));
}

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
        const ratioTone = drawPoolToneToRatioGaugeTone(poolTone);
        const messageKind = roundLineMessageKind(filled, capacity);
        const trackTone = roundLineMeterTone(filled, capacity, messageKind);
        const roundName =
          round.name?.trim() ||
          t('fiche.operational.production.cupRoundFallbackName', {
            roundNumber: round.cupTreeRoundNumber,
          });
        const matchLineText = t(
          'fiche.operational.production.cupRoundLineMatches',
          {
            filled,
            capacity,
            count: capacity,
          },
        );
        const width = roundLineFillRatio(filled, capacity) * 100;
        return (
          <li
            key={round.roundId}
            className="structure-phase-match-tile__cup-round-line"
          >
            <span className="structure-phase-match-tile__cup-round-name ds-ratio-message-gauge__ratio-caption">
              {roundName}
            </span>
            <div
              className="structure-phase-match-tile__cup-round-main"
              role="status"
              aria-label={t('fiche.operational.production.cupRoundLineAria', {
                round: roundName,
              })}
            >
              <div
                className="structure-phase-match-tile__cup-round-line-message ds-ratio-message-gauge__message"
                data-kind={messageKind}
                data-pool-tone={ratioTone}
              >
                <span
                  className="ds-ratio-message-gauge__message-icon"
                  aria-hidden="true"
                >
                  {messageKind === 'success' ? (
                    <CheckCircleIcon size="sm" />
                  ) : (
                    <InfoIcon size="sm" />
                  )}
                </span>
                <span className="ds-ratio-message-gauge__message-text">
                  {matchLineText}
                </span>
              </div>
              <div
                className="ds-meter ds-ratio-message-gauge__meter"
                data-tone={trackTone}
                aria-hidden="true"
              >
                <span
                  className="ds-meter__fill"
                  style={{ width: `${width}%` }}
                />
              </div>
            </div>
          </li>
        );
      })}
    </ul>
  );
}
