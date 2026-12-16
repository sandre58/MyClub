import { describe, expect, it } from 'vitest';
import {
  cssColorToHex,
  formatOklch,
  hexToOklch,
  oklchToHex,
  parseOklch,
} from './oklch';

describe('oklch', () => {
  it('maps white, black and a mid blue to known OKLCH values', () => {
    expect(hexToOklch('#ffffff')?.l).toBeCloseTo(1, 3);
    expect(hexToOklch('#000000')?.l).toBeCloseTo(0, 3);
    const blue = hexToOklch('#1c67c4');
    expect(blue?.l).toBeCloseTo(0.522, 3);
    expect(blue?.c).toBeCloseTo(0.162, 3);
    expect(blue?.h).toBeCloseTo(256.5, 1);
  });

  it('round-trips hex through the formatted CSS value', () => {
    for (const hex of ['#1c67c4', '#f1f3f6', '#141b26', '#b4232c', '#0a7d46']) {
      const css = formatOklch(hexToOklch(hex)!);
      expect(cssColorToHex(css)).toBe(hex);
    }
  });

  it('parses percent and unitless lightness', () => {
    expect(parseOklch('oklch(55% 0.17 255)')).toEqual({
      l: 0.55,
      c: 0.17,
      h: 255,
    });
    expect(parseOklch('oklch(0.55 0.17 255deg)')).toEqual({
      l: 0.55,
      c: 0.17,
      h: 255,
    });
    expect(parseOklch('oklch(55% 0.17 255 / 50%)')).toBeNull();
  });

  it('clips out-of-gamut colors to the nearest sRGB channel values', () => {
    expect(oklchToHex({ l: 0.9, c: 0.4, h: 140 })).toMatch(/^#[0-9a-f]{6}$/);
  });

  it('rejects unsupported inputs', () => {
    expect(hexToOklch('#fff')).toBeNull();
    expect(cssColorToHex('rgb(0 0 0)')).toBeNull();
  });
});
