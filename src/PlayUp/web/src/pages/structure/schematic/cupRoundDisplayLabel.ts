import type { TFunction } from 'i18next';

import i18n from '../../../i18n';
import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type {
  SchematicFormPosition,
  StageRound,
  StageSchematic,
  StructureCupShapeDto,
} from '../../../types';
const NAMED_DISTANCE_MAX = 6;

export function cupRoundDistanceToFinal(
  competitiveRoundCount: number,
  cupTreeRoundNumber: number,
): number {
  return competitiveRoundCount - cupTreeRoundNumber;
}

export type CupRoundDisplayInput = {
  competitiveRoundCount: number;
  cupTreeRoundNumber: number;
  storedRoundName?: string | null;
  /** Overrides locale when translating (tests); defaults from the active i18n language. */
  language?: 'fr' | 'en';
};

function isStructureRoundTranslator(
  t: TFunction<'structure'> | DynamicTranslate,
): t is TFunction<'structure'> {
  return !String(t).includes('structure:');
}

function resolveTranslatorLanguage(
  t: TFunction<'structure'> | DynamicTranslate,
): 'en' | 'fr' {
  const fixed = t as TFunction<'structure'> & { lng?: string };
  const candidate = fixed.lng ?? i18n.resolvedLanguage ?? i18n.language ?? 'fr';
  return candidate.toLowerCase().startsWith('en') ? 'en' : 'fr';
}

function translateStructure(
  t: TFunction<'structure'> | DynamicTranslate,
  key: string,
  options?: Record<string, unknown>,
  language?: 'fr' | 'en',
): string {
  if (language) {
    return String(i18n.t(`structure:${key}`, { ...options, lng: language }));
  }
  if (isStructureRoundTranslator(t)) {
    return String(t(key, options as never));
  }
  return String(t(`structure:${key}`, options));
}

/**
 * Localized cup round label from tree distance (multi-round trees only).
 */
export function displayCupRoundLabel(
  input: CupRoundDisplayInput,
  t: TFunction<'structure'> | DynamicTranslate,
): string {
  const {
    competitiveRoundCount,
    cupTreeRoundNumber,
    storedRoundName,
    language: languageOverride,
  } = input;

  const language = languageOverride ?? resolveTranslatorLanguage(t);

  if (cupTreeRoundNumber === 0) {
    return translateStructure(t, 'cupShape.thirdPlace', undefined, language);
  }

  if (competitiveRoundCount == null || competitiveRoundCount < 1) {
    return storedRoundName?.trim() ?? '';
  }

  if (competitiveRoundCount === 1) {
    const stored = storedRoundName?.trim();
    if (stored) {
      return stored;
    }
  }

  const distance = cupRoundDistanceToFinal(
    competitiveRoundCount,
    cupTreeRoundNumber,
  );

  const namedMax = language.startsWith('en')
    ? NAMED_DISTANCE_MAX - 1
    : NAMED_DISTANCE_MAX;

  if (distance > namedMax) {
    return translateStructure(
      t,
      'cupRound.numbered',
      {
        number: cupTreeRoundNumber,
      },
      language,
    );
  }

  const key = `cupRound.byDistance.${distance}`;
  const localized = translateStructure(t, key, undefined, language);
  if (localized !== key && !localized.startsWith('structure:')) {
    return localized;
  }

  return storedRoundName?.trim() || `Tour ${cupTreeRoundNumber}`;
}

export function competitiveRoundCountFromSchematic(
  schematic: StageSchematic | null | undefined,
): number | null {
  const fromShape = schematic?.cupShape?.roundCount;
  if (fromShape != null && fromShape >= 1) {
    return fromShape;
  }
  const legacy = schematic?.cupRoundCount;
  if (legacy != null && legacy >= 1) {
    return legacy;
  }
  return null;
}

export function competitiveRoundCountFromCupShape(
  cupShape: StructureCupShapeDto | null | undefined,
): number | null {
  if (cupShape?.roundCount != null && cupShape.roundCount >= 1) {
    return cupShape.roundCount;
  }
  return null;
}

export function cupTreeRoundNumberFromFormPosition(
  formPosition: SchematicFormPosition,
  isThirdPlace: boolean,
): number {
  if (isThirdPlace) {
    return 0;
  }
  return (formPosition.roundOrder ?? 0) + 1;
}

function isThirdPlaceFormPosition(
  formPosition: SchematicFormPosition,
): boolean {
  return (formPosition.slotKey ?? '').startsWith('PF-');
}

export function displayCupRoundLabelForFormPosition(
  formPosition: SchematicFormPosition,
  schematic: StageSchematic | null | undefined,
  t: TFunction<'structure'> | DynamicTranslate,
  isThirdPlace = isThirdPlaceFormPosition(formPosition),
): string {
  const competitiveRoundCount = competitiveRoundCountFromSchematic(schematic);
  if (competitiveRoundCount == null || competitiveRoundCount <= 1) {
    const stored = formPosition.roundName?.trim();
    if (stored) {
      return stored;
    }
    if (competitiveRoundCount === 1) {
      return displayCupRoundLabel(
        {
          competitiveRoundCount: 1,
          cupTreeRoundNumber: 1,
          storedRoundName: formPosition.roundName,
        },
        t,
      );
    }
    return formPosition.roundName?.trim() ?? '';
  }

  return displayCupRoundLabel(
    {
      competitiveRoundCount,
      cupTreeRoundNumber: cupTreeRoundNumberFromFormPosition(
        formPosition,
        isThirdPlace,
      ),
      storedRoundName: formPosition.roundName,
    },
    t,
  );
}

export function displayCupRoundLabelForStageRound(
  round: Pick<StageRound, 'name' | 'cupTreeRoundNumber'>,
  competitiveRoundCount: number | null | undefined,
  t: TFunction<'structure'> | DynamicTranslate,
): string {
  if (competitiveRoundCount == null || competitiveRoundCount <= 1) {
    return round.name?.trim() || '';
  }

  const cupTreeRoundNumber = round.cupTreeRoundNumber;
  if (cupTreeRoundNumber == null) {
    return round.name?.trim() || '';
  }

  return displayCupRoundLabel(
    {
      competitiveRoundCount,
      cupTreeRoundNumber,
      storedRoundName: round.name,
    },
    t,
  );
}

export function competitiveRoundCountFromStageRounds(
  rounds: readonly StageRound[] | null | undefined,
): number | null {
  if (!rounds?.length) {
    return null;
  }

  const competitive = rounds
    .map((round) => round.cupTreeRoundNumber)
    .filter((value): value is number => value != null && value > 0);
  if (competitive.length === 0) {
    return null;
  }

  return Math.max(...competitive);
}

export function resolveCupRoundLabelForMatch(
  match: {
    roundId?: string | null;
    roundName?: string | null;
  },
  stage: { rounds: readonly StageRound[] } | null | undefined,
  t: TFunction<'structure'> | DynamicTranslate,
): string | null {
  const competitiveRoundCount = competitiveRoundCountFromStageRounds(
    stage?.rounds,
  );
  if (competitiveRoundCount == null || competitiveRoundCount <= 1) {
    return match.roundName?.trim() || null;
  }

  const roundId = match.roundId?.trim();
  if (!roundId || !stage) {
    return match.roundName?.trim() || null;
  }

  const round = stage.rounds.find((candidate) => candidate.id === roundId);
  if (!round) {
    return match.roundName?.trim() || null;
  }

  return displayCupRoundLabelForStageRound(round, competitiveRoundCount, t);
}
