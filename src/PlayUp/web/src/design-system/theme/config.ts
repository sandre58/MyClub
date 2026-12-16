/** Product default theme preference when no stored value exists. */
export const DEFAULT_THEME_PREFERENCE = 'system';

let themeStorageKey = 'ds:theme';

/**
 * localStorage key of the theme preference. Each application sets its own
 * (before `initTheme()`) so several apps on one origin do not share it.
 */
export function configureThemeStorage(key: string): void {
  themeStorageKey = key;
}

export function getThemeStorageKey(): string {
  return themeStorageKey;
}

export const THEME_PREFERENCES = ['system', 'light', 'dark'] as const;

export type ThemePreference = (typeof THEME_PREFERENCES)[number];

export const RESOLVED_THEMES = ['light', 'dark'] as const;

export type ResolvedTheme = (typeof RESOLVED_THEMES)[number];

export function isThemePreference(value: string): value is ThemePreference {
  return (THEME_PREFERENCES as readonly string[]).includes(value);
}
