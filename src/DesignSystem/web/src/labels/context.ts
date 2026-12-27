import { createContext, useContext } from 'react';
import { DEFAULT_DESIGN_SYSTEM_LABELS } from './defaultLabels';
import type { DesignSystemLabels } from './types';

let configuredLabels: DesignSystemLabels = DEFAULT_DESIGN_SYSTEM_LABELS;

/** Sets app-wide labels before the first render (optional; prefer {@link LabelsProvider}). */
export function configureDesignSystemLabels(labels: DesignSystemLabels): void {
  configuredLabels = labels;
}

/** Restores {@link DEFAULT_DESIGN_SYSTEM_LABELS} (tests). */
export function resetDesignSystemLabels(): void {
  configuredLabels = DEFAULT_DESIGN_SYSTEM_LABELS;
}

export const LabelsContext = createContext<DesignSystemLabels | null>(null);

export function useDesignSystemLabels(): DesignSystemLabels {
  return useContext(LabelsContext) ?? configuredLabels;
}
