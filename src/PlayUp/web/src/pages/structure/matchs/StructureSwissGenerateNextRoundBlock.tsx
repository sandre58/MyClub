import { useRef, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';

import { Button } from '@myclub/design-system';
import type { StructureStageHubSummary } from '../../../types';
import { CreateMatchesIcon } from '../../../playup-ui/icons/contentIcons';

export function StructureSwissGenerateNextRoundBlock({
  stage,
  onOpenPreview,
  dualRowEmbed = false,
  disabledButtonDescribedBy = null,
}: {
  stage: StructureStageHubSummary;
  onOpenPreview: (returnFocusRef: RefObject<HTMLButtonElement | null>) => void;
  /** When true, ready state renders only the button wrap (parent supplies tile-dual). */
  dualRowEmbed?: boolean;
  /** When set, disabled generate button references this id (gauge legend in Matchs tile). */
  disabledButtonDescribedBy?: string | null;
}) {
  const { t: tActions } = useTranslation('actions');
  const buttonRef = useRef<HTMLButtonElement>(null);
  const readiness = stage.swissGenerateNextRound;
  if (readiness == null) {
    return null;
  }

  const roundsComplete = readiness.blockerCodes.includes('SwissRoundsComplete');

  const generateLabel = tActions('GenerateNextRound', {
    roundIndex: readiness.nextRoundIndex,
    plannedRounds: readiness.plannedRoundCount,
  });

  const readyButton = (
    <span
      ref={(node) => {
        buttonRef.current =
          node?.querySelector<HTMLButtonElement>('button') ?? null;
      }}
      className="structure-operational-tile__action-wrap structure-operational-strip__materialize-action-wrap"
    >
      <Button
        variant="primary"
        size="sm"
        onClick={() => onOpenPreview(buttonRef)}
        icon={<CreateMatchesIcon size="sm" aria-hidden="true" />}
      >
        {generateLabel}
      </Button>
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

  if (roundsComplete) {
    return null;
  }

  const disabledButton = (
    <span className="structure-operational-tile__action-wrap structure-operational-strip__materialize-action-wrap">
      <Button
        variant="primary"
        size="sm"
        disabled
        aria-describedby={
          disabledButtonDescribedBy != null &&
          disabledButtonDescribedBy.length > 0
            ? disabledButtonDescribedBy
            : undefined
        }
        icon={<CreateMatchesIcon size="sm" aria-hidden="true" />}
      >
        {generateLabel}
      </Button>
    </span>
  );

  if (dualRowEmbed) {
    return disabledButton;
  }

  return (
    <div
      className="structure-operational-strip__production-actions structure-operational-strip__production-actions--tile"
      data-testid="structure-swiss-generate-next-round"
    >
      {disabledButton}
    </div>
  );
}
