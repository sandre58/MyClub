import { existsSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

import { BOOT_NAMESPACES, I18N_NAMESPACES } from './config';

const src = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const app = readFileSync(join(src, 'App.tsx'), 'utf8');

function resolveImport(from: string, specifier: string): string | undefined {
  const base = resolve(dirname(from), specifier);
  return [base, `${base}.ts`, `${base}.tsx`, join(base, 'index.ts')].find(
    (path) => existsSync(path) && statSync(path).isFile(),
  );
}

// Imported by Home but never called there: the structure variant of the error
// alert, and the label of a match side.
const NOT_CALLED_ON_HOME = ['ui.tsx', 'types/matches.ts'].map((path) =>
  join(src, path),
);

/** Namespaces named by a module and by everything it imports statically. */
function namespacesUsedBy(entry: string, ignored: string[] = []): string[] {
  const seen = new Set<string>();
  const used = new Set<string>();
  const queue = [join(src, entry)];
  for (let file = queue.pop(); file; file = queue.pop()) {
    if (seen.has(file) || !/\.tsx?$/.test(file)) {
      continue;
    }
    seen.add(file);
    const code = readFileSync(file, 'utf8');
    for (const ns of I18N_NAMESPACES) {
      const named = new RegExp(
        `useTranslation(?:<[^>]*>)?\\(\\s*\\[?[^)\\]]*'${ns}'|['\`]${ns}:|ns:\\s*'${ns}'`,
      );
      if (named.test(code) && !ignored.includes(file)) {
        used.add(ns);
      }
    }
    for (const [, specifier] of code.matchAll(
      /^(?:import|export)(?!\s+type\b)[^;]*?'(\.[^']*)';/gm,
    )) {
      const target = resolveImport(file, specifier);
      if (target) {
        queue.push(target);
      }
    }
  }
  return [...used];
}

const pages = [
  ...app.matchAll(
    /import\('\.\/(pages\/[\w/]+)'\),\s*'\w+',(?:\s*\[([^\]]*)\],)?/g,
  ),
].map(([, path, list = '']) => ({
  path: `${path}.tsx`,
  declared: [...list.matchAll(/'(\w+)'/g)].map((match) => match[1]),
}));

describe('page namespaces', () => {
  it('finds the lazy pages', () => {
    expect(pages.length).toBeGreaterThanOrEqual(10);
  });

  // `i18n.t` does not load a namespace: a missing one would show raw keys.
  it.each([...pages, { path: 'pages/HomePage.tsx', declared: [] }])(
    '$path has every namespace it names',
    ({ path, declared }) => {
      const available: readonly string[] = [...BOOT_NAMESPACES, ...declared];
      expect(
        namespacesUsedBy(
          path,
          path === 'pages/HomePage.tsx' ? NOT_CALLED_ON_HOME : [],
        ).filter((ns) => !available.includes(ns)),
      ).toEqual([]);
    },
  );
});
