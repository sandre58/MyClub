import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const dsSrc = join(dirname(fileURLToPath(import.meta.url)), '..');
const foundationsDir = join(dirname(fileURLToPath(import.meta.url)), '.');

const scrollbarsCss = readFileSync(
  join(foundationsDir, 'scrollbars.css'),
  'utf8',
);
const paletteCss = readFileSync(join(dsSrc, 'palettes/default.css'), 'utf8');
const colorsCss = readFileSync(join(dsSrc, 'tokens/colors.css'), 'utf8');
const geometryCss = readFileSync(join(dsSrc, 'tokens/geometry.css'), 'utf8');

describe('scrollbars foundation contract', () => {
  it('defines scrollbar primitives in the default palette', () => {
    expect(paletteCss).toMatch(/--primitive-scrollbar-thumb:/);
    expect(paletteCss).toMatch(/--primitive-scrollbar-thumb-hover:/);
    expect(paletteCss).toMatch(/--primitive-scrollbar-thumb-active:/);
  });

  it('defines public scrollbar color tokens and geometry size', () => {
    expect(colorsCss).toMatch(/--color-scrollbar-thumb:/);
    expect(colorsCss).toMatch(/--color-scrollbar-thumb-hover:/);
    expect(colorsCss).toMatch(/--color-scrollbar-thumb-active:/);
    expect(geometryCss).toMatch(/--scrollbar-size:\s*12px/);
  });

  it('keeps scrollbar styling inside forced-colors: none', () => {
    expect(scrollbarsCss).toMatch(/@media\s*\(forced-colors:\s*none\)/);
    expect(scrollbarsCss).toMatch(/\*::-webkit-scrollbar\s*\{/);
  });

  it('limits scrollbar-width and scrollbar-color to Firefox-only @supports block', () => {
    const firefoxBlock = scrollbarsCss.match(
      /@supports not selector\(::-webkit-scrollbar\)\s*\{[\s\S]*?\n  \}/,
    )?.[0];
    expect(firefoxBlock).toBeTruthy();
    expect(firefoxBlock).toMatch(/scrollbar-width:\s*thin/);
    expect(firefoxBlock).toMatch(/scrollbar-color:/);

    const outsideFirefox = scrollbarsCss.replace(firefoxBlock ?? '', '');
    expect(outsideFirefox).not.toMatch(/scrollbar-width:/);
    expect(outsideFirefox).not.toMatch(/scrollbar-color:/);
  });

  it('redefines all three scrollbar colors on the shell rail', () => {
    const railBlock = scrollbarsCss.match(
      /\.ds-shell-rail\s*\{[\s\S]*?\}/,
    )?.[0];
    expect(railBlock).toBeTruthy();
    expect(railBlock).toMatch(/--color-scrollbar-thumb:/);
    expect(railBlock).toMatch(/--color-scrollbar-thumb-hover:/);
    expect(railBlock).toMatch(/--color-scrollbar-thumb-active:/);
  });
});
