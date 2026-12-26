import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import {
  amount,
  hexVars,
  paletteContrastChecks,
} from '../testing/paletteContrast';

/* Contrast contract of the design-system default palette, light and dark. */

const palettes = join(dirname(fileURLToPath(import.meta.url)), '../palettes');
const lightCss = readFileSync(join(palettes, 'default.css'), 'utf8');
const darkCss = readFileSync(join(palettes, 'default-dark.css'), 'utf8');

const light = hexVars(lightCss);
const dark = { ...light, ...hexVars(darkCss) };

const themes = [
  {
    name: 'light' as const,
    palette: light,
    tone: {
      soft: amount(lightCss, '--primitive-tone-soft'),
      strong: amount(lightCss, '--primitive-tone-strong'),
    },
  },
  {
    name: 'dark' as const,
    palette: dark,
    tone: {
      soft: amount(darkCss, '--primitive-tone-soft'),
      strong: amount(darkCss, '--primitive-tone-strong'),
    },
  },
];

describe.each(themes)(
  'default palette contrast — $name',
  ({ name, palette, tone }) => {
    it.each(paletteContrastChecks(palette, tone, name))(
      '$label ≥ $min:1',
      ({ ratio, min }) => {
        expect(ratio).toBeGreaterThanOrEqual(min);
      },
    );
  },
);
