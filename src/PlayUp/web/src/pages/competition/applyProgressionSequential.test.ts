import { beforeEach, describe, expect, it, vi } from 'vitest';
import '../../i18n';
import { ApiError } from '../../api';
import { applyProgressionFixturesSequential } from './applyProgressionSequential';

const applyProgressionOutcome = vi.fn();

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    applyProgressionOutcome: (...args: unknown[]) =>
      applyProgressionOutcome(...args),
  };
});

describe('applyProgressionFixturesSequential', () => {
  beforeEach(() => {
    applyProgressionOutcome.mockReset();
  });

  it('uses translated ApiError copy on partial failure', async () => {
    applyProgressionOutcome
      .mockResolvedValueOnce(undefined)
      .mockRejectedValueOnce(
        new ApiError(
          409,
          'Progression already applied',
          undefined,
          'Application.ProgressionAlreadyApplied',
        ),
      );
    await expect(
      applyProgressionFixturesSequential('stage-1', ['fx-1', 'fx-2']),
    ).rejects.toThrow(/Échec suivant : La progression a déjà été appliquée/);
  });
});
