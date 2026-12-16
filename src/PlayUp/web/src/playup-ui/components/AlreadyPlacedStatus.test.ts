import { contrastRatio } from '@myclub/design-system';
import { hexVars, readDesignSystemFile } from '@myclub/design-system/testing';
import { describe, expect, it } from 'vitest';

describe('Already placed draw affordances', () => {
  it('keeps secondary ink at or above 4.5:1 on surface and canvas', () => {
    const palette = hexVars(readDesignSystemFile('palettes/default.css'));
    const ink = palette['--primitive-text-secondary'];

    expect(
      contrastRatio(ink, palette['--primitive-surface']),
    ).toBeGreaterThanOrEqual(4.5);
    expect(
      contrastRatio(ink, palette['--primitive-canvas']),
    ).toBeGreaterThanOrEqual(4.5);
  });
});
