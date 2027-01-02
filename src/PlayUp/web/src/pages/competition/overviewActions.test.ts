import { describe, expect, it, vi } from 'vitest';
import {
  overviewActionKey,
  resolveOverviewActionIntent,
} from './overviewActions';
import {
  applyProgressionOutcome,
  materializeCupFromOccupiedSlots,
} from '../../api';
import { overviewIds, overviewView } from '../../test/overviewFixtures';
import { situationHref } from '../../shell/situationRoutes';

const { competitionId, stageId, drawId, matchId } = overviewIds;

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    applyProgressionOutcome: vi.fn(),
    materializeCupFromOccupiedSlots: vi.fn(),
  };
});

describe('resolveOverviewActionIntent', () => {
  it('executes PrepareStage when stageId is provided by the Read', () => {
    const view = overviewView();
    const intent = resolveOverviewActionIntent(
      { code: 'PrepareStage', guaranteed: false, stageId },
      view,
    );
    expect(intent.kind).toBe('execute');
  });

  it('executes PrepareCompetition as a bodyless Host command', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'PrepareCompetition', guaranteed: false },
      overviewView(),
    );
    expect(intent.kind).toBe('execute');
  });

  it('executes StartCompetition as a bodyless Host command', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'StartCompetition', guaranteed: false },
      overviewView(),
    );
    expect(intent.kind).toBe('execute');
  });

  it('executes SuspendCompetition as a bodyless Host command', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'SuspendCompetition', guaranteed: false },
      overviewView(),
    );
    expect(intent.kind).toBe('execute');
  });

  it('executes ResumeCompetition as a bodyless Host command', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'ResumeCompetition', guaranteed: false },
      overviewView(),
    );
    expect(intent.kind).toBe('execute');
  });

  it('keeps unknown action codes unsupported', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'InventedAction', guaranteed: false },
      overviewView(),
    );
    expect(intent).toEqual({ kind: 'unsupported' });
  });

  it('navigates structure actions instead of inventing POST bodies', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'AddEntry', guaranteed: false },
      overviewView(),
    );
    expect(intent).toEqual({
      kind: 'navigate',
      to: `/competitions/${competitionId}/teams`,
    });
  });

  it('navigates OpenConsultation to Classements', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'OpenConsultation', guaranteed: false },
      overviewView(),
    );
    expect(intent).toEqual({
      kind: 'navigate',
      to: `/competitions/${competitionId}/classements`,
    });
  });

  it('executes ApplyDraw for Slot/Group (no body)', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'ApplyDraw', guaranteed: false, stageId, drawId },
      overviewView(),
    );
    expect(intent.kind).toBe('execute');
  });

  it('executes MaterializeFromOccupiedSlots for all eligible Cup pairs', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'MaterializeFromOccupiedSlots', guaranteed: false, stageId },
      overviewView(),
    );
    expect(intent.kind).toBe('execute');
  });

  it('plans the entire round when materializing from occupied slots', async () => {
    const intent = resolveOverviewActionIntent(
      { code: 'MaterializeFromOccupiedSlots', guaranteed: false, stageId },
      overviewView(),
    );
    if (intent.kind !== 'execute') {
      throw new Error('expected an executable intent');
    }

    await intent.run();

    expect(materializeCupFromOccupiedSlots).toHaveBeenCalledWith(stageId, {
      planEntireRound: true,
    });
  });

  it('opens Swiss preview when GenerateNextRound has stageId', () => {
    const intent = resolveOverviewActionIntent(
      { code: 'GenerateNextRound', guaranteed: false, stageId },
      overviewView(),
    );
    expect(intent).toEqual({
      kind: 'openSwissNextRoundPreview',
      stageId,
    });
  });

  it('applies grouped progression fixtures in sequence and stops on the second failure', async () => {
    vi.mocked(applyProgressionOutcome)
      .mockResolvedValueOnce(undefined)
      .mockRejectedValueOnce(new Error('conflict'));
    const intent = resolveOverviewActionIntent(
      {
        code: 'ApplyProgression',
        guaranteed: false,
        stageId,
        fixtureId: 'fx-1',
        fixtureIds: ['fx-1', 'fx-2', 'fx-3'],
      },
      overviewView(),
    );
    expect(intent.kind).toBe('execute');
    if (intent.kind !== 'execute') {
      return;
    }
    await expect(intent.run()).rejects.toThrow(/1 confrontation/);
    expect(applyProgressionOutcome).toHaveBeenCalledTimes(2);
    expect(applyProgressionOutcome).toHaveBeenNthCalledWith(1, stageId, 'fx-1');
    expect(applyProgressionOutcome).toHaveBeenNthCalledWith(2, stageId, 'fx-2');
  });

  it('builds a stable action key from Host ids', () => {
    expect(
      overviewActionKey({
        code: 'PublishDraw',
        guaranteed: false,
        stageId,
        drawId,
      }),
    ).toBe(`PublishDraw:${stageId}:${drawId}::`);
  });

  it('navigates incomplete draw actions to Structure with stage param', () => {
    const view = overviewView();
    expect(
      resolveOverviewActionIntent(
        { code: 'PublishDraw', guaranteed: false, stageId },
        view,
      ),
    ).toEqual({
      kind: 'navigate',
      to: `/competitions/${competitionId}/structure?stage=${encodeURIComponent(stageId)}`,
    });
  });
});

