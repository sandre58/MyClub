import type { TFunction } from 'i18next';
import { describe, expect, it } from 'vitest';

import {
  cupCreatableRoundHasMaterializedMatches,
  cupMatchProductionShowsPerRoundBreakdown,
  resolveCupMaterializeButtonCopy,
  resolveCupMaterializeCreatableRoundNames,
  shouldShowCupEntryMaterializedMatchesStartAlert,
  showsCupEntryPairsPrerequisiteGauge,
} from './cupMatchProductionPresentation';
import type {
  StructureMaterialize,
  StructureStageHubSummary,
} from '../../../types';
import { matchProductionMaterializeActionLabel } from './structureMatchProductionPresentation';

const tStructure = ((key: string, options?: Record<string, unknown>) => {
  if (key === 'fiche.materialize.defaultCreatableCupRound') {
    return 'Tour principal';
  }
  if (
    key === 'fiche.operational.production.cupRoundFallbackName' &&
    options &&
    typeof options.roundNumber === 'number'
  ) {
    return `Round ${options.roundNumber}`;
  }
  if (
    key === 'fiche.materialize.creatableRoundNamesPair' &&
    options &&
    typeof options.first === 'string' &&
    typeof options.second === 'string'
  ) {
    return `${options.first} et ${options.second}`;
  }
  return key;
}) as unknown as TFunction<'structure'>;

const tActions = ((key: string, options?: Record<string, unknown>) => {
  if (key === 'MaterializeCupTileCreate') {
    return 'Créer des matchs';
  }
  if (key === 'MaterializeCupTileComplete') {
    return 'Compléter les matchs';
  }
  if (
    key === 'MaterializeCupTileAccessibleName' &&
    options &&
    typeof options.label === 'string' &&
    typeof options.hint === 'string'
  ) {
    return `${options.label}, ${options.hint}`;
  }
  return key;
}) as unknown as TFunction<'actions'>;

