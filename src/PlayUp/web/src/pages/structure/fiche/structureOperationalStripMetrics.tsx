import type { ReactNode } from 'react';
import { LoadingState, PendingLabel } from '../../../ui';
import type { DrawCtaPoolTone } from '../../../model/structure/draw/structureDrawCtaPool';
import {
  StripOperationalMessage,
  type StripOperationalMessageKind,
} from '../shared/structureOperationalStripUi';

export const primaryBtn = 'ds-btn ds-btn--primary ds-btn--sm';
export const secondaryBtn = 'ds-btn ds-btn--secondary ds-btn--sm';

export function RatioAside({
  current,
  capacity,
  label,
  poolTone,
  loading,
  as: Root = 'div',
}: {
  current: number | null;
  capacity: number | null;
  label: string;
  poolTone: DrawCtaPoolTone;
  loading?: boolean;
  as?: 'div' | 'span';
}) {
  if (loading) {
    return (
      <Root className="structure-operational-strip__aside">
        <PendingLabel>{label}</PendingLabel>
      </Root>
    );
  }

  const unknown = capacity == null || capacity <= 0 || current == null;

  return (
    <Root
      className="structure-operational-strip__aside"
      data-pool-tone={poolTone}
    >
      {unknown ? (
        <span className="structure-operational-strip__ratio structure-operational-strip__ratio--unknown">
          —
        </span>
      ) : (
        <span className="structure-operational-strip__ratio">
          <span className="structure-operational-strip__ratio-filled">
            {current}
          </span>
          <span className="structure-operational-strip__ratio-sep">/</span>
          <span className="structure-operational-strip__ratio-cap">
            {capacity}
          </span>
        </span>
      )}
      <span className="structure-operational-strip__ratio-label">{label}</span>
    </Root>
  );
}

export function MetricRow({
  aside,
  meter,
  as: Root = 'div',
}: {
  aside: ReactNode;
  meter: ReactNode;
  as?: 'div' | 'span';
}) {
  return (
    <Root className="structure-operational-strip__metric-row">
      {aside}
      <Root className="structure-operational-strip__metric-main">{meter}</Root>
    </Root>
  );
}

export function MetricGaugeBlock({
  message,
  messageKind = 'info',
  gauge,
  footer,
  phrasingRoot = 'div',
}: {
  message: ReactNode;
  messageKind?: StripOperationalMessageKind;
  gauge?: ReactNode;
  footer?: ReactNode;
  phrasingRoot?: 'div' | 'span';
}) {
  const messageNode =
    typeof message === 'string' ? (
      <StripOperationalMessage kind={messageKind} as={phrasingRoot}>
        {message}
      </StripOperationalMessage>
    ) : (
      message
    );

  return (
    <>
      {messageNode}
      {gauge}
      {footer}
    </>
  );
}

export function SectionUpdatingBody({
  updating,
  label,
  children,
}: {
  updating: boolean;
  label: string;
  children: ReactNode;
}) {
  if (updating) {
    return (
      <div className="structure-operational-strip__section-sync">
        <LoadingState size="region" label={label} />
      </div>
    );
  }
  return children;
}
