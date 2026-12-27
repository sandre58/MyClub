import { existsSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const componentsDir = join(fileURLToPath(import.meta.url), '..');

/** Interactive primitives — each must ship a dedicated behaviour test file. */
const BEHAVIOUR_TEST_COMPONENTS = [
  'BackLink',
  'Button',
  'ChoiceTile',
  'ColorPicker',
  'ConfirmDialog',
  'Dialog',
  'DropDownButton',
  'EmptyState',
  'Field',
  'GradientSeparator',
  'InputNumber',
  'PendingLabel',
  'Popover',
  'RatioMessageGauge',
  'ReorderList',
  'Select',
  'SelectableTile',
  'Switch',
  'TextInput',
  'Toaster',
  'Tooltip',
] as const;

/**
 * Presentational or layout-only building blocks — no dedicated behaviour test
 * required in wave 5 (#750). Update this list when a new behaviour test lands.
 */
const COMPONENTS_WITHOUT_BEHAVIOUR_TEST = [
  'Alert',
  'Chip',
  'FormGroup',
  'FormSection',
  'LinkProvider',
  'Meter',
  'PageHead',
  'PanelHead',
  'SelectionBar',
  'Status',
  'SwitchPanel',
  'TextLink',
  'ToggleButtonGroup',
  'Upload',
  'WaitMark',
] as const;

function componentModuleNames(): string[] {
  return readdirSync(componentsDir)
    .filter(
      (name) =>
        name.endsWith('.tsx') &&
        !name.endsWith('.test.tsx') &&
        name !== 'linkContext.tsx',
    )
    .map((name) => name.replace(/\.tsx$/, ''))
    .sort();
}

describe('design-system component behaviour tests', () => {
  it('covers every interactive primitive listed in #750', () => {
    for (const name of BEHAVIOUR_TEST_COMPONENTS) {
      const testPath = join(componentsDir, `${name}.test.tsx`);
      expect(existsSync(testPath), `${name} missing ${name}.test.tsx`).toBe(
        true,
      );
    }
  });

  it('accounts for every component module (behaviour test or documented exempt)', () => {
    const modules = componentModuleNames();
    const accounted = new Set<string>([
      ...BEHAVIOUR_TEST_COMPONENTS,
      ...COMPONENTS_WITHOUT_BEHAVIOUR_TEST,
    ]);

    expect(modules).toEqual([...accounted].sort());
  });
});
