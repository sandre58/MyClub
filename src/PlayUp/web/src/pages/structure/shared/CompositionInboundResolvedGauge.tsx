import { useTranslation } from 'react-i18next';

import { RatioMessageGauge } from '@myclub/design-system';
import type { CompositionTileMode } from '../../../model/structure/composition/compositionTilePresentation';
import type { RatioMessageGaugeRatioTone } from '@myclub/design-system';

export function CompositionInboundResolvedGauge({
  resolved,
  total,
  toApply = 0,
  mode,
  className,
}: {
  resolved: number;
  total: number;
  /** Known teams that are still to be applied. */
  toApply?: number;
  mode: CompositionTileMode;
  className?: string;
}) {
  const { t } = useTranslation('structure');
  const unresolved = Math.max(0, total - resolved);
  const complete = unresolved === 0 && toApply === 0;

  const message = complete
    ? t('composition.gauge.inboundAllResolved')
    : toApply > 0
      ? t('composition.gauge.inboundToApply', { count: toApply })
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
        ratioCaption={t('composition.gauge.resolvedQualifiedCaption')}
        message={message}
        messageKind={messageKind}
        ratioTone={ratioTone}
        ariaLabel={t('composition.gauge.inboundResolvedAria', {
          resolved,
          total,
        })}
      />
    </div>
  );
}
