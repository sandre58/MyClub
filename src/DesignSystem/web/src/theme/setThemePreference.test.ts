import { afterEach, describe, expect, it, vi } from 'vitest';
import { getThemeStorageKey } from './config';
import {
  getThemePreference,
  resetThemeState,
  setThemePreference,
} from './setThemePreference';

describe('setThemePreference', () => {
  afterEach(() => {
    window.localStorage.removeItem(getThemeStorageKey());
    resetThemeState('system');
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.style.colorScheme = '';
    vi.restoreAllMocks();
  });

  it('applies dark theme and stores preference', () => {
    setThemePreference('dark');

    expect(getThemePreference()).toBe('dark');
    expect(window.localStorage.getItem(getThemeStorageKey())).toBe('dark');
    expect(document.documentElement.dataset.theme).toBe('dark');
  });

  it('reacts to OS changes only when preference is system', () => {
    let changeHandler: EventListener | null = null;

    vi.spyOn(window, 'matchMedia').mockReturnValue({
      matches: false,
      media: '(prefers-color-scheme: dark)',
      onchange: null,
      addListener: () => {},
      removeListener: () => {},
      addEventListener: (_event: string, handler: EventListener) => {
        changeHandler = handler;
      },
      removeEventListener: () => {
        changeHandler = null;
      },
      dispatchEvent: () => false,
    } as MediaQueryList);

    setThemePreference('system');
    expect(document.documentElement.dataset.theme).toBe('light');

    vi.spyOn(window, 'matchMedia').mockReturnValue({
      matches: true,
      media: '(prefers-color-scheme: dark)',
      onchange: null,
      addListener: () => {},
      removeListener: () => {},
      addEventListener: (_event: string, handler: EventListener) => {
        changeHandler = handler;
      },
      removeEventListener: () => {
        changeHandler = null;
      },
      dispatchEvent: () => false,
    } as MediaQueryList);

    (changeHandler as EventListener | null)?.(new Event('change'));
    expect(document.documentElement.dataset.theme).toBe('dark');

    setThemePreference('light');
    (changeHandler as EventListener | null)?.(new Event('change'));
    expect(document.documentElement.dataset.theme).toBe('light');
  });
});
