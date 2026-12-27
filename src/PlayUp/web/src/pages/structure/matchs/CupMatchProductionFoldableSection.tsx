import { useId, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';

import { ChevronDownIcon } from '../../../playup-ui/icons/shellIcons';
import type { StructureStageHubSummary } from '../../../types';
import { CupMatchProductionRoundLines } from './CupMatchProductionRoundLines';
import { cupMatchProductionShowsPerRoundBreakdown } from '../../../model/structure/matchs/cupMatchProductionPresentation';

export function CupMatchProductionFoldableSection({
  stage,
  gauge,
}: {
  stage: StructureStageHubSummary;
  gauge: ReactNode;
}) {
  const { t } = useTranslation('structure');
  const panelId = useId();
  const [open, setOpen] = useState(false);
  const foldable = cupMatchProductionShowsPerRoundBreakdown(stage);

  if (!foldable) {
    return gauge;
  }

  return (
    <div
      className="structure-phase-match-tile__cup-production-fold"
      data-testid="cup-match-production-foldable"
    >
      <button
        type="button"
        className="structure-phase-match-tile__cup-production-header"
        aria-expanded={open}
        aria-controls={panelId}
        aria-label={t('fiche.operational.production.cupProductionHeaderAria')}
        onClick={() => setOpen((value) => !value)}
      >
        <span className="structure-phase-match-tile__cup-production-header-gauge">
          {gauge}
        </span>
        <span
          className={[
            'structure-phase-match-tile__cup-production-chevron',
            open
              ? 'structure-phase-match-tile__cup-production-chevron--open'
              : null,
          ]
            .filter(Boolean)
            .join(' ')}
          aria-hidden="true"
        >
          <ChevronDownIcon size="sm" />
        </span>
      </button>
      <div
        id={panelId}
        className="structure-phase-match-tile__cup-production-panel"
        data-testid="cup-match-production-round-panel"
        hidden={!open}
      >
        {open ? <CupMatchProductionRoundLines stage={stage} /> : null}
      </div>
    </div>
  );
}
