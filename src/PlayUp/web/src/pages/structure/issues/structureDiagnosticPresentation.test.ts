import { describe, expect, it } from 'vitest';
import {
  countStructureIssuesByFamily,
  isSlotFeedAwaitingDraw,
  projectPresentedIssueCodes,
  projectPresentedStageIssueCodes,
  structureDiagnosticMeta,
  structureDiagnosticTile,
  structureDiagnosticTitleKey,
  structureDiagnosticTone,
  structureIssueBannersForTile,
  structureIssuesForTile,
} from './structureDiagnosticPresentation';
import type { StructureStageHubSummary } from '../../../types';

function stage(
  partial: Partial<StructureStageHubSummary> &
    Pick<StructureStageHubSummary, 'stageId' | 'name'>,
): StructureStageHubSummary {
  return {
    status: 'Draft',
    teamCount: 0,
    matchCount: 0,
    groupCount: 2,
    roundCount: 0,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasStandingRules: true,
    hasDrawRules: false,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    formatKind: 'Groups',
    groupCapacities: [4, 4, 4, 4],
    compositionCapacity: 8,
    affectationEntryCount: 0,
    ...partial,
  };
}

describe('structureDiagnosticPresentation', () => {
  it('maps SlotFeedMissing as attention in Draft and danger when Ready', () => {
    expect(
      structureDiagnosticTone('SlotFeedMissing', { stageStatus: 'Draft' }),
    ).toBe('attention');
    expect(
      structureDiagnosticTone('SlotFeedMissing', { stageStatus: 'Ready' }),
    ).toBe('danger');
    expect(structureDiagnosticTile('SlotFeedMissing')).toBe('places');
  });

  it('silences SlotFeedMissing when draw is engaged (presentation only)', () => {
    const withDraw = stage({
      stageId: 'a',
      name: 'Poules',
      hasDrawRules: true,
      drawExecutionBadge: 'ToLaunch',
      structureIssues: ['SlotFeedMissing', 'CycleDetected'],
    });
    expect(isSlotFeedAwaitingDraw(withDraw)).toBe(true);
    expect(
      projectPresentedStageIssueCodes(
        ['SlotFeedMissing', 'CycleDetected'],
        withDraw,
      ),
    ).toEqual(['CycleDetected']);
    expect(
      structureIssueBannersForTile(['SlotFeedMissing'], 'places', {
        silenceSlotFeedMissing: true,
      }),
    ).toEqual([]);
  });

  it('silences NonRootUnfed when PopulationShortfall is already presented', () => {
    const stage = {
      stageId: 'a',
      name: 'Quarts',
      hasDrawRules: false,
      structureIssues: [],
    };
    expect(
      projectPresentedStageIssueCodes(
        ['NonRootUnfed', 'PopulationShortfall', 'SlotFeedMissing'],
        stage,
      ),
    ).toEqual(['PopulationShortfall', 'SlotFeedMissing']);
    expect(projectPresentedStageIssueCodes(['NonRootUnfed'], stage)).toEqual([
      'NonRootUnfed',
    ]);
  });

  it('silences GroupsNotReady until draw is applied', () => {
    const awaitingApply = stage({
      stageId: 'a',
      name: 'Poules',
      hasDrawRules: true,
      drawExecutionBadge: 'ToApply',
      structureIssues: ['GroupsNotReady'],
    });
    expect(
      projectPresentedStageIssueCodes(['GroupsNotReady'], awaitingApply),
    ).toEqual([]);
    const applied = stage({
      stageId: 'b',
      name: 'Poules',
      hasDrawRules: true,
      drawExecutionBadge: 'Applied',
      structureIssues: ['GroupsNotReady'],
    });
    expect(
      projectPresentedStageIssueCodes(['GroupsNotReady'], applied),
    ).toEqual(['GroupsNotReady']);
  });

  it('keeps SlotFeedMissing when there is no draw', () => {
    const noDraw = stage({
      stageId: 'a',
      name: 'Poules',
      hasDrawRules: false,
      structureIssues: ['SlotFeedMissing'],
    });
    expect(
      projectPresentedStageIssueCodes(['SlotFeedMissing'], noDraw),
    ).toEqual(['SlotFeedMissing']);
  });

  it('merges RESULT for banners and presented counts', () => {
    expect(
      projectPresentedIssueCodes([
        'AuthoredAwardUnreachable',
        'ExpectedRankUnreachable',
      ]),
    ).toEqual(['AuthoredAwardUnreachable']);
    expect(countStructureIssuesByFamily(['AuthoredAwardUnreachable'])).toEqual({
      graph: 0,
      feed: 0,
      capacity: 0,
      execution: 0,
      result: 1,
    });
  });

  it('keeps AuthoredAward title on path reachability (not Places N)', () => {
    expect(structureDiagnosticTitleKey('AuthoredAwardUnreachable')).toBe(
      'graph.issues.AuthoredAwardUnreachable',
    );
    expect(
      structureDiagnosticTone('AuthoredAwardUnreachable', {
        formatKind: 'Cup',
      }),
    ).toBe('danger');
    expect(
      structureDiagnosticTone('AuthoredAwardUnreachable', {
        formatKind: 'Championship',
      }),
    ).toBe('attention');
    expect(structureDiagnosticTone('PopulationShortfall')).toBe('attention');
  });

  it('keeps OverCapacity and SlotFeedMissing on distinct tiles', () => {
    const codes = ['OverCapacityEdge', 'SlotFeedMissing'];
    expect(structureIssuesForTile(codes, 'capacity')).toEqual([
      'OverCapacityEdge',
    ]);
    expect(structureIssuesForTile(codes, 'places')).toEqual([
      'SlotFeedMissing',
    ]);
  });

  it('surfaces OverExtraction on Sorties (capacity family, exits tile)', () => {
    expect(structureDiagnosticTile('OverExtraction')).toBe('exits');
    expect(countStructureIssuesByFamily(['OverExtraction']).capacity).toBe(1);
  });

  it('routes DuplicateProgressionRoundOutcome to Sorties as blocking danger', () => {
    expect(structureDiagnosticTile('DuplicateProgressionRoundOutcome')).toBe(
      'exits',
    );
    expect(
      structureDiagnosticTitleKey('DuplicateProgressionRoundOutcome'),
    ).toBe('graph.issues.DuplicateProgressionRoundOutcome');
    expect(
      structureDiagnosticTone('DuplicateProgressionRoundOutcome', {
        stageStatus: 'Draft',
      }),
    ).toBe('danger');
    expect(
      structureIssuesForTile(['DuplicateProgressionRoundOutcome'], 'exits'),
    ).toEqual(['DuplicateProgressionRoundOutcome']);
    expect(
      structureIssueBannersForTile(
        ['DuplicateProgressionRoundOutcome'],
        'exits',
      ),
    ).toEqual(['DuplicateProgressionRoundOutcome']);
  });

  it('surfaces CupExploitationIncompleteEntry on the confrontation tile after catalog re-entry', () => {
    const code = 'CupExploitationIncompleteEntry';
    const meta = structureDiagnosticMeta(code);
    expect(meta).toEqual({
      family: 'execution',
      tile: 'confrontation',
      cta: 'places',
      tone: 'danger',
      titleKey: 'graph.issues.CupExploitationIncompleteEntry',
    });
    expect(structureIssueBannersForTile([code], 'confrontation')).toEqual([
      code,
    ]);
    expect(countStructureIssuesByFamily([code]).execution).toBe(1);
  });
});
