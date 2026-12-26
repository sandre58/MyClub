import { readFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PRE_PAINT_DARK_CANVAS } from './prePaintThemeSnippet';
import {
  resolveThemeFromStorageKey,
  runPrePaintTheme,
} from './prePaintTheme';

const storageKey = 'playup:theme';

function memoryStorage(initial: Record<string, string> = {}): Storage {
  const map = new Map(Object.entries(initial));
  return {
    get length() {
      return map.size;
    },
    clear: () => map.clear(),
    getItem: (key) => map.get(key) ?? null,
    key: (index) => [...map.keys()][index] ?? null,
    removeItem: (key) => {
      map.delete(key);
    },
    setItem: (key, value) => {
      map.set(key, value);
    },
  };
}

describe('prePaintTheme', () => {
  afterEach(() => {
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.style.colorScheme = '';
    vi.restoreAllMocks();
    window.localStorage.removeItem(storageKey);
  });

  it('aligns PRE_PAINT_DARK_CANVAS with default-dark primitive canvas', () => {
    const palettePath = path.join(
      path.dirname(fileURLToPath(import.meta.url)),
      '../palettes/default-dark.css',
    );
    const css = readFileSync(palettePath, 'utf8');
    const match = css.match(/--primitive-canvas:\s*(oklch\([^)]+\));/);
    expect(match?.[1]).toBe(PRE_PAINT_DARK_CANVAS);
  });

  it.each([
    { stored: 'dark', osDark: false, expected: 'dark' },
    { stored: 'light', osDark: true, expected: 'light' },
    { stored: null, osDark: true, expected: 'dark' },
    { stored: null, osDark: false, expected: 'light' },
    { stored: 'sepia', osDark: true, expected: 'dark' },
  ] as const)(
    'resolveThemeFromStorageKey stored=$stored osDark=$osDark → $expected',
    ({ stored, osDark, expected }) => {
      vi.spyOn(window, 'matchMedia').mockReturnValue({
        matches: osDark,
        media: '(prefers-color-scheme: dark)',
        onchange: null,
        addListener: () => {},
        removeListener: () => {},
        addEventListener: () => {},
        removeEventListener: () => {},
        dispatchEvent: () => false,
      } as MediaQueryList);

      const storage = memoryStorage(
        stored != null ? { [storageKey]: stored } : {},
      );
      expect(resolveThemeFromStorageKey(storageKey, storage)).toBe(expected);
    },
  );

  it('runPrePaintTheme stamps the document before initTheme', () => {
    window.localStorage.setItem(storageKey, 'dark');
    runPrePaintTheme(storageKey);
    expect(document.documentElement.dataset.theme).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
  });
});
