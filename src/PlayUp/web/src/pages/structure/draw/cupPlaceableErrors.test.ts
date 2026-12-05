import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import { apiErrorLabel } from '../../../i18n/apiErrorLabel';
import { ApiError } from '../../../api';

const CUP_BEYOND_FR =
  'Cette place est en dehors du 1er tour de l’arbre — affectez uniquement les places d’entrée.';

describe('Stage.CupBeyondEntryRoundSlot copy (F3)', () => {
  it('maps the existing FR and EN errors namespace strings', async () => {
    const error = new ApiError(
      409,
      'Conflict',
      'detail',
      'Stage.CupBeyondEntryRoundSlot',
    );
    expect(apiErrorLabel(error)).toBe(CUP_BEYOND_FR);
    await i18n.changeLanguage('en');
    expect(apiErrorLabel(error)).toBe(
      'This slot is outside the cup entry round — assign entry-round places only.',
    );
    await i18n.changeLanguage('fr');
  });
});
