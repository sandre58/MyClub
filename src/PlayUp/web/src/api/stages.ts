/**
 * Stage reads and Structure / regulation / lifecycle mutations on a stage.
 */
import type {
  ApplyStageTieFormatEditsRequest,
  BindStageRegulationRequest,
  RebuildStageStructureRequest,
  RebuildStageStructureResponse,
  ReplaceStageFinalRankingRulesRequest,
  ReplaceProgressionRulesRequest,
  ReplaceQualificationRulesRequest,
  ReplaceRoundTieFormatRequest,
  ReplaceStageDefaultTieFormatRequest,
  ReplaceStageDrawRulesRequest,
  ReplaceStageMatchRulesRequest,
  ReplaceCupShapeRequest,
  ReplaceStageStandingRulesRequest,
  StageOverview,
  StageSchematic,
  SwissNextRoundPreview,
} from '../types';
import { getJson, postNoContent, sendJson, sendNoContent } from './http';

/** POST /api/stages/{id}/rename → 204 */
export function renameStage(stageId: string, name: string): Promise<void> {
  return sendNoContent('POST', `/stages/${stageId}/rename`, { name });
}

/** PUT /api/stages/{id}/structure → RebuildStageStructureResponse */
export function rebuildStageStructure(
  stageId: string,
  request: RebuildStageStructureRequest,
): Promise<RebuildStageStructureResponse> {
  return sendJson('PUT', `/stages/${stageId}/structure`, request);
}

/** PUT /api/stages/{stageId}/groups/{groupId}/capacity → 204 */
export function setGroupCapacity(
  stageId: string,
  groupId: string,
  capacity: number,
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/groups/${groupId}/capacity`, {
    capacity,
  });
}

/** PUT /api/stages/{id}/cup-shape → 204 */
export function replaceCupShape(
  stageId: string,
  request: ReplaceCupShapeRequest,
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/cup-shape`, request);
}

/** PUT /api/stages/{id}/qualification-rules → 204 */
export function replaceStageQualificationRules(
  stageId: string,
  request: ReplaceQualificationRulesRequest,
): Promise<void> {
  return sendNoContent(
    'PUT',
    `/stages/${stageId}/qualification-rules`,
    request,
  );
}

/** PUT /api/stages/{id}/progression-rules → 204 */
export function replaceStageProgressionRules(
  stageId: string,
  request: ReplaceProgressionRulesRequest,
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/progression-rules`, request);
}

/** PUT /api/stages/{id}/final-ranking-rules → 204 */
export function replaceStageFinalRankingRules(
  stageId: string,
  request: ReplaceStageFinalRankingRulesRequest,
): Promise<void> {
  return sendNoContent(
    'PUT',
    `/stages/${stageId}/final-ranking-rules`,
    request,
  );
}

/** PUT /api/stages/{id}/match-rules → 204 */
export function replaceStageMatchRules(
  stageId: string,
  request: ReplaceStageMatchRulesRequest,
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/match-rules`, request);
}

/** PUT /api/stages/{id}/standing-rules → 204 */
export function replaceStageStandingRules(
  stageId: string,
  request: ReplaceStageStandingRulesRequest,
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/standing-rules`, request);
}

/** POST /api/stages/{id}/bind-to-competition → 204 */
export function bindStageRegulation(
  stageId: string,
  request: BindStageRegulationRequest,
): Promise<void> {
  return postNoContent(`/stages/${stageId}/bind-to-competition`, request);
}

/** PUT /api/stages/{id}/draw-rules → 204 */
export function replaceStageDrawRules(
  stageId: string,
  request: ReplaceStageDrawRulesRequest,
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/draw-rules`, request);
}

