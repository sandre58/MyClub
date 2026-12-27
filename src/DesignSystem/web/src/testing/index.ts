import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

/*
 * Test helpers for design-system consumers (Node only — never import from
 * application code). Apps use them to run the design-system contracts on
 * their own theme and stylesheets.
 */

export * from './paletteContrast';
export {
  FORMS_FOUNDATION_SHEETS,
  readFormsFoundationCss,
} from './readFormsFoundationCss';

/** Dismiss-stack isolation for integration tests (Node / jsdom only). */
export {
  __dismissStackDepthForTests,
  __resetDismissStackForTests,
} from '../dismissStack';

/** Absolute path of the design-system `src/` folder. */
export const designSystemSrc = join(
  dirname(fileURLToPath(import.meta.url)),
  '..',
);

/** Reads a design-system source file, e.g. `palettes/default.css`. */
export function readDesignSystemFile(path: string): string {
  return readFileSync(join(designSystemSrc, path), 'utf8');
}

/** Every `.css` file under `dir`, recursively. */
export function listCssFiles(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) return listCssFiles(path);
    return entry.name.endsWith('.css') ? [path] : [];
  });
}

/** Custom properties declared (`--name:`) in the given CSS files. */
export function declaredCustomProperties(files: string[]): Set<string> {
  const names = new Set<string>();
  for (const file of files) {
    for (const match of readFileSync(file, 'utf8').matchAll(
      /^\s*(--[\w-]+)\s*:/gm,
    )) {
      names.add(match[1]);
    }
  }
  return names;
}