function cupStage(
  partial: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary {
  return {
    stageId: 'stage',
    name: 'Cup',
    status: 'Ready',
    teamCount: 8,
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
    formatKind: 'Cup',
    ...partial,
  };
}

const materializeBase: StructureMaterialize = {
  commandCode: 'MaterializeFromOccupiedSlots',
  labelVariant: 'create',
  determinedCount: 4,
  eligibleCount: 4,
  materializedCount: 0,
  commandEnabled: true,
  confrontations: [],
  creatableRoundCupTreeRoundNumber: 1,
};

describe('cupMatchProductionPresentation', () => {
  it('does not show per-round breakdown with a single tree round', () => {
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Tour 1',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 4,
          materializeCommandEnabled: true,
          matchSlotCapacity: 4,
          materializedMatchSlotCount: 0,
        },
      ],
    });
    expect(cupMatchProductionShowsPerRoundBreakdown(stage)).toBe(false);
  });

  it('shows per-round breakdown with multiple rounds', () => {
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Tour 1',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 4,
          materializeCommandEnabled: true,
        },
        {
          cupTreeRoundNumber: 2,
          roundId: 'r2',
          name: 'Demi-finales',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 0,
          materializeCommandEnabled: false,
        },
      ],
    });
    expect(cupMatchProductionShowsPerRoundBreakdown(stage)).toBe(true);
  });

  it('joins finale and petite finale on the materialize button when both are eligible', () => {
    const stage = cupStage({
      cupShape: {
        firstRoundConfrontations: 8,
        roundCount: 3,
        thirdPlace: true,
      },
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 3,
          roundId: 'final',
          name: 'Finale',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 1,
          materializeCommandEnabled: true,
        },
        {
          cupTreeRoundNumber: 0,
          roundId: 'third',
          name: 'Petite finale',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 1,
          materializeCommandEnabled: true,
        },
      ],
      materialize: {
        ...materializeBase,
        creatableRoundCupTreeRoundNumber: 3,
      },
    });
    const roundNames = resolveCupMaterializeCreatableRoundNames(
      stage,
      stage.materialize!,
      tStructure,
    );
    expect(roundNames).toBe('Finale et Petite finale');
    expect(
      matchProductionMaterializeActionLabel(stage, tActions, tStructure),
    ).toBe('Créer des matchs, Finale et Petite finale');
  });

  it('uses the default i18n label when there is no cup tree read model', () => {
    const stage = cupStage({
      materialize: materializeBase,
    });
    expect(
      resolveCupMaterializeCreatableRoundNames(
        stage,
        stage.materialize!,
        tStructure,
      ),
    ).toBe('Tour principal');
  });

  it('labels the Complete variant from materialized matches on the creatable round', () => {
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 2,
          roundId: 'r2',
          name: 'Quarts de finale',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 1,
          materializeCommandEnabled: true,
          materializedMatchSlotCount: 1,
        },
      ],
      materialize: {
        ...materializeBase,
        labelVariant: 'create',
        creatableRoundCupTreeRoundNumber: 2,
      },
    });
    expect(
      matchProductionMaterializeActionLabel(stage, tActions, tStructure),
    ).toBe('Compléter les matchs');
  });

  const tieFormat = {
    numberOfLegs: 1,
    aggregateScoring: false,
    hasAwayGoalsRule: false,
    hasTieExtraTime: false,
    hasTiePenaltyShootout: false,
  };

  it('uses materializedCount when legacy cups omit cupTreeRounds', () => {
    const materialize: StructureMaterialize = {
      ...materializeBase,
      materializedCount: 2,
      creatableRoundCupTreeRoundNumber: null,
    };
    const stage = cupStage({
      cupTreeRounds: undefined,
      materialize,
    });
    expect(cupCreatableRoundHasMaterializedMatches(stage, materialize)).toBe(
      true,
    );
    expect(
      cupCreatableRoundHasMaterializedMatches(
        cupStage({
          cupTreeRounds: undefined,
          materialize: { ...materialize, materializedCount: 0 },
        }),
        { ...materialize, materializedCount: 0 },
      ),
    ).toBe(false);
  });

  it('treats creatable round number null on multi-round cups as no creatable scope', () => {
    const materialize: StructureMaterialize = {
      ...materializeBase,
      creatableRoundCupTreeRoundNumber: null,
      materializedCount: 8,
    };
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Huitièmes',
          tieFormat,
          materializeEligibleCount: 0,
          materializeCommandEnabled: false,
          materializedMatchSlotCount: 8,
        },
        {
          cupTreeRoundNumber: 2,
          roundId: 'r2',
          name: 'Quarts',
          tieFormat,
          materializeEligibleCount: 0,
          materializeCommandEnabled: false,
          materializedMatchSlotCount: 0,
        },
      ],
      materialize,
    });
    expect(cupCreatableRoundHasMaterializedMatches(stage, materialize)).toBe(
      false,
    );
  });

  it('uses Create without round hint for a single-round cup with no materialized matches', () => {
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Tour unique',
          tieFormat,
          materializeEligibleCount: 4,
          materializeCommandEnabled: true,
          materializedMatchSlotCount: 0,
        },
      ],
      materialize: {
        ...materializeBase,
        creatableRoundCupTreeRoundNumber: 1,
      },
    });
    const copy = resolveCupMaterializeButtonCopy(
      stage,
      stage.materialize!,
      tActions,
      tStructure,
    );
    expect(copy.label).toBe('Créer des matchs');
    expect(copy.hint).toBeNull();
    expect(copy.accessibleName).toBe('Créer des matchs');
  });

  it('uses Complete without round hint for a single-round cup with materialized matches', () => {
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Tour unique',
          tieFormat,
          materializeEligibleCount: 4,
          materializeCommandEnabled: true,
          materializedMatchSlotCount: 2,
        },
      ],
      materialize: {
        ...materializeBase,
        creatableRoundCupTreeRoundNumber: 1,
      },
    });
    const copy = resolveCupMaterializeButtonCopy(
      stage,
      stage.materialize!,
      tActions,
      tStructure,
    );
    expect(copy.label).toBe('Compléter les matchs');
    expect(copy.hint).toBeNull();
    expect(copy.accessibleName).toBe('Compléter les matchs');
  });

  it('uses Create with round hint for a multi-round cup with an empty creatable round', () => {
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Huitièmes',
          tieFormat,
          materializeEligibleCount: 4,
          materializeCommandEnabled: true,
          materializedMatchSlotCount: 0,
        },
        {
          cupTreeRoundNumber: 2,
          roundId: 'r2',
          name: 'Quarts',
          tieFormat,
          materializeEligibleCount: 0,
          materializeCommandEnabled: false,
          materializedMatchSlotCount: 0,
        },
      ],
      materialize: {
        ...materializeBase,
        creatableRoundCupTreeRoundNumber: 1,
      },
    });
    const copy = resolveCupMaterializeButtonCopy(
      stage,
      stage.materialize!,
      tActions,
      tStructure,
    );
    expect(copy.label).toBe('Créer des matchs');
    expect(copy.hint).toBe('Huitièmes');
    expect(copy.accessibleName).toBe('Créer des matchs, Huitièmes');
  });

  it('uses Complete with round hint for a multi-round cup with a started creatable round', () => {
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Huitièmes',
          tieFormat,
          materializeEligibleCount: 4,
          materializeCommandEnabled: true,
          materializedMatchSlotCount: 1,
        },
        {
          cupTreeRoundNumber: 2,
          roundId: 'r2',
          name: 'Quarts',
          tieFormat,
          materializeEligibleCount: 0,
          materializeCommandEnabled: false,
          materializedMatchSlotCount: 0,
        },
      ],
      materialize: {
        ...materializeBase,
        creatableRoundCupTreeRoundNumber: 1,
      },
    });
    const copy = resolveCupMaterializeButtonCopy(
      stage,
      stage.materialize!,
      tActions,
      tStructure,
    );
    expect(copy.label).toBe('Compléter les matchs');
    expect(copy.hint).toBe('Huitièmes');
    expect(copy.accessibleName).toBe('Compléter les matchs, Huitièmes');
  });

  it('does not join a third-place round when the server has not enabled it', () => {
    const stage = cupStage({
      cupShape: {
        firstRoundConfrontations: 8,
        roundCount: 3,
        thirdPlace: false,
      },
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Quarts de finale',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 2,
          materializeCommandEnabled: true,
        },
        {
          cupTreeRoundNumber: 2,
          roundId: 'r2',
          name: 'Demi-finales',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 0,
          materializeCommandEnabled: false,
        },
      ],
      materialize: {
        ...materializeBase,
        creatableRoundCupTreeRoundNumber: 1,
      },
    });
    expect(
      resolveCupMaterializeCreatableRoundNames(
        stage,
        stage.materialize!,
        tStructure,
      ),
    ).toBe('Quarts de finale');
  });

  it('uses the single competitive round name on a one-round tree', () => {
    const stage = cupStage({
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Finale directe',
          tieFormat: {
            numberOfLegs: 1,
            aggregateScoring: false,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: false,
          },
          materializeEligibleCount: 1,
          materializeCommandEnabled: true,
        },
      ],
      materialize: {
        ...materializeBase,
        creatableRoundCupTreeRoundNumber: 1,
      },
    });
    expect(
      resolveCupMaterializeCreatableRoundNames(
        stage,
        stage.materialize!,
        tStructure,
      ),
    ).toBe('Finale directe');
  });

  it('shows the entry start alert when the server blocks Start for IncompleteEntryRound', () => {
    const stage = cupStage({
      lifecycle: {
        transition: {
          code: 'StartStage',
          enabled: false,
          disabledReasonCode: 'IncompleteEntryRound',
        },
        cancelStartTransition: { code: null, enabled: false },
        revertTransition: { code: null, enabled: false },
      },
    });
    expect(shouldShowCupEntryMaterializedMatchesStartAlert(stage)).toBe(true);
  });

  it('hides the entry start alert when the entry pairs prerequisite gauge is visible', () => {
    const stage = cupStage({
      lifecycle: {
        transition: {
          code: 'StartStage',
          enabled: false,
          disabledReasonCode: 'IncompleteEntryRound',
        },
        cancelStartTransition: { code: null, enabled: false },
        revertTransition: { code: null, enabled: false },
      },
      matchProductionPresentation: {
        productionVisible: true,
        showPrimaryGauge: true,
        primaryGaugeMode: 'materialized',
        primaryGauge: {
          current: 0,
          capacity: 8,
          messageCode: 'Partial',
          messageKind: 'info',
        },
        prerequisiteGauge: {
          current: 1,
          capacity: 4,
          messageCode: 'PrerequisiteCupEntryRound',
          messageKind: 'danger',
        },
        frozenPartial: null,
        followUp: null,
        materialize: {
          visible: true,
          enabled: false,
          commandCode: 'MaterializeFromOccupiedSlots',
          labelVariant: 'create',
          disabledReason: null,
        },
        dematerialize: {
          visible: false,
          enabled: false,
          disabledReason: null,
          scope: null,
        },
      },
    });
    expect(showsCupEntryPairsPrerequisiteGauge(stage)).toBe(true);
    expect(shouldShowCupEntryMaterializedMatchesStartAlert(stage)).toBe(false);
  });

  it('hides the entry start alert when Start is blocked for another reason', () => {
    const stage = cupStage({
      lifecycle: {
        transition: {
          code: 'StartStage',
          enabled: false,
          disabledReasonCode: 'UnmaterializedConfrontations',
        },
        cancelStartTransition: { code: null, enabled: false },
        revertTransition: { code: null, enabled: false },
      },
    });
    expect(shouldShowCupEntryMaterializedMatchesStartAlert(stage)).toBe(false);
  });
});
