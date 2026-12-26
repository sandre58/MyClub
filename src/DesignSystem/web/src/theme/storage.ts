import {
  DEFAULT_THEME_PREFERENCE,
  getThemeStorageKey,
  isThemePreference,
  type ThemePreference,
} from './config';

type StorageReader = Pick<Storage, 'getItem'>;

const noopStorage: StorageReader = {
  getItem: () => null,
};

function readStoredThemeFromKey(
  storageKey: string,
  storage: StorageReader = typeof window !== 'undefined'
    ? window.localStorage
    : noopStorage,
): ThemePreference | null {
  try {
    const stored = storage.getItem(storageKey);
    if (stored && isThemePreference(stored)) {
      return stored;
    }
  } catch {
    // private mode / blocked storage — fall through
  }

  return null;
}

function readStoredTheme(): ThemePreference | null {
  if (typeof window === 'undefined') {
    return null;
  }

  return readStoredThemeFromKey(getThemeStorageKey());
}

export function getStoredTheme(): ThemePreference | null {
  return readStoredTheme();
}

export function setStoredTheme(preference: ThemePreference): void {
  if (typeof window === 'undefined') {
    return;
  }

  try {
    window.localStorage.setItem(getThemeStorageKey(), preference);
  } catch {
    // ignore quota / private mode
  }
}

/** Stored preference or product default (`system`). */
export function resolvePreference(): ThemePreference {
  return readStoredTheme() ?? DEFAULT_THEME_PREFERENCE;
}

/** Stored preference for an explicit key (pre-configureThemeStorage bootstrap). */
export function resolvePreferenceFromStorageKey(
  storageKey: string,
  storage: StorageReader = typeof window !== 'undefined'
    ? window.localStorage
    : noopStorage,
): ThemePreference {
  return (
    readStoredThemeFromKey(storageKey, storage) ?? DEFAULT_THEME_PREFERENCE
  );
}
