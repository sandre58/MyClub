export {
  DEFAULT_THEME_PREFERENCE,
  RESOLVED_THEMES,
  THEME_PREFERENCES,
  configureThemeStorage,
  getThemeStorageKey,
  isThemePreference,
  type ResolvedTheme,
  type ThemePreference,
} from './config';
export { applyTheme, subscribeToSystemTheme } from './applyTheme';
export { resolveTheme } from './resolveTheme';
export { getStoredTheme, resolvePreference, setStoredTheme } from './storage';
export {
  getThemePreference,
  initTheme,
  /** Test isolation: forget the in-memory preference between tests. */
  resetThemeState,
  setThemePreference,
} from './setThemePreference';
export { useThemeRoot } from './useThemeRoot';
export { reapplyThemeToDom } from './reapplyThemeToDom';
export {
  PRE_PAINT_DARK_CANVAS,
  createPrePaintThemeInlineScript,
  prePaintDarkFallbackCss,
  resolveThemeFromStorageKey,
  runPrePaintTheme,
} from './prePaintTheme';
export { resolvePreferenceFromStorageKey } from './storage';
