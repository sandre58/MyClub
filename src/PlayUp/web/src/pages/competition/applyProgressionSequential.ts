import { applyProgressionOutcome, ApiError } from '../../api';
import i18n from '../../i18n';
import { apiErrorLabel } from '../../i18n/apiErrorLabel';

/** Applies progression for each fixture in order; stops after partial success. */
export async function applyProgressionFixturesSequential(
  stageId: string,
  fixtureIds: readonly string[],
): Promise<void> {
  let applied = 0;
  for (const nextFixtureId of fixtureIds) {
    try {
      await applyProgressionOutcome(stageId, nextFixtureId);
      applied += 1;
    } catch (error) {
      if (applied === 0) {
        throw error;
      }
      const reason =
        error instanceof ApiError
          ? (apiErrorLabel(error) ?? error.message)
          : error instanceof Error
            ? error.message
            : String(error);
      throw new Error(
        i18n.t('progressionPartialFailure', {
          ns: 'actions',
          applied,
          reason,
        }),
      );
    }
  }
}
