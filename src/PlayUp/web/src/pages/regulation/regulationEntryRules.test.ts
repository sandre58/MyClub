import { describe, expect, it } from 'vitest';
import {
  DEFAULT_MAXIMUM_TEAMS,
  MAX_COMPETITION_TEAMS,
} from './regulationEntryRules';

describe('regulationEntryRules', () => {
  it('exposes 256 as the competition team cap', () => {
    expect(MAX_COMPETITION_TEAMS).toBe(256);
    expect(DEFAULT_MAXIMUM_TEAMS).toBe(256);
  });
});
