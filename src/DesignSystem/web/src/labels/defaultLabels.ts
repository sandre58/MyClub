import type { DesignSystemLabels } from './types';

/** English defaults — safe for apps that do not wire a label provider. */
export const DEFAULT_DESIGN_SYSTEM_LABELS: DesignSystemLabels = {
  close: 'Close',
  clear: 'Clear',
  selectPlaceholder: 'Select…',
  increment: 'Increase',
  decrement: 'Decrease',
  copyToClipboard: 'Copy to clipboard',
  copied: 'Copied',
  uploadImport: 'Import',
  remove: 'Remove',
  reorder: 'Reorder',
  moveUp: 'Move up',
  moveDown: 'Move down',
  formatReorderMoved: (position, total) =>
    `Moved to position ${position} of ${total}`,
  colorTrigger: 'Color',
  colorEyedropper: 'Eyedropper',
  colorSaturationBrightness: 'Saturation and brightness',
  colorHue: 'Hue',
  colorFormat: 'Color format',
  colorHexValue: 'Hex value',
  colorRed: 'Red',
  colorGreen: 'Green',
  colorBlue: 'Blue',
  colorSaturation: 'Saturation',
  colorBrightness: 'Brightness',
  notificationsRegion: 'Notifications',
  formatSaturationBrightnessValue: (saturationPercent, brightnessPercent) =>
    `Saturation ${saturationPercent}%, brightness ${brightnessPercent}%`,
};
