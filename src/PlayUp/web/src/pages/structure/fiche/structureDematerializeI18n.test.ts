import { describe, expect, it } from 'vitest';

import enActions from '../../../i18n/locales/en/actions.json';
import enStructure from '../../../i18n/locales/en/structure.json';
import frActions from '../../../i18n/locales/fr/actions.json';
import frStructure from '../../../i18n/locales/fr/structure.json';

describe('Swiss last-round dematerialize copy', () => {
  it('defines action labels in French and English', () => {
    expect(frActions.DematerializeLastSwissRound).toBe(
      'Retirer le dernier tour produit',
    );
    expect(enActions.DematerializeLastSwissRound).toBe(
      'Remove last produced round',
    );
  });

  it('defines confirm hint copy in French and English', () => {
    expect(frStructure.fiche.dematerialize.hintLastSwissRound).toMatch(
      /dernier tour produit/i,
    );
    expect(frStructure.fiche.dematerialize.hintLastSwissRound).toMatch(
      /ne tire pas au sort/i,
    );
    expect(enStructure.fiche.dematerialize.hintLastSwissRound).toMatch(
      /last produced Swiss round/i,
    );
  });
});

describe('Swiss generate round action label', () => {
  it('uses a short round index label in French and English', () => {
    expect(frActions.GenerateNextRound).toBe(
      'Générer le tour {{roundIndex}} / {{plannedRounds}}',
    );
    expect(frActions.GenerateNextRound).not.toMatch(/système suisse/i);
    expect(enActions.GenerateNextRound).toBe(
      'Generate round {{roundIndex}} / {{plannedRounds}}',
    );
  });
});
