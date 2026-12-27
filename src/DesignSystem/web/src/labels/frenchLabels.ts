import type { DesignSystemLabels } from './types';

/** French catalogue for tests and Storybook-style specimens (not a runtime default). */
export const FRENCH_DESIGN_SYSTEM_LABELS: DesignSystemLabels = {
  close: 'Fermer',
  clear: 'Vider',
  selectPlaceholder: 'Sélectionner…',
  increment: 'Augmenter',
  decrement: 'Diminuer',
  copyToClipboard: 'Copier dans le presse-papiers',
  copied: 'Copié',
  uploadImport: 'Importer',
  remove: 'Retirer',
  reorder: 'Réordonner',
  moveUp: 'Monter',
  moveDown: 'Descendre',
  formatReorderMoved: (position, total) =>
    `Déplacé en position ${position} sur ${total}`,
  colorTrigger: 'Couleur',
  colorEyedropper: 'Pipette',
  colorSaturationBrightness: 'Saturation et luminosité',
  colorHue: 'Teinte',
  colorFormat: 'Format de couleur',
  colorHexValue: 'Valeur hexadécimale',
  colorRed: 'Rouge',
  colorGreen: 'Vert',
  colorBlue: 'Bleu',
  colorSaturation: 'Saturation',
  colorBrightness: 'Luminosité',
  notificationsRegion: 'Notifications',
  formatSaturationBrightnessValue: (saturationPercent, brightnessPercent) =>
    `Saturation ${saturationPercent} %, luminosité ${brightnessPercent} %`,
};
