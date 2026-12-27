import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const controlsCss = readFileSync(
  join(dirname(fileURLToPath(import.meta.url)), 'controls.css'),
  'utf8',
);

describe('controls foundation contract — native control reset', () => {
  it('does not paint TextInput / InputNumber inner fields with the native control chrome', () => {
    expect(controlsCss).toMatch(
      /input:not\(\[type='radio'\], \[type='checkbox'\], \[type='hidden'\]\):not\(\s*\.ds-input__control\s*\)/,
    );
  });
});
