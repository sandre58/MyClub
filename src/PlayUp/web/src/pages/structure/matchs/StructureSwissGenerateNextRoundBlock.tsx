import { useId, useRef, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';

import type { StructureStageHubSummary } from '../../../types';
import { CreateMatchesIcon } from '../../../design-system/icons/contentIcons';
import { StripOperationalMessage } from '../fiche/structureOperationalStripUi';
import { swissGenerateNextRoundBlockerLabel } from './swissGenerateNextRoundBlockerLabel';

export function StructureSwissGenerateNextRoundBlock({
  stage,
  onOpenPreview,
}: {
  stage: StructureStageHubSummary;
  onOpenPreview: (returnFocusRef: RefObject<HTMLElement | null>) => void;
}) {
  const { t: tActions } = useTranslation('actions');
  const { t: tEnums } = useTranslation('enums');
  const buttonRef = useRef<HTMLButtonElement>(null);
  const messageStackId = useId();
  const readiness = stage.swissGenerateNextRound;
  if (readiness == null) {
    return null;
  }

  const blockers = readiness.blockerCodes.filter(
    (code) => code.trim().length > 0,
  );
  const roundsComplete = blockers.includes('SwissRoundsComplete');

  if (readiness.ready) {
    return (
      <div
        className="structure-operational-strip__production-actions structure-operational-strip__production-actions--tile"
        data-testid="structure-swiss-generate-next-round"
      >
        <span className="structure-operational-tile__action-wrap structure-operational-strip__materialize-action-wrap">
          <button
            ref={buttonRef}
            type="button"
            className="ds-btn ds-btn--primary ds-btn--sm"
            onClick={() => onOpenPreview(buttonRef)}
          >
            <CreateMatchesIcon size="sm" aria-hidden="true" />
            {tActions('GenerateNextRound', {
              roundIndex: readiness.nextRoundIndex,
              plannedRounds: readiness.plannedRoundCount,
            })}
          </button>
        </span>
      </div>
    );
  }

  return (
    <div
      className="structure-swiss-generate-block"
      data-testid="structure-swiss-generate-next-round"
    >
      {!roundsComplete ? (
        <div className="structure-operational-strip__production-actions structure-operational-strip__production-actions--tile">
          <span className="structure-operational-tile__action-wrap structure-operational-strip__materialize-action-wrap">
            <button
              type="button"
              className="ds-btn ds-btn--primary ds-btn--sm"
              disabled
              aria-describedby={messageStackId}
            >
              <CreateMatchesIcon size="sm" aria-hidden="true" />
              {tActions('GenerateNextRound', {
                roundIndex: readiness.nextRoundIndex,
                plannedRounds: readiness.plannedRoundCount,
              })}
            </button>
          </span>
        </div>
      ) : null}
      <div
        id={messageStackId}
        className="structure-operational-strip__message-stack"
      >
        {blockers.map((code) => (
          <StripOperationalMessage key={code} kind="attention">
            {swissGenerateNextRoundBlockerLabel(tEnums, code)}
          </StripOperationalMessage>
        ))}
      </div>
    </div>
  );
}
