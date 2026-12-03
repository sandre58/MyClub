import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const ficheSource = readFileSync(
  join(dirname(fileURLToPath(import.meta.url)), 'StructurePhaseFiche.tsx'),
  'utf8',
);

describe('StructurePhaseFiche cup start-later banner', () => {
  it('does not render startLaterRoundsEmpty at fiche level', () => {
    expect(ficheSource).not.toMatch(/startLaterRoundsEmpty/);
    expect(ficheSource).not.toMatch(/showCupLaterRoundsStartHint/);
  });
});
