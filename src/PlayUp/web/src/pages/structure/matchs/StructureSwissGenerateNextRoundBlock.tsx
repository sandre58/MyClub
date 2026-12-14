import { useId, useRef, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';

import type { StructureStageHubSummary } from '../../../types';
import { CreateMatchesIcon } from '../../../design-system/icons/contentIcons';
import { StripOperationalMessage } from '../fiche/structureOperationalStripUi';
import { swissGenerateNextRoundBlockerLabel } from './swissGenerateNextRoundBlockerLabel';
import { swissGenerateDisplayedBlockers } from './swissGenerateNextRoundStructure';

export function StructureSwissGenerateBlockerMessages({
  stage,
  omitBlockerCodes = [],
  messageStackId,
}: {
  stage: StructureStageHubSummary;
  omitBlockerCodes?: readonly string[];
  messageStackId?: string;
}) {
  const { t: tEnums } = useTranslation('enums');
  const blockers = swissGenerateDisplayedBlockers(stage, omitBlockerCodes);
  if (blockers.length === 0) {
    return null;
  }
  return (
    <div
      {...(messageStackId ? { id: messageStackId } : {})}
      className="structure-operational-strip__message-stack"
    >
      {blockers.map((code) => (
        <StripOperationalMessage key={code} kind="attention">
          {swissGenerateNextRoundBlockerLabel(tEnums, code)}
        </StripOperationalMessage>
      ))}
    </div>
  );
}

export function StructureSwissGenerateNextRoundBlock({
  stage,
  onOpenPreview,
  dualRowEmbed = false,
  omitBlockerCodes = [],
  disabledButtonDescribedBy = null,
}: {
  stage: StructureStageHubSummary;
  onOpenPreview: (returnFocusRef: RefObject<HTMLElement | null>) => void;
  /** When true, ready state renders only the button wrap (parent supplies tile-dual). */
  dualRowEmbed?: boolean;
  omitBlockerCodes?: readonly string[];
  /** When set, disabled generate button references this id instead of the message stack. */
  disabledButtonDescribedBy?: string | null;
}) {
  const { t: tActions } = useTranslation('actions');
  const { t: tEnums } = useTranslation('enums');
  const buttonRef = useRef<HTMLButtonElement>(null);
  const messageStackId = useId();
  const readiness = stage.swissGenerateNextRound;
  if (readiness == null) {
    return null;
  }

  const blockers = swissGenerateDisplayedBlockers(stage, omitBlockerCodes);
  const roundsComplete = readiness.blockerCodes.includes('SwissRoundsComplete');

  const generateLabel = tActions('GenerateNextRound', {
    roundIndex: readiness.nextRoundIndex,
    plannedRounds: readiness.plannedRoundCount,
  });

  const readyButton = (
    <span className="structure-operational-tile__action-wrap structure-operational-strip__materialize-action-wrap">
      <button
        ref={buttonRef}
        type="button"
        className="ds-btn ds-btn--primary ds-btn--sm"
        onClick={() => onOpenPreview(buttonRef)}
      >
        <CreateMatchesIcon size="sm" aria-hidden="true" />
        {generateLabel}
      </button>
    </span>
  );

  if (readiness.ready) {
    if (dualRowEmbed) {
      return readyButton;
    }
    return (
      <div
        className="structure-operational-strip__production-actions structure-operational-strip__production-actions--tile"
        data-testid="structure-swiss-generate-next-round"
      >
        {readyButton}
      </div>
    );
  }

  const disabledDescribedBy = disabledButtonDescribedBy ?? messageStackId;

  const disabledButton = !roundsComplete ? (
    <span className="structure-operational-tile__action-wrap structure-operational-strip__materialize-action-wrap">
      <button
        type="button"
        className="ds-btn ds-btn--primary ds-btn--sm"
        disabled
        aria-describedby={
          disabledDescribedBy.length > 0 ? disabledDescribedBy : undefined
        }
      >
        <CreateMatchesIcon size="sm" aria-hidden="true" />
        {generateLabel}
      </button>
    </span>
  ) : null;

  const blockerMessages =
    blockers.length > 0 ? (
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
    ) : null;

  if (dualRowEmbed) {
    if (readiness.ready) {
      return readyButton;
    }
    return disabledButton;
  }

  return (
    <div
      className="structure-swiss-generate-block"
      data-testid="structure-swiss-generate-next-round"
    >
      {!roundsComplete ? (
        <div className="structure-operational-strip__production-actions structure-operational-strip__production-actions--tile">
          {disabledButton}
        </div>
      ) : null}
      {blockerMessages}
    </div>
  );
}
