import { useTranslation } from 'react-i18next';

import { RatioMessageGauge } from '@myclub/design-system';
import type { CompositionTileMode } from '../../../model/structure/composition/compositionTilePresentation';
import type { RatioMessageGaugeRatioTone } from '@myclub/design-system';

export function CompositionInboundResolvedGauge({
  resolved,
  total,
  announced,
  mode,
  className,
}: {
  resolved: number;
  total: number;
  /** Known teams that are not applied yet. */
  announced?: { toApply: number; blocked: number };
  mode: CompositionTileMode;
  className?: string;
}) {
  const { t } = useTranslation('structure');
  const unresolved = Math.max(0, total - resolved);
  const toApply = announced?.toApply ?? 0;
  const blocked = announced?.blocked ?? 0;
  const pending = toApply + blocked > 0;
  const complete = unresolved === 0 && !pending;

  const message = complete
    ? t('composition.gauge.inboundAllResolved')
    : toApply > 0
      ? t('composition.gauge.inboundToApply', { count: toApply })
      : blocked > 0
        ? t('composition.qualifiers.issue.teams', { count: blocked })
        : t('composition.gauge.inboundUnresolved', { count: unresolved });

  const messageKind = complete
    ? 'success'
    : mode === 'historical'
      ? 'info'
      : 'info';
  const ratioTone: RatioMessageGaugeRatioTone = complete ? 'complete' : 'brand';

  const rootClass = ['structure-phase-composition__population-gauge', className]
    .filter(Boolean)
    .join(' ');

  return (
    <div className={rootClass}>
      <RatioMessageGauge
        size="compact"
        current={resolved}
        capacity={total}
        ratioCaption={t(
          pending
            ? 'composition.gauge.knownQualifiedCaption'
            : 'composition.gauge.resolvedQualifiedCaption',
        )}
        message={message}
        messageKind={messageKind}
        ratioTone={ratioTone}
        ariaLabel={t(
          pending
            ? 'composition.gauge.inboundKnownAria'
            : 'composition.gauge.inboundResolvedAria',
          {
            resolved,
            total,
          },
        )}
      />
    </div>
  );
}
