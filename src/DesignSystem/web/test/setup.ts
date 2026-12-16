import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';
import { getThemeStorageKey } from '../src/theme/config';
import { resetThemeState } from '../src/theme/setThemePreference';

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

if (typeof Element.prototype.scrollIntoView !== 'function') {
  Element.prototype.scrollIntoView = () => undefined;
}

afterEach(() => {
  window.localStorage.removeItem(getThemeStorageKey());
  resetThemeState('system');
  document.documentElement.removeAttribute('data-theme');
  document.documentElement.style.colorScheme = '';
  cleanup();
});
