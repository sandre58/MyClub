import { contrastRatio } from '../colorMath';
import { cssColorToHex } from '../oklch';

/*
 * WCAG contrast contract for a theme (default palette + optional app
 * overrides), shared by the design system and by each application.
 * Text roles need 4.5:1 (AA, small text). Non-text UI (field outlines,
 * focus ring) needs 3:1 (WCAG 1.4.11).
 */

export type Palette = Record<string, string>;

export const SURFACES = [
  'canvas',
  'surface',
  'surface-secondary',
  'surface-raised',
];
export const TONES = ['brand', 'live', 'success', 'attention', 'error', 'info'];
export const TEXT_ROLES = ['text-primary', 'text-secondary', ...TONES];

/** Soft `Status` semantic tones + neutral (done shares neutral ink). */
export const STATUS_SOFT_TONES = [
  'live',
  'success',
  'attention',
  'error',
  'info',
  'neutral',
] as const;

/** Surfaces a soft badge may sit on (wash composites over the backdrop). */
export const STATUS_SOFT_SURFACES = [
  'canvas',
  'surface',
  'surface-secondary',
] as const;

/** Matches `status.css` soft wash and dark ink recipe. */
export const STATUS_SOFT_RECIPE = {
  washDefault: 0.18,
  washLive: 0.19,
  darkInkOnTone: 0.58,
} as const;

/**
 * Opaque color declarations (`#rrggbb` or `oklch(…)`) of the first rule block,
 * or of the block opened by `selector`, resolved to hex.
 */
export function hexVars(css: string, selector?: string): Palette {
  const start = selector ? css.indexOf(selector) : 0;
  if (start < 0) {
    throw new Error(`Selector not found: ${selector}`);
  }
  const open = css.indexOf('{', start);
  const close = css.indexOf('}', open);
  const block = css.slice(open + 1, close);
  const vars: Palette = {};
  for (const match of block.matchAll(
    /(--[\w-]+):\s*(#[0-9a-fA-F]{6}|oklch\([^)]*\))\s*;/g,
  )) {
    const hex = cssColorToHex(match[2]);
    if (hex) {
      vars[match[1]] = hex;
    }
  }
  return vars;
}

/** Percentage primitive (e.g. --primitive-tone-soft: 12%) as a 0–1 weight. */
export function amount(css: string, name: string): number {
  const match = css.match(new RegExp(`${name}:\\s*(\\d+)%`));
  if (!match) {
    throw new Error(`${name} must be a percentage primitive`);
  }
  return Number(match[1]) / 100;
}

/** color-mix(in srgb, a weight, b) for opaque hex colors. */
export function mix(a: string, b: string, weight: number): string {
  const channel = (hex: string, i: number): number =>
    Number.parseInt(hex.slice(1 + i * 2, 3 + i * 2), 16);
  const out = [0, 1, 2].map((i) =>
    Math.round(channel(a, i) * weight + channel(b, i) * (1 - weight)),
  );
  return `#${out.map((c) => c.toString(16).padStart(2, '0')).join('')}`;
}

export type ContrastCheck = { label: string; ratio: number; min: number };

const p = (role: string): string => `--primitive-${role}`;

function ratio(palette: Palette, fg: string, bg: string): number {
  const a = palette[fg];
  const b = palette[bg];
  if (!a || !b) {
    throw new Error(`Missing hex primitive: ${a ? bg : fg}`);
  }
  return contrastRatio(a, b) ?? 0;
}

function statusSoftInk(
  palette: Palette,
  toneName: (typeof STATUS_SOFT_TONES)[number],
  theme: 'light' | 'dark',
  toneStrong: number,
): { ink: string; fg: string; wash: number } {
  const wash =
    toneName === 'live'
      ? STATUS_SOFT_RECIPE.washLive
      : STATUS_SOFT_RECIPE.washDefault;
  if (toneName === 'neutral') {
    const ink = palette[p('text-secondary')];
    const fg =
      theme === 'light'
        ? palette[p('text-primary')]
        : mix(ink, '#FFFFFF', STATUS_SOFT_RECIPE.darkInkOnTone);
    return { ink, fg, wash };
  }
  const ink = palette[p(toneName)];
  const fg =
    theme === 'light'
      ? mix(ink, palette[p('text-primary')], toneStrong)
      : mix(ink, '#FFFFFF', STATUS_SOFT_RECIPE.darkInkOnTone);
  return { ink, fg, wash };
}

/** Every contrast pair the design system promises for one resolved theme. */
export function paletteContrastChecks(
  palette: Palette,
  tone: { soft: number; strong: number },
  theme: 'light' | 'dark',
): ContrastCheck[] {
  const checks: ContrastCheck[] = [];
  for (const role of TEXT_ROLES) {
    for (const surface of SURFACES) {
      checks.push({
        label: `${role} on ${surface}`,
        ratio: ratio(palette, p(role), p(surface)),
        min: 4.5,
      });
    }
  }
  for (const fill of ['brand-fill', 'brand-fill-hover']) {
    checks.push({
      label: `on-brand on ${fill}`,
      ratio: ratio(palette, p('on-brand'), p(fill)),
      min: 4.5,
    });
  }
  for (const surface of ['surface', 'surface-raised']) {
    checks.push({
      label: `border-control on ${surface}`,
      ratio: ratio(palette, p('border-control'), p(surface)),
      min: 3,
    });
  }
  for (const surface of ['canvas', 'surface']) {
    checks.push({
      label: `focus on ${surface}`,
      ratio: ratio(palette, p('focus'), p(surface)),
      min: 3,
    });
  }
  for (const name of TONES) {
    const softFill = mix(palette[p(name)], palette[p('surface')], tone.soft);
    const strongInk = mix(
      palette[p(name)],
      palette[p('text-primary')],
      tone.strong,
    );
    checks.push({
      label: `${name}-strong on ${name}-soft`,
      ratio: contrastRatio(strongInk, softFill) ?? 0,
      min: 4.5,
    });
  }
  for (const statusTone of STATUS_SOFT_TONES) {
    const { ink, fg, wash } = statusSoftInk(
      palette,
      statusTone,
      theme,
      tone.strong,
    );
    for (const surface of STATUS_SOFT_SURFACES) {
      const washFill = mix(ink, palette[p(surface)], wash);
      checks.push({
        label: `status soft ${statusTone} on ${surface}`,
        ratio: contrastRatio(fg, washFill) ?? 0,
        min: 4.5,
      });
    }
  }
  return checks;
}
