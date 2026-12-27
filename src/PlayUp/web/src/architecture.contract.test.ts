import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

/*
 * Dependency direction of the web app (docs/conventions.md):
 * types -> model -> api, queryKeys -> shell, ui.tsx -> pages -> App.
 */

const root = dirname(fileURLToPath(import.meta.url));

/** Folder pairs under pages/structure that still import each other. It may only shrink. */
const KNOWN_STRUCTURE_CYCLES: string[] = [
  'pages/structure <> pages/structure/draw',
  'pages/structure <> pages/structure/fiche',
  'pages/structure <> pages/structure/issues',
  'pages/structure <> pages/structure/schematic',
  'pages/structure/composition <> pages/structure/fiche',
  'pages/structure/composition <> pages/structure/schematic',
  'pages/structure/fiche <> pages/structure/issues',
  'pages/structure/fiche <> pages/structure/matchs',
  'pages/structure/fiche <> pages/structure/resolution',
  'pages/structure/fiche <> pages/structure/schematic',
];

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

const edges: Edge[] = files
  .filter((file) => !isTest(file))
  .flatMap((from) =>
    [...readFileSync(join(root, from), 'utf8').matchAll(IMPORT)].map(
      (match) => {
        const specifier = match[3] ?? match[4];
        const clause = match[2] ?? '';
        const names = (/\{([^}]*)\}/.exec(clause)?.[1] ?? '')
          .split(',')
          .map((name) => name.trim())
          .filter((name) => name && !name.startsWith('type '));
        return {
          from,
          specifier,
          to: target(from, specifier),
          typeOnly: Boolean(match[1]),
          names,
        };
      },
    ),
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

  it('adds no import cycle between Structure folders', () => {
    const folder = (file: string) => dirname(file);
    const links = new Set(
      edges
        .filter(
          (edge) =>
            !edge.typeOnly &&
            within(edge.from, 'pages/structure') &&
            within(edge.to, 'pages/structure') &&
            folder(edge.from) !== folder(edge.to),
        )
        .map((edge) => `${folder(edge.from)}>${folder(edge.to)}`),
    );
    const cycles = [...links]
      .map((link) => link.split('>'))
      .filter(([a, b]) => a < b && links.has(`${b}>${a}`))
      .map(([a, b]) => `${a} <> ${b}`)
      .sort();
    expect(cycles).toEqual(KNOWN_STRUCTURE_CYCLES);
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
