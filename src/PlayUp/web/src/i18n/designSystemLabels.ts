import type { DesignSystemLabels } from '@myclub/design-system';
import type { TFunction } from 'i18next';

export function designSystemLabelsFromT(
  t: TFunction<'ds'>,
): DesignSystemLabels {
  return {
    close: t('close'),
    clear: t('clear'),
    selectPlaceholder: t('selectPlaceholder'),
    increment: t('increment'),
    decrement: t('decrement'),
    copyToClipboard: t('copyToClipboard'),
    copied: t('copied'),
    uploadImport: t('uploadImport'),
    remove: t('remove'),
    reorder: t('reorder'),
    moveUp: t('moveUp'),
    moveDown: t('moveDown'),
    formatReorderMoved: (position, total) =>
      t('reorderMoved', { position, total }),
    colorTrigger: t('colorTrigger'),
    colorEyedropper: t('colorEyedropper'),
    colorSaturationBrightness: t('colorSaturationBrightness'),
    colorHue: t('colorHue'),
    colorFormat: t('colorFormat'),
    colorHexValue: t('colorHexValue'),
    colorRed: t('colorRed'),
    colorGreen: t('colorGreen'),
    colorBlue: t('colorBlue'),
    colorSaturation: t('colorSaturation'),
    colorBrightness: t('colorBrightness'),
    notificationsRegion: t('notificationsRegion'),
    formatSaturationBrightnessValue: (saturation, brightness) =>
      t('saturationBrightnessValue', { saturation, brightness }),
  };
}
