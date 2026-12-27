import { describe, expect, it } from 'vitest';
import { structureDiagnosticMeta } from './structureDiagnosticPresentation';
import { structureDiagnosticPresentation } from './structureDiagnosticPresentationPolicy';

describe('SameSourcePair presentation', () => {
  it('maps the warning and does not block', () => {
    expect(structureDiagnosticMeta('SameSourcePair')?.titleKey).toBe(
      'graph.issues.SameSourcePair',
    );
    const presentation = structureDiagnosticPresentation('SameSourcePair', {
      stageStatus: 'Ready',
    });
    expect(presentation.severity).toBe('warning');
    expect(presentation.tone).toBe('attention');
  });
});