/** PUT /api/stages/{id}/manual-entries → 204 — replace manual entries set */
export function replaceStageManualEntries(
  stageId: string,
  entryIds: string[],
  expectedEntryIds: string[],
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/manual-entries`, {
    entryIds,
    expectedEntryIds,
  });
}

/** PUT /api/stages/{id}/slots/{slotKey}/assignment → 204 — manual Cup placement */
export function assignEntryToSlot(
  stageId: string,
  slotKey: string,
  entryId: string,
  expectedEntryId: string | null,
): Promise<void> {
  return sendNoContent(
    'PUT',
    `/stages/${stageId}/slots/${encodeURIComponent(slotKey)}/assignment`,
    { entryId, expectedEntryId },
  );
}

/** DELETE /api/stages/{id}/slots/{slotKey}/assignment → 204 */
export function clearSlotAssignment(
  stageId: string,
  slotKey: string,
  expectedEntryId: string | null,
): Promise<void> {
  const query =
    expectedEntryId == null
      ? ''
      : `?expectedEntryId=${encodeURIComponent(expectedEntryId)}`;
  return sendNoContent(
    'DELETE',
    `/stages/${stageId}/slots/${encodeURIComponent(slotKey)}/assignment${query}`,
  );
}

/** PUT /api/stages/{id}/groups/{groupId}/entries/{entryId} → 204 */
export function assignEntryToGroup(
  stageId: string,
  groupId: string,
  entryId: string,
): Promise<void> {
  return sendNoContent(
    'PUT',
    `/stages/${stageId}/groups/${encodeURIComponent(groupId)}/entries/${encodeURIComponent(entryId)}`,
  );
}

/** DELETE /api/stages/{id}/groups/{groupId}/entries/{entryId} → 204 */
export function clearEntryFromGroup(
  stageId: string,
  groupId: string,
  entryId: string,
): Promise<void> {
  return sendNoContent(
    'DELETE',
    `/stages/${stageId}/groups/${encodeURIComponent(groupId)}/entries/${encodeURIComponent(entryId)}`,
  );
}

/** POST /api/stages/{id}/groups/{groupId}/entries/{entryId}/replace → 204 */
export function replaceEntryInGroup(
  stageId: string,
  groupId: string,
  currentEntryId: string,
  replacementEntryId: string,
): Promise<void> {
  return sendNoContent(
    'POST',
    `/stages/${stageId}/groups/${encodeURIComponent(groupId)}/entries/${encodeURIComponent(currentEntryId)}/replace`,
    { replacementEntryId },
  );
}

/** POST /api/stages/{id}/groups/{groupId}/entries → 204 */
export function assignEntriesToGroup(
  stageId: string,
  groupId: string,
  entryIds: readonly string[],
): Promise<void> {
  return sendNoContent(
    'POST',
    `/stages/${stageId}/groups/${encodeURIComponent(groupId)}/entries`,
    { entryIds: [...entryIds] },
  );
}

/** PUT /api/stages/{id}/groups/{groupId}/membership → 204 */
export function setGroupEntries(
  stageId: string,
  groupId: string,
  entryIds: readonly string[],
  expectedEntryIds: readonly string[],
): Promise<void> {
  return sendNoContent(
    'PUT',
    `/stages/${stageId}/groups/${encodeURIComponent(groupId)}/membership`,
    {
      entryIds: [...entryIds],
      expectedEntryIds: [...expectedEntryIds],
    },
  );
}

/** PUT /api/stages/{id}/tie-format-edits → 204 */
export function applyStageTieFormatEdits(
  stageId: string,
  request: ApplyStageTieFormatEditsRequest,
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/tie-format-edits`, request);
}

/** PUT /api/stages/{id}/tie-format → 204 */
export function replaceStageDefaultTieFormat(
  stageId: string,
  request: ReplaceStageDefaultTieFormatRequest,
): Promise<void> {
  return sendNoContent('PUT', `/stages/${stageId}/tie-format`, request);
}

/** PUT /api/stages/{id}/rounds/{roundId}/tie-format → 204 */
export function replaceRoundTieFormat(
  stageId: string,
  roundId: string,
  request: ReplaceRoundTieFormatRequest,
): Promise<void> {
  return sendNoContent(
    'PUT',
    `/stages/${stageId}/rounds/${roundId}/tie-format`,
    request,
  );
}

/** Host GET /api/stages/{id} */
export function fetchStageOverview(stageId: string): Promise<StageOverview> {
  return getJson(`/stages/${stageId}`);
}

/** Host GET /api/stages/{id}/schematic */
export function fetchStageSchematic(stageId: string): Promise<StageSchematic> {
  return getJson(`/stages/${stageId}/schematic`);
}

/** POST /api/stages/{stageId}/fixtures/{fixtureId}/apply-progression → 204 */
export function applyProgressionOutcome(
  stageId: string,
  fixtureId: string,
): Promise<void> {
  return postNoContent(
    `/stages/${stageId}/fixtures/${fixtureId}/apply-progression`,
  );
}

/** POST /api/stages/{stageId}/prepare → 204 (bodyless; Draft → Ready) */
export function prepareStage(stageId: string): Promise<void> {
  return postNoContent(`/stages/${stageId}/prepare`);
}

/** POST /api/stages/{stageId}/start → 204 (bodyless; Ready → Running) */
export function startStage(stageId: string): Promise<void> {
  return postNoContent(`/stages/${stageId}/start`);
}

/** POST /api/stages/{stageId}/complete → 204 (bodyless; Running → Completed) */
export function completeStage(stageId: string): Promise<void> {
  return postNoContent(`/stages/${stageId}/complete`);
}

/** POST /api/stages/{stageId}/revert-to-draft → 204 (Ready → Draft when allowed) */
export function revertStageToDraft(stageId: string): Promise<void> {
  return postNoContent(`/stages/${stageId}/revert-to-draft`);
}

