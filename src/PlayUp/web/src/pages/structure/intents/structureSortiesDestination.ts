// -----------------------------------------------------------------------
// Sorties Where — destination-first draft sync (Qual / Prog shared).
// Championship/Swiss → ForForm lock; Cup/Groups → Population | Place.
// -----------------------------------------------------------------------

import type {
  StructureFormatKind,
  StructureResolutionOccupant,
  StructureStageHubSummary,
} from '../../../types';
import { placeGrainForFormat } from '../draw/structurePlaceLabel';

export type SortiesTargetKind = 'population' | 'place';

/** Draft fields synced by destination (Qual + Prog). */
export type SortiesDestinationFields = {
  targetKind: SortiesTargetKind;
  destinationStageId: string;
  destinationSlotKeys: string[];
  destinationGroupIds: string[];
  destinationForm: boolean;
};

/** Champ/Suisse: Structure exposes only Place → Forme (no Population|Place tiles). */
export function isFormOnlyDestination(
  formatKind: StructureFormatKind | string | null | undefined,
): boolean {
  return formatKind === 'Championship' || formatKind === 'Swiss';
}

/**
 * Live client detection for Sorties dialogs — destination points at a stage
 * absent from the current graph. Not derived from Host structureIssues.
 */
export function isMissingDestinationStage(
  destinationStageId: string | null | undefined,
  stageById: ReadonlyMap<string, unknown>,
): boolean {
  const id = destinationStageId?.trim() ?? '';
  return id.length > 0 && !stageById.has(id);
}

/**
 * SoT for destination change — single sync point (no React effect chains).
 * Form-only formats lock place + destinationForm; Cup/Groups clear form and maps.
 */
export function applyDestinationToDraft<T extends SortiesDestinationFields>(
  draft: T,
  destinationStageId: string,
  formatKind: StructureFormatKind | string | null | undefined,
): T {
  if (isFormOnlyDestination(formatKind)) {
    return {
      ...draft,
      destinationStageId,
      targetKind: 'place',
      destinationForm: true,
      destinationSlotKeys: [],
      destinationGroupIds: [],
    };
  }

  // Leaving Forme (or picking Cup/Groups): Population default when coming from form.
  const targetKind: SortiesTargetKind = draft.destinationForm
    ? 'population'
    : draft.targetKind;

  return {
    ...draft,
    destinationStageId,
    targetKind,
    destinationForm: false,
    destinationSlotKeys: [],
    destinationGroupIds: [],
  };
}

/**
 * User toggles Population | Place — only meaningful for Cup/Groups.
 * No-op when draft is already Form-locked (Champ/Swiss).
 */
export function applyTargetKindToDraft<T extends SortiesDestinationFields>(
  draft: T,
  kind: SortiesTargetKind,
): T {
  if (draft.destinationForm) {
    return draft;
  }
  if (kind === 'population') {
    return {
      ...draft,
      targetKind: 'population',
      destinationForm: false,
      destinationSlotKeys: [],
      destinationGroupIds: [],
    };
  }
  return {
    ...draft,
    targetKind: 'place',
    destinationForm: false,
    destinationSlotKeys: [],
    destinationGroupIds: [],
  };
}

/**
 * Open-editor normalization: legacy ForPopulation → Champ/Swiss becomes Form draft.
 * No persist until save.
 */
export function normalizeFormOnlyDestinationDraft<
  T extends SortiesDestinationFields,
>(draft: T, formatKind: StructureFormatKind | string | null | undefined): T {
  if (!isFormOnlyDestination(formatKind)) {
    return draft;
  }
  if (
    formatKind === 'Swiss' &&
    draft.targetKind === 'place' &&
    !draft.destinationForm &&
    draft.destinationSlotKeys.length > 0 &&
    draft.destinationGroupIds.length === 0
  ) {
    return draft;
  }
  if (
    draft.targetKind === 'place' &&
    draft.destinationForm &&
    draft.destinationSlotKeys.length === 0 &&
    draft.destinationGroupIds.length === 0
  ) {
    return draft;
  }
  return applyDestinationToDraft(draft, draft.destinationStageId, formatKind);
}

export type SwissDestinationGrain = 'form' | 'case';

/**
 * Swiss with cases: the organizer picks Form or a precise case.
 * A new destination stays on Form until that choice; nothing converts it.
 */
export function swissDestinationGrain(
  draft: SortiesDestinationFields,
): SwissDestinationGrain {
  if (
    draft.targetKind === 'place' &&
    !draft.destinationForm &&
    draft.destinationGroupIds.length === 0
  ) {
    return 'case';
  }
  return 'form';
}

/** Explicit Form ↔ case switch. Does not run on open or on save. */
export function applySwissDestinationGrain<T extends SortiesDestinationFields>(
  draft: T,
  grain: SwissDestinationGrain,
): T {
  if (grain === 'form') {
    return {
      ...draft,
      targetKind: 'place',
      destinationForm: true,
      destinationSlotKeys: [],
      destinationGroupIds: [],
    };
  }
  return {
    ...draft,
    targetKind: 'place',
    destinationForm: false,
    destinationSlotKeys: [],
    destinationGroupIds: [],
  };
}

/** Whether UI should show Population | Place tiles for this destination format. */
export function showsPopulationPlaceChoice(
  formatKind: StructureFormatKind | string | null | undefined,
): boolean {
  const grain = placeGrainForFormat(formatKind);
  return grain === 'slot' || grain === 'group';
}

type IntentWithId = SortiesDestinationFields & { id: string };

/** Swiss destination grain captured when a Sorties dialog session opens. */
export function buildOpeningSwissGrainMap<T extends IntentWithId>(
  intents: readonly T[],
  stageById: ReadonlyMap<string, StructureStageHubSummary>,
): Map<string, SwissDestinationGrain> {
  const map = new Map<string, SwissDestinationGrain>();
  for (const intent of intents) {
    const destId = intent.destinationStageId.trim();
    if (!destId) continue;
    if (stageById.get(destId)?.formatKind !== 'Swiss') continue;
    map.set(intent.id, swissDestinationGrain(intent));
  }
  return map;
}

/**
 * Resolved inbound paths can no longer flip between entries (form) and a case.
 * Uses hub resolution occupants and the grain at dialog open.
 */
export function isSwissDestinationGrainSwitchLocked(
  openingGrain: SwissDestinationGrain | null | undefined,
  draft: SortiesDestinationFields,
  destHub: StructureStageHubSummary | null | undefined,
  sourceStageId: string,
): boolean {
  if (openingGrain == null) return false;
  const occupants =
    destHub?.resolutionOccupants?.filter(
      (occupant) =>
        occupant.upstreamStageId === sourceStageId &&
        resolutionProvenanceSupportsGrain(occupant),
    ) ?? [];
  if (occupants.length === 0) return false;
  if (openingGrain === 'case') {
    const slot = draft.destinationSlotKeys
      .map((key) => key.trim())
      .find(Boolean);
    if (!slot) return false;
    return occupants.some(
      (occupant) => occupant.target === 'Slot' && occupant.slotKey === slot,
    );
  }
  return occupants.some((occupant) => occupant.target === 'Population');
}

function resolutionProvenanceSupportsGrain(
  occupant: StructureResolutionOccupant,
): boolean {
  return (
    occupant.provenanceKind === 'Qualification' ||
    occupant.provenanceKind === 'Progression'
  );
}
