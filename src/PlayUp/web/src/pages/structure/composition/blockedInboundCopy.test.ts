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
});
