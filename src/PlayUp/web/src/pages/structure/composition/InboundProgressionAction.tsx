import { useTranslation } from 'react-i18next';
import type { StructureApplicableProgressionSource } from '../../../types';
import { applyProgressionFixturesSequential } from '../../competition/applyProgressionSequential';

/** Progression half of the apply button of a source phase. */
export function useInboundProgressionAction(
  source: StructureApplicableProgressionSource | null,
): { label: string; apply: () => Promise<void> } | null {
  const { t } = useTranslation('actions');
  if (!source) {
    return null;
  }
  return {
    label: t('ApplyProgressionFromSource', { stageName: source.stageName }),
    apply: () =>
      applyProgressionFixturesSequential(source.stageId, source.fixtureIds),
  };
}
