import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const baseCss = readFileSync(
  join(dirname(fileURLToPath(import.meta.url)), 'base.css'),
  'utf8',
);

describe('base foundation contract — playground chrome links', () => {
  it('does not paint shell rail specimen links with page ink inside .ds-preview', () => {
    expect(baseCss).toMatch(
      /\.ds-preview a:[\s\S]*?:not\(\.ds-shell-rail__link\)/,
    );
    expect(baseCss).toMatch(
      /\.ds-preview a:[\s\S]*?:not\(\.ds-shell-rail__brand\)/,
    );
  });
});
