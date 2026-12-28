import { afterEach, describe, expect, it, vi } from 'vitest';

import { resolveInitialLocale } from './resolveLocale';

function browserLanguages(languages: string[]) {
  vi.stubEnv('MODE', 'production');
  vi.spyOn(window.navigator, 'languages', 'get').mockReturnValue(languages);
}

describe('resolveInitialLocale from the browser', () => {
  afterEach(() => {
    vi.unstubAllEnvs();
    vi.restoreAllMocks();
  });

  it.each([
    [['fr-FR', 'fr', 'en-US', 'en'], 'fr'],
    [['en-GB', 'fr-FR'], 'en'],
    [['de-DE', 'en-US'], 'en'],
    [['de-DE'], 'fr'],
  ])('%j → %s', (languages, expected) => {
    browserLanguages(languages);
    expect(resolveInitialLocale()).toBe(expected);
  });
});
