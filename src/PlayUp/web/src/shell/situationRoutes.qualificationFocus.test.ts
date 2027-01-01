import { describe, expect, it } from 'vitest';
import { situationHref } from './situationRoutes';
import type { OverviewSituation } from '../types';

const sources = [
  'QualificationPending',
  'QualificationConflict',
  'ProgressionPending',
  'ProgressionConflict',
] as const;

const destinations = [
  {
    targetType: 'Slot',
    targetId: 'dest-stage:place-1',
    params: { destinationStageId: 'dest-stage' },
  },
  {
    targetType: 'Group',
    targetId: 'dest-stage:group-1',
    params: { destinationStageId: 'dest-stage' },
  },
  { targetType: 'Form', targetId: 'dest-stage', params: {} },
  { targetType: 'Stage', targetId: 'dest-stage', params: {} },
] as const;

function situation(
  source: (typeof sources)[number],
  destination: (typeof destinations)[number],
  fromOverview: boolean,
): OverviewSituation {
  return {
    source,
    nature: 'Blocking',
    targetType: destination.targetType,
    targetId: destination.targetId,
    matchId: null,
    actionable: true,
    actionCode: source.startsWith('Qualification')
      ? 'ApplyQualification'
      : 'ApplyProgression',
    impactCode: 'BlocksProgression',
    params: fromOverview
      ? { ...destination.params, stageId: 'dest-stage' }
      : { ...destination.params },
    problem: null,
  };
}

describe('qualification and progression attention links', () => {
  it.each(
    sources.flatMap((source) =>
      destinations.flatMap((destination) =>
        [false, true].map((fromOverview) => ({
          source,
          destination,
          fromOverview,
        })),
      ),
    ),
  )(
    'opens $source on $destination.targetType without an edit section',
    ({ source, destination, fromOverview }) => {
      const href = situationHref(
        situation(source, destination, fromOverview),
        'comp-1',
      );
      expect(href).toBe(
        '/competitions/comp-1/structure?stage=dest-stage&focus=composition-qualifiers',
      );
      expect(href).not.toContain('section=');
    },
  );

  it('keeps ResolutionPerime on tile-places', () => {
    expect(
      situationHref(
        {
          source: 'ResolutionPerime',
          nature: 'Warning',
          targetType: 'Slot',
          targetId: 'stage-d:Tete',
          matchId: null,
          actionable: true,
          actionCode: 'ConfigureStructure',
          impactCode: null,
          params: { stageId: 'stage-d', slotKey: 'Tete' },
          problem: null,
        },
        'comp-1',
      ),
    ).toBe(
      '/competitions/comp-1/structure?stage=stage-d&focus=tile-places&slot=Tete',
    );
  });

  it('keeps cup fixture alerts on the match route', () => {
    expect(
      situationHref(
        {
          source: 'ProgressionPending',
          nature: 'Blocking',
          targetType: 'Fixture',
          targetId: 'fixture-id',
          matchId: 'match-id',
          actionable: true,
          actionCode: 'ApplyProgression',
          impactCode: 'BlocksProgression',
          params: {},
          problem: null,
        },
        'comp-1',
      ),
    ).toBe('/matches/match-id');
  });
});
