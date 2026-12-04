import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
/** PageHead readiness pill — short nominal status (no pause variants). */
export function structureReadinessHintTitle(args: {
  t: DynamicTranslate;
  severity: 'error' | 'warning';
}): string {
  return args.severity === 'error'
    ? args.t('readiness.anomalyHintTitle')
    : args.t('readiness.warningHintTitle');
}

/** @deprecated Use structureReadinessHintTitle */
export function structureAnomalyHintTitle(args: {
  t: DynamicTranslate;
}): string {
  return structureReadinessHintTitle({ ...args, severity: 'error' });
}
