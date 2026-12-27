import type { ReactNode } from 'react';
import type { DesignSystemLabels } from './types';
import { LabelsContext } from './context';

export type LabelsProviderProps = {
  labels: DesignSystemLabels;
  children: ReactNode;
};

export function LabelsProvider({ labels, children }: LabelsProviderProps) {
  return (
    <LabelsContext.Provider value={labels}>{children}</LabelsContext.Provider>
  );
}
