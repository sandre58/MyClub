import type { ReactElement, ReactNode } from 'react';
import { useCallback } from 'react';
import { useTranslation } from 'react-i18next';
import { MatchRow } from '../../../design-system/components/MatchRow';
import { formatSwissPreviewStandingLabel } from '../matchs/swissPreviewStandingLabel';
import { AlreadyPlacedStatus } from '../../../design-system/components/Status';
import { TeamCrest } from '../../../design-system/TeamCrest';
import type { SlotConfrontationRow, SlotConfrontationSide } from './drawUi';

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

function sideName(side: SlotConfrontationSide): ReactNode {
  if (side.muted) {
    return <span className="ds-meta">{side.displayName}</span>;
  }
  if (side.alreadyPlacedLabel) {
    return (
      <span className="structure-draw-slot__name structure-draw-slot__name--placed">
        {side.displayName}
      </span>
    );
  }
  return side.displayName;
}

function sideMark(
  side: SlotConfrontationSide,
  teamsOnly: boolean,
  formatStanding: (rank: number, points: number) => string,
): ReactNode {
  if (side.alreadyPlacedLabel) {
    return <AlreadyPlacedStatus label={side.alreadyPlacedLabel} />;
  }
  if (teamsOnly && side.standing) {
    return (
      <span className="ds-meta structure-swiss-preview-standing-mark">
        {formatStanding(side.standing.rank, side.standing.points)}
      </span>
    );
  }
  return null;
}

function rowAria(row: SlotConfrontationRow, teamsOnly: boolean): string {
  if (teamsOnly && !row.sideA.cellState && !row.sideB.cellState) {
    const home = row.sideA.ariaLabel ?? row.sideA.displayName;
    const away = row.sideB.ariaLabel ?? row.sideB.displayName;
    return `${home} vs ${away}`;
  }
  if (row.sideA.cellState || row.sideB.cellState) {
    const home = row.sideA.ariaLabel ?? row.sideA.displayName;
    const away = row.sideB.ariaLabel ?? row.sideB.displayName;
    return `${row.key} · ${home} vs ${away}`;
  }
  return `${row.key} · ${row.sideA.slotKey} vs ${row.sideB.slotKey}`;
}

function unpairedAria(side: SlotConfrontationSide): string {
  if (side.cellState) {
    return side.ariaLabel ?? side.displayName;
  }
  return `${side.displayName} · ${side.slotKey}`;
}

function ConfrontationMatchRow({
  row,
  rowVariant,
  formatStanding,
}: {
  row: SlotConfrontationRow;
  rowVariant: 'draw' | 'teamsOnly';
  formatStanding: (rank: number, points: number) => string;
}): ReactElement {
  const teamsOnly = rowVariant === 'teamsOnly';
  const aside = teamsOnly
    ? undefined
    : `${row.sideA.slotKey} vs ${row.sideB.slotKey}`;
  return (
    <li aria-label={rowAria(row, teamsOnly)}>
      <MatchRow
        home={{
          name: sideName(row.sideA),
          mark: sideMark(row.sideA, teamsOnly, formatStanding),
          crest: crestFor(row.sideA),
        }}
        away={{
          name: sideName(row.sideB),
          mark: sideMark(row.sideB, teamsOnly, formatStanding),
          crest: crestFor(row.sideB),
        }}
        score={row.key}
        scoreMuted
        aside={aside}
        density="compact"
        variant={teamsOnly ? 'teamsOnly' : 'default'}
      />
    </li>
  );
}

function UnpairedMatchRow({
  side,
  formatStanding,
}: {
  side: SlotConfrontationSide;
  formatStanding: (rank: number, points: number) => string;
}): ReactElement {
  return (
    <li aria-label={unpairedAria(side)}>
      <MatchRow
        home={{
          name: sideName(side),
          mark: sideMark(side, false, formatStanding),
          crest: crestFor(side),
        }}
        away={{ name: '', crest: <span aria-hidden="true" /> }}
        score={side.slotKey}
        scoreMuted
        aside={<span aria-hidden="true" />}
        density="compact"
      />
    </li>
  );
}

/** Cup draw product: one MatchRow per bracket pair, aside `S1 vs S2`. */
export function DrawSlotConfrontationGrid({
  rows,
  unpaired = [],
  ariaLabel,
  unpairedLabel,
  rowVariant = 'draw',
}: {
  rows: readonly SlotConfrontationRow[];
  unpaired?: readonly SlotConfrontationSide[];
  ariaLabel?: string;
  unpairedLabel?: string;
  /** `draw` shows bracket slot keys and pair index; `teamsOnly` hides them (Swiss preview). */
  rowVariant?: 'draw' | 'teamsOnly';
}): ReactElement {
  const { t } = useTranslation('structure');
  const formatStanding = useCallback(
    (rank: number, points: number) =>
      formatSwissPreviewStandingLabel(t, rank, points),
    [t],
  );

  return (
    <div className="draw-slot-results">
      {rows.length > 0 ? (
        <ul
          className="draw-slot-rows"
          {...(ariaLabel ? { 'aria-label': ariaLabel } : {})}
        >
          {rows.map((row) => (
            <ConfrontationMatchRow
              key={row.key}
              row={row}
              rowVariant={rowVariant}
              formatStanding={formatStanding}
            />
          ))}
        </ul>
      ) : null}
      {unpaired.length > 0 ? (
        <ul
          className="draw-slot-rows draw-slot-rows__unpaired"
          {...((unpairedLabel ?? ariaLabel)
            ? { 'aria-label': unpairedLabel ?? ariaLabel }
            : {})}
        >
          {unpaired.map((side) => (
            <UnpairedMatchRow
              key={side.slotKey}
              side={side}
              formatStanding={formatStanding}
            />
          ))}
        </ul>
      ) : null}
    </div>
  );
}
