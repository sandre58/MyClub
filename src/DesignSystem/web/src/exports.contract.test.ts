import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

import * as publicApi from './index';
import type {
  ChipTone,
  DesignSystemLabels,
  DropDownButtonItem,
  DsLinkRenderer,
  FieldMessageTone,
  IconSize,
  MeterTone,
  RatioMessageGaugeMessageKind,
  RatioMessageGaugeRatioTone,
  StatusShape,
  StatusTone,
  StatusVariant,
  ThemePreference,
  WaitSize,
  EmptyStateIconSize,
  EmptyStateProps,
  EmptyStateSize,
  EmptyStateVariant,
  BackLinkProps,
  PendingLabelProps,
} from './index';

const indexPath = join(dirname(fileURLToPath(import.meta.url)), 'index.ts');

type _ConsumerTypeExports = [
  ChipTone,
  DesignSystemLabels,
  DropDownButtonItem,
  DsLinkRenderer,
  FieldMessageTone,
  IconSize,
  MeterTone,
  RatioMessageGaugeMessageKind,
  RatioMessageGaugeRatioTone,
  StatusShape,
  StatusTone,
  StatusVariant,
  ThemePreference,
  WaitSize,
  EmptyStateIconSize,
  EmptyStateProps,
  EmptyStateSize,
  EmptyStateVariant,
  BackLinkProps,
  PendingLabelProps,
];
void 0 satisfies _ConsumerTypeExports | undefined;

/** Runtime values Play'Up imports from `@myclub/design-system`. */
const REQUIRED_CONSUMER_VALUE_EXPORTS = [
  'Alert',
  'BackLink',
  'Chip',
  'ChoiceSwatch',
  'ChoiceTile',
  'ColorPicker',
  'ConfirmDialog',
  'Dialog',
  'DropDownButton',
  'EmptyState',
  'Field',
  'FormGroup',
  'FormSection',
  'GradientSeparator',
  'Icon',
  'InputNumber',
  'LucideIcon',
  'Meter',
  'PageHead',
  'PanelHead',
  'PendingLabel',
  'Popover',
  'RatioMessageGauge',
  'ReorderList',
  'Select',
  'SelectableTile',
  'SelectionBar',
  'Status',
  'Switch',
  'SwitchPanel',
  'TOOLTIP_DELAY_OPEN_MS',
  'TOOLTIP_LONG_PRESS_MS',
  'TextInput',
  'TextLink',
  'ToastToneIcon',
  'Toaster',
  'ToggleButtonGroup',
  'Tooltip',
  'Upload',
  'WaitMark',
  'clearToasts',
  'configureDesignSystemLabels',
  'configureLinkRenderer',
  'configureThemeStorage',
  'contrastRatio',
  'getThemePreference',
  'getThemeStorageKey',
  'getToastsSnapshot',
  'initTheme',
  'LabelsProvider',
  'notify',
  'ratioMessageGaugeFillRatio',
  'ratioMessageGaugeMeterTone',
  'resetDesignSystemLabels',
  'resetThemeState',
  'setThemePreference',
  'statusToneFromBadgeTone',
  'useClearMutationsOnOpen',
  'useDiscardConfirm',
  'useDismissLayer',
  'useFocusTrap',
  'useOpenEdge',
  'usePresence',
  'useSyncWhen',
  'useThemeRoot',
] as const;

describe('design-system public entry point', () => {
  it('lists exports explicitly (no export * from)', () => {
    const source = readFileSync(indexPath, 'utf8');
    expect(source).not.toMatch(/export\s+\*\s+from\s+['"]/);
  });

  it('does not export dismiss-stack test helpers or internal stack API', () => {
    expect(publicApi).not.toHaveProperty('__resetDismissStackForTests');
    expect(publicApi).not.toHaveProperty('__dismissStackDepthForTests');
    expect(publicApi).not.toHaveProperty('pushDismissLayer');
  });

  it('does not export color-math helpers unused by applications', () => {
    expect(publicApi).not.toHaveProperty('hexToRgb');
    expect(publicApi).not.toHaveProperty('hsvToHex');
    expect(publicApi).not.toHaveProperty('HEX6');
  });

  it('does not export internal motion / oklch modules', () => {
    expect(publicApi).not.toHaveProperty('DS_MOTION_EXIT_MS');
    expect(publicApi).not.toHaveProperty('hexToOklch');
    expect(publicApi).not.toHaveProperty('parseOklch');
  });

  it('exposes every runtime value Play’Up imports from the package root', () => {
    for (const name of REQUIRED_CONSUMER_VALUE_EXPORTS) {
      expect(publicApi).toHaveProperty(name);
    }
  });

  it('exposes the translation API entry symbols explicitly', () => {
    expect(publicApi).toHaveProperty('DEFAULT_DESIGN_SYSTEM_LABELS');
    expect(publicApi).toHaveProperty('useDesignSystemLabels');
  });
});
