import type { ReactNode } from 'react';
import { Tooltip } from '../../design-system/components/Tooltip';
import { PlacedIcon } from '../icons/contentIcons';

/**
 * « Déjà placée » — pin icon + tooltip only (no Status chip).
 * Team name styling lives on the confrontation row.
 */
export function AlreadyPlacedStatus({ label }: { label: ReactNode }) {
  const ariaLabel = typeof label === 'string' ? label : undefined;
  return (
    <Tooltip content={label}>
      <span className="ds-placed-hint" role="img" aria-label={ariaLabel}>
        <PlacedIcon size="sm" />
      </span>
    </Tooltip>
  );
}
