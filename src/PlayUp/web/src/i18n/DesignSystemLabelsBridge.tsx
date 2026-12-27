import {
  configureDesignSystemLabels,
  LabelsProvider,
} from '@myclub/design-system';
import type { ReactNode } from 'react';
import { useLayoutEffect, useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { designSystemLabelsFromT } from './designSystemLabels';

/** Keeps design-system built-in copy aligned with Play'Up language preference. */
export function DesignSystemLabelsBridge({
  children,
}: {
  children: ReactNode;
}) {
  const { t } = useTranslation('ds');
  const labels = useMemo(() => designSystemLabelsFromT(t), [t]);

  useLayoutEffect(() => {
    configureDesignSystemLabels(labels);
  }, [labels]);

  return <LabelsProvider labels={labels}>{children}</LabelsProvider>;
}
