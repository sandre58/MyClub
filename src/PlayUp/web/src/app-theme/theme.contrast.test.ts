import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { contrastRatio } from '@myclub/design-system';
import {
  amount,
  hexVars,
  paletteContrastChecks,
  readDesignSystemFile,
} from '@myclub/design-system/testing';

/*
 * Contrast contract of the Play'Up theme: design-system default palette with
 * the Slate brand / chrome overrides, plus Play'Up domain colors.
 */

const here = dirname(fileURLToPath(import.meta.url));
const read = (path: string): string => readFileSync(join(here, path), 'utf8');

const defaultLightCss = readDesignSystemFile('palettes/default.css');
const defaultDarkCss = readDesignSystemFile('palettes/default-dark.css');
const domainCss = read('domain.css');

const light = {
  ...hexVars(defaultLightCss),
  ...hexVars(read('palettes/slate.css')),
};
const dark = {
  ...light,
  ...hexVars(defaultDarkCss),
  ...hexVars(read('palettes/slate-dark.css')),
};
const lightDomain = hexVars(domainCss);
const darkDomain = {
  ...lightDomain,
  ...hexVars(domainCss, ":root[data-theme='dark']"),
};

const themes = [
  {
    name: 'light',
    palette: light,
    domain: lightDomain,
    tone: {
      soft: amount(defaultLightCss, '--primitive-tone-soft'),
      strong: amount(defaultLightCss, '--primitive-tone-strong'),
    },
  },
  {
    name: 'dark',
    palette: dark,
    domain: darkDomain,
    tone: {
      soft: amount(defaultDarkCss, '--primitive-tone-soft'),
      strong: amount(defaultDarkCss, '--primitive-tone-strong'),
    },
  },
];

describe.each(themes)(
  "Play'Up theme contrast — $name",
  ({ palette, domain, tone }) => {
    it.each(paletteContrastChecks(palette, tone))(
      '$label ≥ $min:1',
      ({ ratio, min }) => {
        expect(ratio).toBeGreaterThanOrEqual(min);
      },
    );

    it.each(['gold', 'silver', 'bronze'])('medal %s reaches 4.5:1', (medal) => {
      const ratio = contrastRatio(
        domain[`--playup-medal-${medal}-fg`],
        domain[`--playup-medal-${medal}-bg`],
      );
      expect(ratio ?? 0).toBeGreaterThanOrEqual(4.5);
    });
  },
);
