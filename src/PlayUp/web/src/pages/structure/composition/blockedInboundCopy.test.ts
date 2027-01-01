import { describe, expect, it } from 'vitest';
import i18n from '../../../i18n';
import { blockedInboundReasonText } from './blockedInboundCopy';
import type { StructureBlockedInboundReason } from '../../../types';

const codes = [
  'ManualAssignment',
  'DrawOccupant',
  'StaleOtherPathOccupant',
  'OtherPathOccupant',
  'UnknownOccupant',
  'TeamInAnotherSlot',
  'SlotResultChanged',
  'ResultChangedAfterApply',
  'SwissPreviousTeamOccupiesSlot',
  'GroupFull',
  'TeamInAnotherGroup',
  'SourceMatchesIncomplete',
  'SourceCupConflict',
  'DestinationCompleted',
  'SourceCupCompleted',
  'TargetMissing',
] as const;

const corrections = [
  'ReplaceOnSchematic',
  'ReplaceInPlace',
  'ClearManualSlot',
  'RemoveManualGroupMember',
  'ReleaseDrawPlacements',
  'ReleaseIndeterminate',
  'IncreaseGroupCapacity',
  'FinishSourceMatches',
  'CheckSourceRules',
  'None',
] as const;

function reason(
  code: string,
  correction: string,
): StructureBlockedInboundReason {
  return {
    code,
    blockedStageId: 'dest',
    blockedStageName: 'Coupe',
    fixtureIds: [],
    slotKey: 'S1',
    groupId: 'group-a',
    occupantEntryId: 'e1',
    occupantName: 'Nord',
    occupantOrigin: 'Direct',
    occupantSourceName: 'Poules',
    correction,
    drawCancelRequired: correction === 'ReleaseDrawPlacements',
  };
}

describe('blocked inbound copy', () => {
  it.each(['fr', 'en'] as const)(
    'translates every reason and correction in %s',
    async (locale) => {
      await i18n.changeLanguage(locale);
      const t = i18n.getFixedT(locale, 'structure');
      for (const code of codes) {
        const text = blockedInboundReasonText(t, reason(code, 'None'), 'dest');
        expect(text).not.toContain(code);
        expect(text.length).toBeGreaterThan(0);
      }
      for (const correction of corrections) {
        const text = blockedInboundReasonText(
          t,
          reason('ManualAssignment', correction),
          'dest',
        );
        expect(text).not.toContain(correction);
      }
      const remote = blockedInboundReasonText(
        t,
        {
          ...reason('DestinationCompleted', 'None'),
          blockedStageId: 'other',
          blockedStageName: 'Finale',
        },
        'dest',
      );
      expect(remote).toContain('Finale');
    },
  );

  it.each([
    {
      locale: 'fr' as const,
      expected: 'Il reste des matchs à terminer',
    },
    {
      locale: 'en' as const,
      expected: 'Some matches are still to be finished',
    },
  ])(
    'renders SourceMatchesIncomplete once without a blocked-on prefix ($locale)',
    async ({ locale, expected }) => {
      await i18n.changeLanguage(locale);
      const t = i18n.getFixedT(locale, 'structure');
      const text = blockedInboundReasonText(
        t,
        {
          code: 'SourceMatchesIncomplete',
          blockedStageId: 'source-stage',
          blockedStageName: 'Poules',
          fixtureIds: [],
          slotKey: null,
          groupId: null,
          occupantEntryId: null,
          occupantName: null,
          occupantOrigin: null,
          occupantSourceName: 'Poules',
          correction: 'FinishSourceMatches',
          drawCancelRequired: false,
        },
        'destination-stage',
      );
      expect(text).toBe(expected);
    },
  );

  it.each(['fr', 'en'] as const)(
    'uses groupName instead of the groupId GUID for group blocks (%s)',
    async (locale) => {
      await i18n.changeLanguage(locale);
      const t = i18n.getFixedT(locale, 'structure');
      const guid = 'b256f3ec-c165-5044-8b84-13730632cb22';
      const full = blockedInboundReasonText(
        t,
        {
          ...reason('GroupFull', 'None'),
          groupId: guid,
          groupName: 'Groupe A',
        },
        'dest',
      );
      expect(full).toContain('Groupe A');
      expect(full).not.toContain(guid);

      const other = blockedInboundReasonText(
        t,
        {
          ...reason('TeamInAnotherGroup', 'None'),
          groupId: guid,
          groupName: 'Groupe B',
          occupantName: 'Nord',
        },
        'dest',
      );
      expect(other).toContain('Groupe B');
      expect(other).not.toContain(guid);
    },
  );

  it.each([
    {
      locale: 'fr' as const,
      code: 'ManualAssignment',
      correction: 'ClearManualSlot',
      expected:
        'E3 est occupée par Nord, placée à la main. Retirez-la pour pouvoir appliquer.',
    },
    {
      locale: 'en' as const,
      code: 'ManualAssignment',
      correction: 'ClearManualSlot',
      expected:
        'E3 is held by Nord, placed by hand. Remove it to be able to apply.',
    },
    {
      locale: 'fr' as const,
      code: 'GroupFull',
      correction: 'IncreaseGroupCapacity',
      expected: 'Ce groupe est plein. Augmentez la capacité du groupe.',
    },
    {
      locale: 'fr' as const,
      code: 'OtherPathOccupant',
      correction: 'None',
      expected:
        'E3 est déjà occupée par Nord. Aucune correction possible pour le moment.',
    },
    {
      locale: 'en' as const,
      code: 'OtherPathOccupant',
      correction: 'None',
      expected: 'E3 is already held by Nord. No fix is possible for now.',
    },
    {
      locale: 'fr' as const,
      code: 'StaleOtherPathOccupant',
      correction: 'ReplaceOnSchematic',
      expected: 'E3 est occupée par Nord, dont le résultat a changé',
    },
    {
      locale: 'fr' as const,
      code: 'DestinationCompleted',
      correction: 'None',
      expected: 'Coupe est terminée : application impossible',
    },
  ])(
    'names the place and spells out the correction a link cannot show ($locale, $code, $correction)',
    async ({ locale, code, correction, expected }) => {
      await i18n.changeLanguage(locale);
      const t = i18n.getFixedT(locale, 'structure');
      expect(
        blockedInboundReasonText(t, reason(code, correction), 'dest', 'E3'),
      ).toBe(expected);
    },
  );

  it.each(['ManualAssignment', 'SwissPreviousTeamOccupiesSlot'])(
    'only names the phase when %s happens in another phase',
    async (code) => {
      await i18n.changeLanguage('fr');
      const t = i18n.getFixedT('fr', 'structure');
      expect(blockedInboundReasonText(t, reason(code, 'None'), 'source')).toBe(
        'Bloqué par Coupe : 1 équipe bloquée',
      );
    },
  );
});
