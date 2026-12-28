import { beforeAll, describe, expect, it, vi } from 'vitest';

import { BOOT_NAMESPACES, I18N_NAMESPACES } from './config';

describe('i18n lazy locale loading', () => {
  let i18n: (typeof import('./index'))['default'];

  beforeAll(async () => {
    // The test setup loads every namespace: start over from the app's own init.
    vi.resetModules();
    const app = await import('./index');
    await app.i18nReady;
    i18n = app.default;
  });

  it('loads only the boot namespaces of the active locale', () => {
    expect(i18n.language).toBe('fr');
    for (const ns of I18N_NAMESPACES) {
      expect(i18n.hasResourceBundle('fr', ns)).toBe(
        BOOT_NAMESPACES.includes(ns),
      );
      expect(i18n.hasResourceBundle('en', ns)).toBe(false);
    }
  });

  it('loads a page namespace on request', async () => {
    await i18n.loadNamespaces(['structure']);
    expect(i18n.hasResourceBundle('fr', 'structure')).toBe(true);
    expect(i18n.hasResourceBundle('en', 'structure')).toBe(false);
  });

  it('brings loaded page namespaces to a new language', async () => {
    await i18n.loadNamespaces(['structure']);
    await i18n.changeLanguage('en');
    expect(i18n.hasResourceBundle('en', 'structure')).toBe(true);
    await i18n.changeLanguage('fr');
  });
});
