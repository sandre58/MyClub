import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

/*
 * The design system is shared by several applications: it must not depend on
 * any of them. Only relative imports inside design-system/ and these packages
 * are allowed.
 */

const root = dirname(fileURLToPath(import.meta.url));

const ALLOWED_PACKAGES = [
  'react',
  'react-dom',
  'lucide-react',
  'vitest',
  '@testing-library/',
];
const SPECIFIER =
  /(?:\bfrom\s*|\bimport\s*\(\s*|\bimport\s+|@import\s+|vi\.mock\(\s*)['"]([^'"]+)['"]/g;

function files(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) return files(path);
    return /\.(tsx?|css)$/.test(entry.name) ? [path] : [];
  });
}

function violations(): string[] {
  const found: string[] = [];
  for (const file of files(root)) {
    const text = readFileSync(file, 'utf8');
    for (const match of text.matchAll(SPECIFIER)) {
      const spec = match[1];
      const rel = relative(root, file).replaceAll('\\', '/');
      if (spec.startsWith('.')) {
        const target = relative(root, join(dirname(file), spec));
        if (target.startsWith('..')) found.push(`${rel} → ${spec}`);
      } else if (spec.startsWith('node:')) {
        if (!rel.includes('.test.') && !rel.startsWith('testing/'))
          found.push(`${rel} → ${spec}`);
      } else if (
        !ALLOWED_PACKAGES.some((pkg) => spec === pkg || spec.startsWith(pkg))
      ) {
        found.push(`${rel} → ${spec}`);
      }
    }
  }
  return found;
}

describe('design-system boundary', () => {
  it('imports nothing outside the package except react, lucide-react, test tools (and node: in testing/)', () => {
    expect(violations()).toEqual([]);
  });

  it('carries no product vocabulary in class names', () => {
    const leaks = files(root)
      .filter((file) => !file.includes('.test.'))
      .flatMap((file) =>
        [...readFileSync(file, 'utf8').matchAll(/\bpu-[a-z]/g)].map(() =>
          relative(root, file),
        ),
      );
    expect(leaks).toEqual([]);
  });
});
