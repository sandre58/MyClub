import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const webSrc = join(dirname(fileURLToPath(import.meta.url)), '../..');
const foundationsDir = join(dirname(fileURLToPath(import.meta.url)), '.');

const scrollbarsCss = readFileSync(
  join(foundationsDir, 'scrollbars.css'),
  'utf8',
);
const slateCss = readFileSync(
  join(webSrc, 'design-system/palettes/default.css'),
  'utf8',
);
const colorsCss = readFileSync(
  join(webSrc, 'design-system/tokens/colors.css'),
  'utf8',
);
const geometryCss = readFileSync(
  join(webSrc, 'design-system/tokens/geometry.css'),
  'utf8',
);

function listCssFiles(dir: string): string[] {
  const entries = readdirSync(dir, { withFileTypes: true });
  const files: string[] = [];
  for (const entry of entries) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) {
      files.push(...listCssFiles(path));
    } else if (entry.name.endsWith('.css')) {
      files.push(path);
    }
  }
  return files;
}

describe('scrollbars foundation contract', () => {
  it('defines scrollbar primitives in the default palette', () => {
    expect(slateCss).toMatch(/--primitive-scrollbar-thumb:/);
    expect(slateCss).toMatch(/--primitive-scrollbar-thumb-hover:/);
    expect(slateCss).toMatch(/--primitive-scrollbar-thumb-active:/);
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

  it('does not use page-local scrollbar-width or scrollbar-color', () => {
    const pagesDir = join(webSrc, 'pages');
    for (const file of listCssFiles(pagesDir)) {
      const content = readFileSync(file, 'utf8');
      expect(content, file).not.toMatch(/scrollbar-width:/);
      expect(content, file).not.toMatch(/scrollbar-color:/);
    }
  });
});
