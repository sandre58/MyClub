import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const foundationsDir = dirname(fileURLToPath(import.meta.url));
const formsCss = readFileSync(join(foundationsDir, 'forms.css'), 'utf8');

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
