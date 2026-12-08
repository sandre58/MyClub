import type { StructureStageHubSummary, StructureView } from '../../../types';

const CUP_EXPLOITATION_INCOMPLETE_ENTRY = 'CupExploitationIncompleteEntry';

/**
 * Presented diagnostic codes for a phase (`GET structure` → `presentedIssueCodes`).
 * Host is the only source; absent field is treated as no presented diagnostics.
 */
export function stagePresentedIssueCodes(
  _data: StructureView,
  stage: StructureStageHubSummary,
): string[] {
  if (stage.status === 'Completed') {
    return [];
  }
  return stage.presentedIssueCodes ?? [];
}

/**
 * Issue codes driving phase-fiche tile banners: legacy `structureIssues` from main,
 * plus cup-only Q11 (`CupExploitationIncompleteEntry`) when the Host presents it.
 */
export function structureFicheIssueCodes(
  _data: StructureView,
  stage: StructureStageHubSummary,
): string[] {
  const base = stage.structureIssues ?? [];
  if (stage.formatKind !== 'Cup' || stage.status === 'Completed') {
    return base;
  }
  const presented = stage.presentedIssueCodes ?? [];
  if (!presented.includes(CUP_EXPLOITATION_INCOMPLETE_ENTRY)) {
    return base;
  }
  if (base.includes(CUP_EXPLOITATION_INCOMPLETE_ENTRY)) {
    return base;
  }
  return [...base, CUP_EXPLOITATION_INCOMPLETE_ENTRY];
}