/** POST /api/stages/{stageId}/suspend → 204 (Running → Suspended when allowed) */
export function suspendStage(stageId: string): Promise<void> {
  return postNoContent(`/stages/${stageId}/suspend`);
}

/** POST /api/stages/{stageId}/resume → 204 (Suspended → Running) */
export function resumeStage(stageId: string): Promise<void> {
  return postNoContent(`/stages/${stageId}/resume`);
}

/** POST /api/stages/{stageId}/revert-to-ready → 204 (Running/Suspended → Ready when allowed) */
export function revertStageToReady(stageId: string): Promise<void> {
  return postNoContent(`/stages/${stageId}/revert-to-ready`);
}

/** POST /api/stages/{stageId}/matches/materialize → MaterializeMatchesResponse */
export function materializeMatches(stageId: string): Promise<{
  createdCount: number;
  attachedMatchIds: string[];
  alreadyComplete: boolean;
}> {
  return sendJson('POST', `/stages/${stageId}/matches/materialize`);
}

/** GET /api/stages/{stageId}/swiss/next-round-preview → SwissNextRoundPreviewDto */
export function getSwissNextRoundPreview(
  stageId: string,
): Promise<SwissNextRoundPreview> {
  return getJson<SwissNextRoundPreview>(
    `/stages/${stageId}/swiss/next-round-preview`,
  );
}

/** POST /api/stages/{stageId}/swiss/generate-next-round → GenerateNextRoundResponse */
export function generateNextSwissRound(
  stageId: string,
  previewFingerprint?: string | null,
): Promise<{
  roundIndex: number;
  createdCount: number;
  attachedMatchIds: string[];
  byeEntryId: string | null;
}> {
  const body =
    previewFingerprint != null && previewFingerprint.length > 0
      ? { previewFingerprint }
      : undefined;
  return sendJson('POST', `/stages/${stageId}/swiss/generate-next-round`, body);
}

/** POST /api/stages/{stageId}/matches/dematerialize → DematerializePhaseResponse */
export function dematerializePhase(stageId: string): Promise<{
  removedMatchCount: number;
  removedRoundNumber: number | null;
}> {
  return sendJson('POST', `/stages/${stageId}/matches/dematerialize`);
}

/** POST /api/stages/{stageId}/matches/materialize-from-slots → MaterializeMatchesResponse */
export function materializeCupFromOccupiedSlots(
  stageId: string,
  request: { pairKeys?: string[]; planEntireRound?: boolean } = {},
): Promise<{
  createdCount: number;
  attachedMatchIds: string[];
  alreadyComplete: boolean;
}> {
  return sendJson('POST', `/stages/${stageId}/matches/materialize-from-slots`, {
    pairKeys: request.pairKeys ?? [],
    planEntireRound: request.planEntireRound ?? false,
  });
}

export type CascadeReplaceSurface = 'Slot' | 'Group' | 'Population';

export type CascadeReplaceRequest = {
  target: CascadeReplaceSurface;
  entryId: string;
  slotKey?: string | null;
  groupId?: string | null;
};

export type CascadePlayedMatch = {
  matchId: string;
  stageId: string;
  homeEntryId: string | null;
  awayEntryId: string | null;
  homeName: string | null;
  awayName: string | null;
  stageName: string | null;
  legIndex: number | null;
};

export type CascadeReplacement = {
  stageId: string;
  target: CascadeReplaceSurface;
  slotKey: string | null;
  groupId: string | null;
  previousEntryId: string;
  entryId: string;
};

export type CascadeReplaceResponse = {
  versionToken: string;
  playedMatches: CascadePlayedMatch[];
  replacements: CascadeReplacement[];
};

/** POST /api/stages/{stageId}/resolution/cascade-preview → CascadeReplaceResponse */
export function previewCascadeReplace(
  stageId: string,
  request: CascadeReplaceRequest,
): Promise<CascadeReplaceResponse> {
  return sendJson(
    'POST',
    `/stages/${stageId}/resolution/cascade-preview`,
    request,
  );
}

/** POST /api/stages/{stageId}/resolution/cascade-replace → CascadeReplaceResponse */
export function confirmCascadeReplace(
  stageId: string,
  request: CascadeReplaceRequest & { versionToken: string },
): Promise<CascadeReplaceResponse> {
  return sendJson(
    'POST',
    `/stages/${stageId}/resolution/cascade-replace`,
    request,
  );
}

export type ResolutionReleaseRequest = {
  target: CascadeReplaceSurface;
  entryId: string;
  slotKey?: string | null;
  groupId?: string | null;
};

