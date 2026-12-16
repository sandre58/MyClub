/*
 * OKLCH <-> sRGB hex (Björn Ottosson's OKLab). Palettes are authored in
 * OKLCH: lightness is perceptual, so light and dark variants of a hue keep a
 * predictable contrast. Hex stays the exchange format for contrast checks.
 */

export type Oklch = {
  /** Lightness, 0–1. */
  l: number;
  /** Chroma, ≥ 0 (sRGB colors stay under ~0.37). */
  c: number;
  /** Hue in degrees, 0–360. */
  h: number;
};

const toLinear = (c: number): number =>
  c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;

const toGamma = (c: number): number =>
  c <= 0.0031308 ? 12.92 * c : 1.055 * c ** (1 / 2.4) - 0.055;

const HEX6 = /^#([0-9a-f]{6})$/i;

export function hexToOklch(hex: string): Oklch | null {
  const match = HEX6.exec(hex);
  if (!match) {
    return null;
  }
  const [r, g, b] = [0, 2, 4].map((i) =>
    toLinear(Number.parseInt(match[1].slice(i, i + 2), 16) / 255),
  );
  const l = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
  const m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
  const s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
  const L = 0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s;
  const A = 1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s;
  const B = 0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s;
  const hue = (Math.atan2(B, A) * 180) / Math.PI;
  return { l: L, c: Math.hypot(A, B), h: hue < 0 ? hue + 360 : hue };
}

/** Nearest sRGB hex (out-of-gamut channels are clipped). */
export function oklchToHex({ l: L, c: C, h: H }: Oklch): string {
  const a = C * Math.cos((H * Math.PI) / 180);
  const b = C * Math.sin((H * Math.PI) / 180);
  const l = (L + 0.3963377774 * a + 0.2158037573 * b) ** 3;
  const m = (L - 0.1055613458 * a - 0.0638541728 * b) ** 3;
  const s = (L - 0.0894841775 * a - 1.291485548 * b) ** 3;
  const linear = [
    4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
    -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
    -0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s,
  ];
  return `#${linear
    .map((channel) =>
      Math.round(Math.min(1, Math.max(0, toGamma(channel))) * 255)
        .toString(16)
        .padStart(2, '0'),
    )
    .join('')}`;
}

const OKLCH_CSS =
  /^oklch\(\s*([\d.]+)(%?)\s+([\d.]+)\s+([\d.]+)(?:deg)?\s*\)$/i;

/** Parses `oklch(L% C H)` or `oklch(L C H)` (no alpha). */
export function parseOklch(css: string): Oklch | null {
  const match = OKLCH_CSS.exec(css.trim());
  if (!match) {
    return null;
  }
  const lightness = Number(match[1]);
  return {
    l: match[2] === '%' ? lightness / 100 : lightness,
    c: Number(match[3]),
    h: Number(match[4]),
  };
}

/** CSS `oklch(L% C H)`, precise enough to round-trip to the same hex. */
export function formatOklch({ l, c, h }: Oklch): string {
  const round = (n: number, digits: number): string =>
    String(Number(n.toFixed(digits)));
  return `oklch(${round(l * 100, 2)}% ${round(c, 4)} ${round(h, 2)})`;
}

/** Hex for a CSS color written as `#rrggbb` or `oklch(…)`; null otherwise. */
export function cssColorToHex(css: string): string | null {
  const value = css.trim();
  if (HEX6.test(value)) {
    return value.toLowerCase();
  }
  const oklch = parseOklch(value);
  return oklch ? oklchToHex(oklch) : null;
}
