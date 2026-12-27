/**
 * Built-in copy for design-system primitives. Applications supply localized
 * strings via {@link LabelsProvider} or {@link configureDesignSystemLabels};
 * per-component props override individual entries.
 */
export type DesignSystemLabels = {
  close: string;
  clear: string;
  selectPlaceholder: string;
  increment: string;
  decrement: string;
  copyToClipboard: string;
  copied: string;
  uploadImport: string;
  remove: string;
  reorder: string;
  moveUp: string;
  moveDown: string;
  formatReorderMoved: (position: number, total: number) => string;
  colorTrigger: string;
  colorEyedropper: string;
  colorSaturationBrightness: string;
  colorHue: string;
  colorFormat: string;
  colorHexValue: string;
  colorRed: string;
  colorGreen: string;
  colorBlue: string;
  colorSaturation: string;
  colorBrightness: string;
  notificationsRegion: string;
  formatSaturationBrightnessValue: (
    saturationPercent: number,
    brightnessPercent: number,
  ) => string;
};
