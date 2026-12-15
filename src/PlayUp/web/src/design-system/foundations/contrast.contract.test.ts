import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { contrastRatio } from '../colorMath';

/*
 * WCAG contrast contract for the palettes, in light and dark.
 * Text roles need 4.5:1 (AA, small text). Non-text UI (field outlines,
 * focus ring) needs 3:1 (WCAG 1.4.11).
 */

const here = dirname(fileURLToPath(import.meta.url));
const webSrc = join(here, '../..');

const read = (path: string): string => readFileSync(join(webSrc, path), 'utf8');

/** Hex declarations of the first rule block, or of the block opened by `selector`. */
function hexVars(css: string, selector?: string): Record<string, string> {
  const start = selector ? css.indexOf(selector) : 0;
  expect(start).toBeGreaterThanOrEqual(0);
  const open = css.indexOf('{', start);
  const close = css.indexOf('}', open);
  const block = css.slice(open + 1, close);
  const vars: Record<string, string> = {};
  for (const match of block.matchAll(/(--[\w-]+):\s*(#[0-9a-fA-F]{6})\s*;/g)) {
    vars[match[1]] = match[2];
  }
  return vars;
}

const lightPalette = hexVars(read('design-system/palettes/slate.css'));
const darkPalette = {
  ...lightPalette,
  ...hexVars(read('design-system/palettes/slate-dark.css')),
};
const domainCss = read('app-theme/domain.css');
const lightDomain = hexVars(domainCss);
const darkDomain = {
  ...lightDomain,
  ...hexVars(domainCss, ":root[data-theme='dark']"),
};

const themes = [
  ['light', lightPalette, lightDomain],
  ['dark', darkPalette, darkDomain],
] as const;

const SURFACES = ['canvas', 'surface', 'surface-secondary'];
const TEXT_ROLES = [
  'text-primary',
  'text-secondary',
  'brand',
  'live',
  'success',
  'attention',
  'error',
  'info',
];

function ratio(vars: Record<string, string>, fg: string, bg: string): number {
  const a = vars[fg];
  const b = vars[bg];
  expect(a, `${fg} must be a hex primitive`).toBeDefined();
  expect(b, `${bg} must be a hex primitive`).toBeDefined();
  return contrastRatio(a, b) ?? 0;
}

describe.each(themes)('palette contrast — %s', (_theme, palette, domain) => {
  const p = (role: string): string => `--primitive-${role}`;

  it.each(
    TEXT_ROLES.flatMap((role) => SURFACES.map((surface) => [role, surface])),
  )('%s on %s reaches 4.5:1', (role, surface) => {
    expect(ratio(palette, p(role), p(surface))).toBeGreaterThanOrEqual(4.5);
  });

  it('on-brand text on brand fill reaches 4.5:1 (rest and hover)', () => {
    expect(
      ratio(palette, p('on-brand'), p('brand-fill')),
    ).toBeGreaterThanOrEqual(4.5);
    expect(
      ratio(palette, p('on-brand'), p('brand-fill-hover')),
    ).toBeGreaterThanOrEqual(4.5);
  });

  it('field outline (border-strong) reaches 3:1 on surface', () => {
    expect(
      ratio(palette, p('border-strong'), p('surface')),
    ).toBeGreaterThanOrEqual(3);
  });

  it('focus ring reaches 3:1 on canvas and surface', () => {
    expect(ratio(palette, p('focus'), p('canvas'))).toBeGreaterThanOrEqual(3);
    expect(ratio(palette, p('focus'), p('surface'))).toBeGreaterThanOrEqual(3);
  });

  it.each(['gold', 'silver', 'bronze'])('medal %s reaches 4.5:1', (medal) => {
    expect(
      ratio(domain, `--playup-medal-${medal}-fg`, `--playup-medal-${medal}-bg`),
    ).toBeGreaterThanOrEqual(4.5);
  });
});
