import { readFileSync, readdirSync, statSync } from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';

const ROOT = path.join(import.meta.dirname, '.');
const MODEL_ROOT = path.join(ROOT, '../../model');

function walk(dir: string): string[] {
  const entries = readdirSync(dir);
  const files: string[] = [];
  for (const entry of entries) {
    const full = path.join(dir, entry);
    const stat = statSync(full);
    if (stat.isDirectory()) {
      files.push(...walk(full));
    } else if (/\.(tsx?|jsx?)$/.test(entry)) {
      files.push(full);
    }
  }
  return files;
}

describe('Structure surface does not expose Apply progression CTA', () => {
  it('has no applyProgressionOutcome import in structure pages', () => {
    const forbidden = [
      'applyProgressionOutcome',
      "name: 'Apply progression'",
      'name: "Apply progression"',
      'ApplyProgression',
      'Appliquer la progression',
    ];
    const offenders: string[] = [];
    const webRoot = path.join(ROOT, '../../..');
    for (const file of [...walk(ROOT), ...walk(MODEL_ROOT)]) {
      const relative = path.relative(webRoot, file).split(path.sep).join('/');
      if (
        file.includes('structureApplyProgressionSurface.test.ts') ||
        file.endsWith('structureInvalidation.ts') ||
        relative ===
          'src/pages/structure/composition/InboundProgressionAction.tsx'
      ) {
        continue;
      }
      const text = readFileSync(file, 'utf8');
      for (const token of forbidden) {
        if (text.includes(token)) {
          offenders.push(`${path.relative(ROOT, file)} → ${token}`);
        }
      }
    }
    expect(offenders).toEqual([]);
  });
});
