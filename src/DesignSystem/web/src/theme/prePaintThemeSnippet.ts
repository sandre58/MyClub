import { DEFAULT_THEME_PREFERENCE, THEME_PREFERENCES } from './config';

/**
 * Canvas fill before the app stylesheet loads. Must stay aligned with
 * `--primitive-canvas` in palettes/default-dark.css.
 */
export const PRE_PAINT_DARK_CANVAS = 'oklch(22.06% 0.0241 259.29)';

/** Critical dark canvas rules until bundled CSS applies token-backed body paint. */
export function prePaintDarkFallbackCss(): string {
  return `html[data-theme='dark'],html[data-theme='dark'] body{background-color:${PRE_PAINT_DARK_CANVAS};color-scheme:dark}`;
}

/**
 * Blocking inline script for index.html (no modules). Keep in sync with
 * resolveThemeFromStorageKey — covered by prePaintTheme.inline.test.ts.
 */
export function createPrePaintThemeInlineScript(storageKey: string): string {
  const validPreferences = JSON.stringify([...THEME_PREFERENCES]);
  const defaultPreference = JSON.stringify(DEFAULT_THEME_PREFERENCE);
  const key = JSON.stringify(storageKey);

  return (
    `(function(){var p=${defaultPreference};` +
    `try{var s=localStorage.getItem(${key});` +
    `if(s&&${validPreferences}.indexOf(s)!==-1)p=s;}catch(e){}` +
    `var t=p==="light"?"light":p==="dark"?"dark":` +
    `matchMedia("(prefers-color-scheme: dark)").matches?"dark":"light";` +
    `var el=document.documentElement;el.dataset.theme=t;el.style.colorScheme=t;})();`
  );
}
