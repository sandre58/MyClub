import { describe, expect, it } from 'vitest';

import { readFormsFoundationCss } from '../testing/readFormsFoundationCss';

const formsCss = readFormsFoundationCss();

describe('forms foundation contract — ChoiceTile', () => {
  it('start-aligns stacked copy (button default text-align would center descriptions)', () => {
    expect(formsCss).toMatch(
      /\.ds-choice-tile\s*\{[\s\S]*?text-align:\s*start/,
    );
  });

  it('keeps leading-above titles centered without resetting the tile start alignment', () => {
    expect(formsCss).toMatch(
      /\.ds-choice-tile\[data-leading='above'\]\s*\.ds-choice-tile__title\s*\{[\s\S]*?text-align:\s*center/,
    );
  });
});