export type ResolutionReleaseRow = {
  stageId: string;
  target: CascadeReplaceSurface;
  slotKey: string | null;
  groupId: string | null;
  entryId: string;
  entryName?: string | null;
};

export type ResolutionReleaseDetachedMatch = {
  matchId: string;
  stageId: string;
  legIndex: number;
  side: 'Home' | 'Away';
  homeEntryId: string | null;
  awayEntryId: string | null;
  homeName?: string | null;
  awayName?: string | null;
};

export type ResolutionReleaseAffectedOccupant = {
  stageId: string;
  target: CascadeReplaceSurface;
  slotKey: string | null;
  groupId: string | null;
  entryId: string;
  stateBefore: string;
  stateAfter: string;
  entryName?: string | null;
  stageName?: string | null;
  placeLabel?: string | null;
};

export type ResolutionReleaseResponse = {
  versionToken: string;
  releases: ResolutionReleaseRow[];
  detachedMatches: ResolutionReleaseDetachedMatch[];
  affectedOccupants: ResolutionReleaseAffectedOccupant[];
};

/** POST /api/stages/{stageId}/resolution/release-preview → ResolutionReleaseResponse */
export function previewResolutionRelease(
  stageId: string,
  request: ResolutionReleaseRequest,
): Promise<ResolutionReleaseResponse> {
  return sendJson(
    'POST',
    `/stages/${stageId}/resolution/release-preview`,
    request,
  );
}

/** POST /api/stages/{stageId}/resolution/release → ResolutionReleaseResponse */
export function confirmResolutionRelease(
  stageId: string,
  request: ResolutionReleaseRequest & { versionToken: string },
): Promise<ResolutionReleaseResponse> {
  return sendJson('POST', `/stages/${stageId}/resolution/release`, request);
}

export type DefinitiveResolutionReleasePlace = {
  stageId: string;
  target: CascadeReplaceSurface;
  entryId: string;
  slotKey: string | null;
  groupId: string | null;
};

export type DefinitiveResolutionReleaseRow = ResolutionReleaseRow & {
  stageName?: string | null;
  placeLabel?: string | null;
  populationRemoved: boolean;
  sideEffect: boolean;
};

export type DefinitiveResolutionReleaseExclusion = {
  stageId: string;
  target: CascadeReplaceSurface;
  slotKey: string | null;
  groupId: string | null;
  entryId: string;
  entryName?: string | null;
  stageName?: string | null;
  placeLabel?: string | null;
  code: string;
};

export type DefinitiveResolutionReleaseResponse = {
  versionToken: string;
  releases: DefinitiveResolutionReleaseRow[];
  detachedMatches: ResolutionReleaseDetachedMatch[];
  exclusions: DefinitiveResolutionReleaseExclusion[];
  affectedOccupants: ResolutionReleaseAffectedOccupant[];
};

/** POST /api/stages/{sourceId}/resolution/release-definitive-preview */
export function previewDefinitiveResolutionRelease(
  sourceId: string,
  request: { destinationStageId: string | null },
): Promise<DefinitiveResolutionReleaseResponse> {
  return sendJson(
    'POST',
    `/stages/${sourceId}/resolution/release-definitive-preview`,
    request,
  );
}

/** POST /api/stages/{destinationId}/resolution/release-definitive-deleted-preview */
export function previewDeletedSourceDefinitiveRelease(
  destinationId: string,
): Promise<DefinitiveResolutionReleaseResponse> {
  return sendJson(
    'POST',
    `/stages/${destinationId}/resolution/release-definitive-deleted-preview`,
    {},
  );
}

/** POST /api/stages/{destinationId}/resolution/release-definitive-deleted */
export function confirmDeletedSourceDefinitiveRelease(
  destinationId: string,
  request: {
    versionToken: string;
    places: DefinitiveResolutionReleasePlace[];
  },
): Promise<DefinitiveResolutionReleaseResponse> {
  return sendJson(
    'POST',
    `/stages/${destinationId}/resolution/release-definitive-deleted`,
    request,
  );
}

/** POST /api/stages/{sourceId}/resolution/release-definitive */
export function confirmDefinitiveResolutionRelease(
  sourceId: string,
  request: {
    destinationStageId: string | null;
    versionToken: string;
    places: DefinitiveResolutionReleasePlace[];
  },
): Promise<DefinitiveResolutionReleaseResponse> {
  return sendJson(
    'POST',
    `/stages/${sourceId}/resolution/release-definitive`,
    request,
  );
}

/** POST /api/stages/{stageId}/qualification/apply → QualificationApplyResponse */
export function applyQualification(
  stageId: string,
): Promise<{ appliedCount: number; assignments: unknown[] }> {
  return sendJson('POST', `/stages/${stageId}/qualification/apply`);
}
