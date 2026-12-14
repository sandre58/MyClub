import type { TFunction } from 'i18next';
import type { ReactElement, ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { MatchRow } from '../../../design-system/components/MatchRow';
import { TeamCrest } from '../../../design-system/TeamCrest';
import type { SlotConfrontationRow, SlotConfrontationSide } from './drawUi';
import { formatSwissCaseLabel } from './swissDrawUi';

function crestFor(side: SlotConfrontationSide): ReactElement {
  if (!side.entryId) {
    return <span aria-hidden="true" />;
  }
  return (
    <TeamCrest
      name={side.displayName}
      logoMediaId={side.logoMediaId}
      primaryColor={side.primaryColor}
      size="sm"
    />
  );
}

function sideName(
  side: SlotConfrontationSide,
  t: TFunction<'draw'>,
  readOnly: boolean,
  onCaseSelect: ((caseKey: string) => void) | undefined,
): ReactNode {
  const label = formatSwissCaseLabel(t, side.slotKey);
  const content = side.muted ? (
    <span className="ds-meta">{side.displayName}</span>
  ) : (
    side.displayName
  );
  if (readOnly || !onCaseSelect) {
    return (
      <>
        <span className="ds-meta structure-swiss-draw-case-label">{label}</span>{' '}
        {content}
      </>
    );
  }
  return (
    <button
      type="button"
      className="structure-swiss-draw-case-trigger"
      onClick={() => onCaseSelect(side.slotKey)}
    >
      <span className="ds-meta structure-swiss-draw-case-label">{label}</span>{' '}
      {content}
    </button>
  );
}

/** Swiss round 1 grid — optional per-case click targets in draft manual flow. */
export function SwissDrawCaseGrid({
  rows,
  unpaired,
  readOnly,
  onCaseSelect,
  ariaLabel,
}: {
  rows: readonly SlotConfrontationRow[];
  unpaired: readonly SlotConfrontationSide[];
  readOnly: boolean;
  onCaseSelect?: (caseKey: string) => void;
  ariaLabel: string;
}): ReactElement {
  const { t: tDraw } = useTranslation('draw');

  return (
    <div className="draw-slot-results structure-swiss-draw-grid">
      {rows.length > 0 ? (
        <ul className="draw-slot-rows" aria-label={ariaLabel}>
          {rows.map((row) => (
            <li key={row.key} aria-label={row.key}>
              <MatchRow
                home={{
                  name: sideName(row.sideA, tDraw, readOnly, onCaseSelect),
                  crest: crestFor(row.sideA),
                }}
                away={{
                  name: sideName(row.sideB, tDraw, readOnly, onCaseSelect),
                  crest: crestFor(row.sideB),
                }}
                score={row.key}
                scoreMuted
                density="compact"
                variant="teamsOnly"
              />
            </li>
          ))}
        </ul>
      ) : null}
      {unpaired.length > 0 ? (
        <ul
          className="draw-slot-rows draw-slot-rows__unpaired"
          aria-label={ariaLabel}
        >
          {unpaired.map((side) => (
            <li
              key={side.slotKey}
              aria-label={side.ariaLabel ?? side.displayName}
            >
              <MatchRow
                home={{
                  name: sideName(side, tDraw, readOnly, onCaseSelect),
                  crest: crestFor(side),
                }}
                away={{ name: '', crest: <span aria-hidden="true" /> }}
                score={formatSwissCaseLabel(tDraw, side.slotKey)}
                scoreMuted
                density="compact"
              />
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
