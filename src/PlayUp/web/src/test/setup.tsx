import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, beforeAll } from 'vitest';
import i18n, { i18nReady } from '../i18n';
import { I18N_NAMESPACES } from '../i18n/config';
import { designSystemLabelsFromT } from '../i18n/designSystemLabels';
import {
  configureDesignSystemLabels,
  configureLinkRenderer,
  configureThemeStorage,
  getThemeStorageKey,
  resetDesignSystemLabels,
  resetThemeState,
} from '@myclub/design-system';
import { renderRouterLink } from '../playup-ui/routerLink';
import { I18nTestProvider } from './renderWithI18n';

// Same design-system wiring as main.tsx.
configureThemeStorage('playup:theme');
configureLinkRenderer(renderRouterLink);

function syncDesignSystemLabelsFromI18n() {
  configureDesignSystemLabels(
    designSystemLabelsFromT(i18n.getFixedT(null, 'ds')),
  );
}

beforeAll(async () => {
  await i18nReady;
  // Tests render pages without the route loaders that bring their namespaces.
  await i18n.loadNamespaces(I18N_NAMESPACES);
  syncDesignSystemLabelsFromI18n();
});

i18n.on('languageChanged', syncDesignSystemLabelsFromI18n);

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
  resetDesignSystemLabels();
  syncDesignSystemLabelsFromI18n();
  resetThemeState('system');
  document.documentElement.removeAttribute('data-theme');
  document.documentElement.style.colorScheme = '';
  cleanup();
});

if (typeof Element.prototype.scrollIntoView !== 'function') {
  Element.prototype.scrollIntoView = () => undefined;
}
