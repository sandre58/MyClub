import { afterEach, describe, expect, it, vi } from 'vitest';
import { createPrePaintThemeInlineScript } from './prePaintThemeSnippet';
import { runPrePaintTheme } from './prePaintTheme';

const storageKey = 'playup:theme';

function runInlineScript(script: string, osDark: boolean): void {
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

  new Function(script)();
}

describe('createPrePaintThemeInlineScript', () => {
  afterEach(() => {
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.style.colorScheme = '';
    vi.restoreAllMocks();
    window.localStorage.clear();
  });

  it.each([
    { stored: 'dark', osDark: false },
    { stored: 'light', osDark: true },
    { stored: 'system', osDark: true },
    { stored: 'system', osDark: false },
    { stored: null, osDark: true },
  ] as const)(
    'matches runPrePaintTheme for stored=$stored osDark=$osDark',
    ({ stored, osDark }) => {
      if (stored) {
        window.localStorage.setItem(storageKey, stored);
      } else {
        window.localStorage.removeItem(storageKey);
      }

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

      runPrePaintTheme(storageKey);
      const expectedTheme = document.documentElement.dataset.theme;
      const expectedScheme = document.documentElement.style.colorScheme;

      document.documentElement.removeAttribute('data-theme');
      document.documentElement.style.colorScheme = '';

      runInlineScript(createPrePaintThemeInlineScript(storageKey), osDark);

      expect(document.documentElement.dataset.theme).toBe(expectedTheme);
      expect(document.documentElement.style.colorScheme).toBe(expectedScheme);
    },
  );
});
