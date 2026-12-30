import { describe, expect, it } from 'vitest';
import { actionLabel } from './actionLabels';
import i18n from './index';

describe('actionLabel', () => {
  it.each(['PrepareStage', 'StartStage'])(
    'fills the stage name of %s from the wire params',
    (code) => {
      const label = actionLabel(code, { stageName: 'Phase 1' });

      expect(label).toBe(i18n.t(code, { ns: 'actions', name: 'Phase 1' }));
      expect(label).toContain('Phase 1');
    },
  );
});
