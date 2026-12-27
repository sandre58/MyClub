import { readdirSync, readFileSync } from 'node:fs';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const root = join(fileURLToPath(import.meta.url), '..', '..');

const FRENCH_IN_LITERAL =
  /(?:aria-label|placeholder|content)=\{?['"][^'"]*[àâäéèêëïîôùûüçœæÀÂÄÉÈÊËÏÎÔÙÛÜÇŒÆ][^'"]*['"]\}?|= ['"][^'"]*[àâäéèêëïîôùûüçœæÀÂÄÉÈÊËÏÎÔÙÛÜÇŒÆ][^'"]*['"][,)]/;

function componentFiles(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) {
      return componentFiles(path);
    }
    if (!entry.name.endsWith('.tsx') || entry.name.endsWith('.test.tsx')) {
      return [];
    }
    return [path];
  });
}

describe('design-system built-in label contract', () => {
  it('keeps French copy out of component implementations (labels module + tests only)', () => {
    const componentsDir = join(root, 'components');
    const hits: string[] = [];
    for (const file of componentFiles(componentsDir)) {
      const rel = relative(root, file).replaceAll('\\', '/');
      const text = readFileSync(file, 'utf8');
      for (const line of text.split('\n')) {
        if (FRENCH_IN_LITERAL.test(line)) {
          hits.push(`${rel}: ${line.trim()}`);
        }
      }
    }
    expect(hits).toEqual([]);
  });
});
