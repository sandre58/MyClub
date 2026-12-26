import { applyTheme } from './applyTheme';
import type { ResolvedTheme } from './config';
import { resolveTheme } from './resolveTheme';
export {
  PRE_PAINT_DARK_CANVAS,
  createPrePaintThemeInlineScript,
  prePaintDarkFallbackCss,
} from './prePaintThemeSnippet';
import { resolvePreferenceFromStorageKey } from './storage';

type StorageReader = Pick<Storage, 'getItem'>;

const emptyStorage: StorageReader = {
  getItem: () => null,
};

/** Resolved light/dark for an explicit storage key without initTheme(). */
export function resolveThemeFromStorageKey(
  storageKey: string,
  storage: StorageReader = typeof window !== 'undefined'
    ? window.localStorage
    : emptyStorage,
): ResolvedTheme {
  return resolveTheme(resolvePreferenceFromStorageKey(storageKey, storage));
}

/** Programmatic pre-paint apply (tests and tooling). */
export function runPrePaintTheme(storageKey: string): void {
  if (typeof document === 'undefined') {
    return;
  }

  applyTheme(resolveThemeFromStorageKey(storageKey));
}
