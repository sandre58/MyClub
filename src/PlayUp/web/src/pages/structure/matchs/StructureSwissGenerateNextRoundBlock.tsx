import { useRef, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';

import type { StructureStageHubSummary } from '../../../types';
import { NextActionIcon } from '../../../design-system/icons/contentIcons';
import { StripOperationalMessage } from '../fiche/structureOperationalStripUi';
import { formatSwissRoundsProgress } from './swissRoundCounts';
import { swissGenerateNextRoundBlockerLabel } from './swissGenerateNextRoundBlockerLabel';

export function StructureSwissGenerateNextRoundBlock({
  stage,
  onOpenPreview,
}: {
  stage: StructureStageHubSummary;
  onOpenPreview: (returnFocusRef: RefObject<HTMLElement | null>) => void;
}) {
  const { t } = useTranslation('structure');
  const { t: tActions } = useTranslation('actions');
  const { t: tEnums } = useTranslation('enums');
  const buttonRef = useRef<HTMLButtonElement>(null);
  const readiness = stage.swissGenerateNextRound;
  if (readiness == null) {
    return null;
  }

  const progressLabel = formatSwissRoundsProgress(
    t,
    readiness.generatedRoundCount,
    readiness.plannedRoundCount,
  );
  const blockers = readiness.blockerCodes.filter(
    (code) => code.trim().length > 0,
  );

  return (
    <div
      className="structure-swiss-generate-block"
      data-testid="structure-swiss-generate-next-round"
    >
      <p className="structure-swiss-generate-block__progress">
        {progressLabel}
      </p>
      {readiness.ready ? (
        <div className="structure-operational-tile__action-wrap">
          <button
            ref={buttonRef}
            type="button"
            className="ds-btn ds-btn--primary ds-btn--sm"
            onClick={() => onOpenPreview(buttonRef)}
          >
            <NextActionIcon size="sm" aria-hidden="true" />
            {tActions('GenerateNextRound', {
              roundIndex: readiness.nextRoundIndex,
              plannedRounds: readiness.plannedRoundCount,
            })}
          </button>
        </div>
      ) : (
        <div className="structure-operational-strip__message-stack">
          {blockers.map((code) => (
            <StripOperationalMessage key={code} kind="attention">
              {swissGenerateNextRoundBlockerLabel(tEnums, code)}
            </StripOperationalMessage>
          ))}
        </div>
      )}
    </div>
  );
}
