import type { HTMLAttributes, ReactNode } from 'react';
import {
  Chip as DsChip,
  type ChipTone as DsChipTone,
} from '@myclub/design-system';

export type OutcomeChipTone = 'win' | 'draw' | 'loss';

export type PlayUpChipTone = DsChipTone | OutcomeChipTone;

export type StatChipTone = OutcomeChipTone;

const OUTCOME_CHIP_TONES = new Set<string>(['win', 'draw', 'loss']);

type ChipProps = {
  tone?: PlayUpChipTone;
  children: ReactNode;
  className?: string;
} & Omit<HTMLAttributes<HTMLSpanElement>, 'children' | 'title' | 'className'>;

/** Fact chip with Play'Up outcome tones (win / draw / loss) on top of the core Chip. */
export function Chip({
  tone = 'neutral',
  children,
  className,
  ...rest
}: ChipProps) {
  if (OUTCOME_CHIP_TONES.has(tone)) {
    const classes = ['ds-chip', `ds-chip--${tone}`, className]
      .filter(Boolean)
      .join(' ');
    return (
      <span className={classes} {...rest}>
        {children}
      </span>
    );
  }
  return (
    <DsChip tone={tone as DsChipTone} className={className} {...rest}>
      {children}
    </DsChip>
  );
}

/** Regulation points chip — value + caption in a panel tile (Overview, Classements). */
export function StatChipPanel({
  tone,
  value,
  label,
  className,
}: {
  tone: StatChipTone;
  value: ReactNode;
  label: ReactNode;
  className?: string;
}) {
  const classes = ['ds-chip-panel', `ds-chip-panel--${tone}`, className]
    .filter(Boolean)
    .join(' ');
  return (
    <li className={classes}>
      <span className="ds-chip-panel__value">{value}</span>
      <span className="ds-chip-panel__label">{label}</span>
    </li>
  );
}
