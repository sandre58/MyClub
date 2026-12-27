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

/** Product-only markers that belong in Play'Up `playup-ui/`, not the shared package. */
const FORBIDDEN_PRODUCT_VOCABULARY: Array<{
  label: string;
  pattern: RegExp;
  files?: (rel: string) => boolean;
}> = [
  { label: 'pu- class prefix', pattern: /\bpu-[a-z]/ },
  {
    label: 'shell-header__ (product chrome)',
    pattern: /\.shell-header__/,
  },
  { label: 'matches-link', pattern: /\bmatches-link\b/ },
  { label: 'schematic-case-tip', pattern: /\bschematic-case-tip\b/ },
  { label: 'ds-outcome-points', pattern: /\bds-outcome-points\b/ },
  { label: 'ds-placed-hint', pattern: /\bds-placed-hint\b/ },
  {
    label: 'ds-dropdown-button__item-secondary-team',
    pattern: /\bds-dropdown-button__item-secondary-team\b/,
  },
  { label: 'team-crest', pattern: /\bteam-crest\b/ },
  { label: 'ds-chip--win', pattern: /\.ds-chip--win\b/ },
  { label: 'ds-chip--draw', pattern: /\.ds-chip--draw\b/ },
  { label: 'ds-chip--loss', pattern: /\.ds-chip--loss\b/ },
  { label: 'ds-chip-panel--win', pattern: /\.ds-chip-panel--win\b/ },
  { label: 'ds-chip-panel--draw', pattern: /\.ds-chip-panel--draw\b/ },
  { label: 'ds-chip-panel--loss', pattern: /\.ds-chip-panel--loss\b/ },
  {
    label: 'Chip outcome tones',
    pattern: /'win'\s*\|\s*'draw'\s*\|\s*'loss'/,
    files: (rel) => rel === 'components/Chip.tsx',
  },
];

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

function productVocabularyLeaks(): string[] {
  const leaks: string[] = [];
  for (const file of files(root)) {
    if (file.includes('.test.')) continue;
    const rel = relative(root, file).replaceAll('\\', '/');
    const text = readFileSync(file, 'utf8');
    for (const rule of FORBIDDEN_PRODUCT_VOCABULARY) {
      if (rule.files && !rule.files(rel)) continue;
      if (rule.pattern.test(text)) {
        leaks.push(`${rel} (${rule.label})`);
      }
    }
  }
  return leaks;
}

describe('design-system boundary', () => {
  it('imports nothing outside the package except react, lucide-react, test tools (and node: in testing/)', () => {
    expect(violations()).toEqual([]);
  });

  it('carries no product vocabulary in class names', () => {
    expect(productVocabularyLeaks()).toEqual([]);
  });
});
