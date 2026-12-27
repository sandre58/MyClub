/** Product default locale — used when no stored preference and no en-* browser language. */
export const DEFAULT_LOCALE = 'fr';

export const FALLBACK_LOCALE = 'fr';

export const SUPPORTED_LOCALES = ['fr', 'en'] as const;

export type SupportedLocale = (typeof SUPPORTED_LOCALES)[number];

export const LOCALE_STORAGE_KEY = 'playup:locale';

/**
 * Registered namespaces. Prefer extending these over inventing ad-hoc strings.
 */
export const I18N_NAMESPACES = [
  'ds',
  'common',
  'shell',
  'enums',
  'actions',
  'overview',
  'matches',
  'draw',
  'structure',
  'teams',
  'regulation',
  'home',
  'competitions',
  'classements',
  'errors',
] as const;

type Namespace = (typeof I18N_NAMESPACES)[number];

/**
 * Loaded before the first render: shared copy, the shell and the Home page.
 * Every other namespace loads with the page that needs it (`App.tsx`).
 */
export const BOOT_NAMESPACES: readonly Namespace[] = [
  'ds',
  'common',
  'shell',
  'enums',
  'errors',
  'home',
  'competitions',
];

export function isSupportedLocale(value: string): value is SupportedLocale {
  return (SUPPORTED_LOCALES as readonly string[]).includes(value);
}