describe('situationHref', () => {
  it('prefers Host matchId over Fixture join', () => {
    expect(
      situationHref(
        {
          source: 'ProgressionPending',
          nature: 'Blocking',
          targetType: 'Fixture',
          targetId: 'fixture-id',
          matchId,
          actionable: true,
          actionCode: 'ApplyProgression',
          impactCode: 'BlocksProgression',
          params: {},
        },
        competitionId,
      ),
    ).toBe(`/matches/${matchId}`);
  });

  it('maps InsufficientParticipants to Équipes', () => {
    expect(
      situationHref(
        {
          source: 'InsufficientParticipants',
          nature: 'Blocking',
          targetType: 'Structure',
          targetId: competitionId,
          matchId: null,
          actionable: true,
          actionCode: 'AddEntry',
          impactCode: 'BlocksConstruction',
          params: {},
        },
        competitionId,
      ),
    ).toBe(`/competitions/${competitionId}/teams`);
  });

  it('maps CupBracketInvalid with stageId to construction deep link', () => {
    const stageId = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb';
    expect(
      situationHref(
        {
          source: 'CupBracketInvalid',
          nature: 'Blocking',
          targetType: 'Competition',
          targetId: competitionId,
          matchId: null,
          actionable: true,
          actionCode: 'FixStructure',
          impactCode: 'BlocksConstruction',
          params: { stageId },
        },
        competitionId,
      ),
    ).toBe(
      `/competitions/${competitionId}/structure?stage=${encodeURIComponent(stageId)}&section=construction`,
    );
  });

  it('keeps MissingPotRules on structure hub without construction section', () => {
    const otherStageId = 'cccccccc-cccc-cccc-cccc-cccccccccccc';
    expect(
      situationHref(
        {
          source: 'MissingPotRules',
          nature: 'Blocking',
          targetType: 'Competition',
          targetId: competitionId,
          matchId: null,
          actionable: true,
          actionCode: 'FixStructure',
          impactCode: 'BlocksConstruction',
          params: { stageId: otherStageId },
        },
        competitionId,
      ),
    ).toBe(
      `/competitions/${competitionId}/structure?stage=${encodeURIComponent(otherStageId)}`,
    );
  });

  it('maps Stage targets to Structure with stage param', () => {
    expect(
      situationHref(
        {
          source: 'ProgressionPending',
          nature: 'Blocking',
          targetType: 'Stage',
          targetId: stageId,
          matchId: null,
          actionable: true,
          actionCode: 'ApplyProgression',
          impactCode: 'BlocksProgression',
          params: {},
        },
        competitionId,
      ),
    ).toBe(
      `/competitions/${competitionId}/structure?stage=${encodeURIComponent(stageId)}&focus=composition-qualifiers`,
    );
  });
});
