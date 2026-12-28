import type { ReactElement, ReactNode } from 'react';
import { useCallback } from 'react';
import { useTranslation } from 'react-i18next';
import { MatchRow } from '../../../playup-ui/components/MatchRow';
import {
  formatSwissPreviewRankLabel,
  formatSwissPreviewStandingLabel,
} from '../../../model/structure/matchs/swissPreviewStandingLabel';
import { AlreadyPlacedStatus } from '../../../playup-ui/components/AlreadyPlacedStatus';
import { TeamCrest } from '../../../playup-ui/TeamCrest';
import type {
  SlotConfrontationRow,
  SlotConfrontationSide,
} from '../../../model/structure/draw/drawUi';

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

function showsSwissStandingMarks(rowVariant: 'draw' | 'teamsOnly' | 'teamsVs') {
  return rowVariant === 'teamsOnly' || rowVariant === 'teamsVs';
}

function sideMark(
  side: SlotConfrontationSide,
  rowVariant: 'draw' | 'teamsOnly' | 'teamsVs',
  formatStanding: (rank: number, points: number) => string,
  formatRank: (rank: number) => string,
): ReactNode {
  if (side.alreadyPlacedLabel) {
    return <AlreadyPlacedStatus label={side.alreadyPlacedLabel} />;
  }
  if (showsSwissStandingMarks(rowVariant) && side.standing) {
    const label =
      rowVariant === 'teamsVs'
        ? formatRank(side.standing.rank)
        : formatStanding(side.standing.rank, side.standing.points);
    return (
      <span className="ds-meta structure-swiss-preview-standing-mark">
        {label}
      </span>
    );
  }
  return null;
}

function rowAria(
  row: SlotConfrontationRow,
  rowVariant: 'draw' | 'teamsOnly' | 'teamsVs',
): string {
  const teamsStyle = rowVariant === 'teamsOnly' || rowVariant === 'teamsVs';
  if (teamsStyle && !row.sideA.cellState && !row.sideB.cellState) {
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
  formatRank,
  vsLabel,
}: {
  row: SlotConfrontationRow;
  rowVariant: 'draw' | 'teamsOnly' | 'teamsVs';
  formatStanding: (rank: number, points: number) => string;
  formatRank: (rank: number) => string;
  vsLabel: string;
}): ReactElement {
  const teamsOnly = rowVariant === 'teamsOnly';
  const teamsVs = rowVariant === 'teamsVs';
  const aside =
    teamsOnly || teamsVs
      ? undefined
      : `${row.sideA.slotKey} vs ${row.sideB.slotKey}`;
  const matchVariant = teamsVs
    ? 'teamsVs'
    : teamsOnly
      ? 'teamsOnly'
      : 'default';
  return (
    <li aria-label={rowAria(row, rowVariant)}>
      <MatchRow
        home={{
          name: sideName(row.sideA),
          mark: sideMark(row.sideA, rowVariant, formatStanding, formatRank),
          crest: crestFor(row.sideA),
        }}
        away={{
          name: sideName(row.sideB),
          mark: sideMark(row.sideB, rowVariant, formatStanding, formatRank),
          crest: crestFor(row.sideB),
        }}
        score={teamsVs ? vsLabel : row.key}
        scoreMuted={!teamsVs}
        aside={aside}
        density="compact"
        variant={matchVariant}
      />
    </li>
  );
}

function UnpairedMatchRow({
  side,
  formatStanding,
  formatRank,
}: {
  side: SlotConfrontationSide;
  formatStanding: (rank: number, points: number) => string;
  formatRank: (rank: number) => string;
}): ReactElement {
  return (
    <li aria-label={unpairedAria(side)}>
      <MatchRow
        home={{
          name: sideName(side),
          mark: sideMark(side, 'draw', formatStanding, formatRank),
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
  /** `draw` shows bracket slot keys; `teamsOnly` hides middle cell; `teamsVs` aligns teams with vs. */
  rowVariant?: 'draw' | 'teamsOnly' | 'teamsVs';
}): ReactElement {
  const { t } = useTranslation('structure');
  const { t: tDraw } = useTranslation('draw');
  const formatStanding = useCallback(
    (rank: number, points: number) =>
      formatSwissPreviewStandingLabel(t, rank, points),
    [t],
  );
  const formatRank = useCallback(
    (rank: number) => formatSwissPreviewRankLabel(t, rank),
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
              formatRank={formatRank}
              vsLabel={tDraw('vs')}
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
              formatRank={formatRank}
            />
          ))}
        </ul>
      ) : null}
    </div>
  );
}
