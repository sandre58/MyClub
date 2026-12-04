import { describe, expect, it } from 'vitest';

import i18n, { i18nReady } from './index';

describe('i18n returnEmptyString', () => {
  it('returns an empty string for intentionally blank translation values', async () => {
    await i18nReady;

    const key = 'lifecycle.state.Completed.detail';

    expect(i18n.t(key, { ns: 'structure', lng: 'fr' })).toBe('');
    expect(i18n.t(key, { ns: 'structure', lng: 'en' })).toBe('');
    expect(i18n.t(key, { ns: 'structure', lng: 'fr' })).not.toBe(key);
  });
});
