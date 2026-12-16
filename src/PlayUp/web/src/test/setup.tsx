import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, beforeAll } from 'vitest';
import { i18nReady } from '../i18n';
import {
  configureLinkRenderer,
  configureThemeStorage,
  getThemeStorageKey,
  resetThemeState,
} from '@myclub/design-system';
import { renderRouterLink } from '../playup-ui/routerLink';
import { I18nTestProvider } from './renderWithI18n';

// Same design-system wiring as main.tsx.
configureThemeStorage('playup:theme');
configureLinkRenderer(renderRouterLink);

beforeAll(async () => {
  await i18nReady;
});

if (typeof window.matchMedia !== 'function') {
  window.matchMedia = (query: string) => ({
    matches: false,
    media: query,
    onchange: null,
    addListener: () => {},
    removeListener: () => {},
    addEventListener: () => {},
    removeEventListener: () => {},
    dispatchEvent: () => false,
  });
}

// Global wrapper for plain `render()` in tests (RTL types omit `wrapper` on configure).
configure({
  wrapper: ({ children }: { children: ReactNode }) => (
    <I18nTestProvider>{children}</I18nTestProvider>
  ),
} as Parameters<typeof configure>[0]);

afterEach(() => {
  window.localStorage.removeItem(getThemeStorageKey());
  resetThemeState('system');
  document.documentElement.removeAttribute('data-theme');
  document.documentElement.style.colorScheme = '';
  cleanup();
});

if (typeof Element.prototype.scrollIntoView !== 'function') {
  Element.prototype.scrollIntoView = () => undefined;
}
