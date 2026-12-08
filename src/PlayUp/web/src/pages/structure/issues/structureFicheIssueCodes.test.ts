import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary, StructureView } from '../../../types';
import { structureFicheIssueCodes } from './structureStagePresentedIssues';

const data = {
  competitionId: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',
  status: 'Running',
  format: { primaryStageId: 'stage' },
  stages: [],
  participants: { entries: [] },
} as unknown as StructureView;

function hub(
  partial: Partial<StructureStageHubSummary>,
): StructureStageHubSummary {
  return {
    stageId: 'stage',
    name: 'Phase',
    status: 'Running',
    teamCount: 4,
    matchCount: 0,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasDrawRules: false,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    formatKind: 'Championship',
    ...partial,
  };
}

describe('structureFicheIssueCodes', () => {
  it('keeps structureIssues for non-cup phases even when presentedIssueCodes differs', () => {
    const stage = hub({
      formatKind: 'Championship',
      structureIssues: ['UnmaterializedConfrontations', 'PopulationShortfall'],
      presentedIssueCodes: [
        'CupExploitationIncompleteEntry',
        'MissingPotRules',
      ],
    });
    expect(structureFicheIssueCodes(data, stage)).toEqual([
      'UnmaterializedConfrontations',
      'PopulationShortfall',
    ]);
  });

  it('appends CupExploitationIncompleteEntry for cup when Host presents it', () => {
    const stage = hub({
      formatKind: 'Cup',
      structureIssues: ['IncompleteEntryRound'],
      presentedIssueCodes: ['CupExploitationIncompleteEntry'],
    });
    expect(structureFicheIssueCodes(data, stage)).toEqual([
      'IncompleteEntryRound',
      'CupExploitationIncompleteEntry',
    ]);
  });

  it('does not duplicate CupExploitationIncompleteEntry when already in structureIssues', () => {
    const stage = hub({
      formatKind: 'Cup',
      structureIssues: ['CupExploitationIncompleteEntry'],
      presentedIssueCodes: ['CupExploitationIncompleteEntry'],
    });
    expect(structureFicheIssueCodes(data, stage)).toEqual([
      'CupExploitationIncompleteEntry',
    ]);
  });
});
