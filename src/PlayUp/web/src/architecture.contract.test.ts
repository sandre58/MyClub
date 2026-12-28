import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

/*
 * Dependency direction of the web app (docs/conventions.md):
 * types -> model -> api, queryKeys -> shell, ui.tsx -> pages -> App.
 */

const root = dirname(fileURLToPath(import.meta.url));

function sources(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) return sources(path);
    return /\.tsx?$/.test(entry.name) ? [relative(root, path)] : [];
  });
}

const files = sources(root);
const isTest = (file: string) =>
  /\.test\.|fixtures?\b|Fixtures?\.|testPayloads|^test\//i.test(file);

const IMPORT =
  /^(?:import|export)\s+(type\s+)?([^;'"]*?\sfrom\s+)?['"]([^'"]+)['"]|\bimport\(\s*['"]([^'"]+)['"]/gm;

type Edge = {
  from: string;
  specifier: string;
  /** Path under src, or the package name. */
  to: string;
  typeOnly: boolean;
  names: string[];
};

function target(file: string, specifier: string): string {
  if (!specifier.startsWith('.')) return specifier;
  const base = resolve(root, dirname(file), specifier);
  const found = ['', '.ts', '.tsx', '/index.ts', '/index.tsx']
    .map((suffix) => base + suffix)
    .find((path) => existsSync(path) && statSync(path).isFile());
  return relative(root, found ?? base);
}

/** A quote or a semicolon in a comment would hide the import around it. */
const withoutComments = (source: string) =>
  source.replace(/\/\*[\s\S]*?\*\/|^\s*\/\/.*$|(?<=[,{]\s*)\/\/.*$/gm, '');

const edges: Edge[] = files
  .filter((file) => !isTest(file))
  .flatMap((from) =>
    [
      ...withoutComments(readFileSync(join(root, from), 'utf8')).matchAll(
        IMPORT,
      ),
    ].map((match) => {
      const specifier = match[3] ?? match[4];
      const clause = match[2] ?? '';
      const defaultName = /^\s*(\*\s+as\s+)?[A-Za-z_$][\w$]*/.exec(clause)?.[0];
      const names = (/\{([^}]*)\}/.exec(clause)?.[1] ?? '')
        .split(',')
        .concat(defaultName ?? [])
        .map((name) => name.trim())
        .filter((name) => name && !name.startsWith('type '));
      return {
        from,
        specifier,
        to: target(from, specifier),
        typeOnly: Boolean(match[1]),
        names,
      };
    }),
  );

const describeEdge = (edge: Edge) => `${edge.from} -> ${edge.specifier}`;
const within = (path: string, ...areas: string[]) =>
  areas.some((area) => path === area || path.startsWith(`${area}/`));

describe('web architecture', () => {
  it('keeps the model free of UI, server state and pages', () => {
    const offenders = edges
      .filter((edge) => within(edge.from, 'model'))
      .filter((edge) => {
        const local = edge.specifier.startsWith('.');
        if (local && within(edge.to, 'pages', 'shell')) return true;
        if (edge.typeOnly) return false;
        if (!local) return edge.to !== 'i18next';
        if (within(edge.to, 'model', 'types', 'types.ts', 'i18n')) return false;
        // From the HTTP layer the model reads errors and constants, never calls.
        return !(
          within(edge.to, 'api', 'api.ts') &&
          edge.names.length > 0 &&
          edge.names.every((name) => /^(ApiError|[A-Z0-9_]+)$/.test(name))
        );
      })
      .map(describeEdge);
    expect(offenders).toEqual([]);
  });

  it('keeps everything below the pages independent of them', () => {
    const offenders = edges
      .filter((edge) =>
        within(
          edge.from,
          'model',
          'types',
          'types.ts',
          'api',
          'api.ts',
          'queryKeys.ts',
          'i18n',
          'playup-ui',
          'layout',
          'app-theme',
          'shell',
          'ui.tsx',
        ),
      )
      .filter((edge) => within(edge.to, 'pages'))
      .map(describeEdge);
    expect(offenders).toEqual([]);
  });

  it('keeps the HTTP layer and the types below the shell', () => {
    const offenders = edges
      .filter(
        (edge) =>
          (within(edge.from, 'types', 'types.ts', 'api', 'api.ts') &&
            within(edge.to, 'shell', 'ui.tsx')) ||
          (within(edge.from, 'types', 'types.ts') &&
            within(edge.to, 'model', 'api', 'api.ts')),
      )
      .map(describeEdge);
    expect(offenders).toEqual([]);
  });

  const structureImports = edges.filter(
    (edge) =>
      !edge.typeOnly &&
      /\.tsx?$/.test(edge.to) &&
      within(edge.from, 'pages/structure') &&
      within(edge.to, 'pages/structure'),
  );

  it('layers Structure: shared, features, fiche, page', () => {
    const layer = (file: string) => {
      const folder = dirname(file);
      if (folder === 'pages/structure') return 3;
      if (folder === 'pages/structure/fiche') return 2;
      return folder === 'pages/structure/shared' ? 0 : 1;
    };
    const offenders = structureImports
      .filter((edge) => layer(edge.from) < layer(edge.to))
      .map(describeEdge);
    expect(offenders).toEqual([]);
  });

  it('has no import cycle between Structure folders', () => {
    const links = new Map<string, Set<string>>();
    for (const edge of structureImports) {
      const [from, to] = [dirname(edge.from), dirname(edge.to)];
      if (from === to) continue;
      links.set(from, (links.get(from) ?? new Set()).add(to));
    }
    const reaches = (from: string, to: string, seen: Set<string>): boolean =>
      [...(links.get(from) ?? [])].some((next) => {
        if (next === to) return true;
        if (seen.has(next)) return false;
        seen.add(next);
        return reaches(next, to, seen);
      });
    const cyclic = [...links.keys()].filter((folder) =>
      reaches(folder, folder, new Set()),
    );
    expect(cyclic).toEqual([]);
  });

  it('mocks only modules that exist', () => {
    const offenders = files.flatMap((file) =>
      [
        ...readFileSync(join(root, file), 'utf8').matchAll(
          /vi\.mock\(\s*['"](\.[^'"]+)['"]/g,
        ),
      ]
        .filter(
          ([, specifier]) => !existsSync(join(root, target(file, specifier))),
        )
        .map(([, specifier]) => `${file} -> ${specifier}`),
    );
    expect(offenders).toEqual([]);
  });
});
