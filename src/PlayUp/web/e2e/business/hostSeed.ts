import type { APIRequestContext } from '@playwright/test';

const DEFAULT_API_BASE = 'http://127.0.0.1:5287';

export function playUpApiBase(): string {
  const host =
    process.env.PLAYUP_API_URL?.replace(/\/$/, '') ?? DEFAULT_API_BASE;
  return `${host}/api`;
}

type CompetitionListItem = {
  id: string;
  name: string;
  status: string;
};

type MatchHubView = {
  stages: {
    stageId: string;
    matches: { matchId: string; status: string }[];
  }[];
};

const CUP_COMPOSITION_COMPLETE_NAME = 'Coupe — composition complète';
const SWISS_READY_DISPLAY_NAME = 'Suisse Ready';
/** Host CI may omit swiss-ready DevRunner seed — tests create this Draft Swiss 8 fixture via API. */
const SWISS_E2E_TOUR_ONE_FIXTURE_NAME = 'E2E — Swiss tour 1 (Host API)';
const SWISS_E2E_FIVE_TEAM_FIXTURE_NAME =
  'E2E — Swiss tour 1 (5 teams, Host API)';
const RECETTE_G1_GROUPS_NAME = 'RECETTE G1 — Groups 0/6 actionable';

type StructureView = {
  format: { primaryStageId?: string | null };
  readiness: { attachedMatchCount: number };
  stages: {
    stageId: string;
    name?: string;
    drawExecutionBadge?: string | null;
  }[];
};

type MaterializeMatchesResponse = {
  createdCount: number;
  alreadyComplete: boolean;
  attachedMatchIds: string[];
};

type DrawSummary = {
  drawId: string;
};

type DrawGeneration = {
  isResolved: boolean;
};

export async function findRecetteG1GroupsCompetition(
  request: APIRequestContext,
): Promise<CompetitionListItem> {
  const response = await request.get(`${playUpApiBase()}/competitions`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/competitions failed (${response.status()}). Is Host running at ${playUpApiBase()}?`,
    );
  }

  const list = (await response.json()) as CompetitionListItem[];
  const hit = list.find((c) => c.name === RECETTE_G1_GROUPS_NAME);
  if (!hit) {
    throw new Error(
      `Competition "${RECETTE_G1_GROUPS_NAME}" not found. Seed with DevRunner: --reset --scenarios structure-materialize-recette`,
    );
  }
  return hit;
}

let swissTourOneFixtureCompetitionId: string | null = null;
let swissFiveTeamFixtureCompetitionId: string | null = null;

type StructureWire = {
  format: { primaryStageId?: string | null };
  participants: { entries: { entryId: string }[] };
  stages?: { stageId: string; name?: string }[];
};

async function findCompetitionByName(
  request: APIRequestContext,
  name: string,
): Promise<CompetitionListItem | null> {
  const response = await request.get(`${playUpApiBase()}/competitions`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/competitions failed (${response.status()}). Is Host running at ${playUpApiBase()}?`,
    );
  }
  const list = (await response.json()) as CompetitionListItem[];
  return list.find((c) => c.name === name) ?? null;
}

/**
 * Draft Swiss 8×3 with draw rules and full composition — no dependency on DevRunner swiss-ready.
 */
export async function ensureSwissTourOneHostFixture(
  request: APIRequestContext,
): Promise<{ competitionId: string; stageId: string }> {
  if (swissTourOneFixtureCompetitionId != null) {
    const stageId = await getPrimaryStageId(
      request,
      swissTourOneFixtureCompetitionId,
    );
    return {
      competitionId: swissTourOneFixtureCompetitionId,
      stageId,
    };
  }

  let competition = await findCompetitionByName(
    request,
    SWISS_E2E_TOUR_ONE_FIXTURE_NAME,
  );
  if (competition == null) {
    const create = await request.post(`${playUpApiBase()}/competitions`, {
      data: { name: SWISS_E2E_TOUR_ONE_FIXTURE_NAME },
    });
    if (!create.ok()) {
      const body = await create.text();
      throw new Error(
        `POST /api/competitions failed (${create.status()}): ${body}`,
      );
    }
    competition = (await create.json()) as CompetitionListItem;
  }

  const competitionId = competition.id;
  let structure = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!structure.ok()) {
    const body = await structure.text();
    throw new Error(`GET structure failed (${structure.status()}): ${body}`);
  }
  let view = (await structure.json()) as StructureWire;
  const teamTarget = 8;
  const existingStageId = view.format.primaryStageId;
  if (
    existingStageId != null &&
    existingStageId.length > 0 &&
    (view.participants?.entries?.length ?? 0) >= teamTarget
  ) {
    swissTourOneFixtureCompetitionId = competitionId;
    return { competitionId, stageId: existingStageId };
  }
  while ((view.participants?.entries?.length ?? 0) < teamTarget) {
    const index = (view.participants?.entries?.length ?? 0) + 1;
    const add = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/entries`,
      { data: { displayName: `Swiss team ${index}` } },
    );
    if (!add.ok()) {
      const body = await add.text();
      throw new Error(`POST entry failed (${add.status()}): ${body}`);
    }
    view = (await add.json()) as StructureWire;
  }

  const configure = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
    {
      data: {
        format: 'Swiss',
        swissRoundCount: 3,
        swissTeamCount: teamTarget,
      },
    },
  );
  if (!configure.ok()) {
    const body = await configure.text();
    throw new Error(`POST structure failed (${configure.status()}): ${body}`);
  }
  const configured = (await configure.json()) as { structure?: StructureWire };
  view = configured.structure ?? (configured as unknown as StructureWire);
  const stageId = view.format.primaryStageId;
  if (stageId == null || stageId.length === 0) {
    throw new Error('Swiss fixture missing primaryStageId after configure');
  }

  const entryIds = view.participants.entries.map((row) => row.entryId);
  const affect = await request.put(
    `${playUpApiBase()}/stages/${stageId}/manual-entries`,
    { data: { entryIds, expectedEntryIds: [] } },
  );
  if (!affect.ok()) {
    const body = await affect.text();
    throw new Error(`PUT affectation failed (${affect.status()}): ${body}`);
  }

  const drawRules = await request.put(
    `${playUpApiBase()}/stages/${stageId}/draw-rules`,
    { data: { clear: false, mode: 'Random' } },
  );
  if (!drawRules.ok()) {
    const body = await drawRules.text();
    throw new Error(`PUT draw-rules failed (${drawRules.status()}): ${body}`);
  }

  swissTourOneFixtureCompetitionId = competitionId;
  return { competitionId, stageId };
}

/** Draft Swiss 5×3 with draw rules — 2 entry pairs + Exempt case when filled. */
export async function ensureSwissFiveTeamHostFixture(
  request: APIRequestContext,
): Promise<{ competitionId: string; stageId: string }> {
  if (swissFiveTeamFixtureCompetitionId != null) {
    return {
      competitionId: swissFiveTeamFixtureCompetitionId,
      stageId: await getPrimaryStageId(
        request,
        swissFiveTeamFixtureCompetitionId,
      ),
    };
  }

  let competition = await findCompetitionByName(
    request,
    SWISS_E2E_FIVE_TEAM_FIXTURE_NAME,
  );
  if (competition == null) {
    const create = await request.post(`${playUpApiBase()}/competitions`, {
      data: { name: SWISS_E2E_FIVE_TEAM_FIXTURE_NAME },
    });
    if (!create.ok()) {
      throw new Error(
        `POST /api/competitions failed (${create.status()}): ${await create.text()}`,
      );
    }
    competition = (await create.json()) as CompetitionListItem;
  }

  const competitionId = competition.id;
  let structure = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!structure.ok()) {
    throw new Error(`GET structure failed (${structure.status()})`);
  }
  let view = (await structure.json()) as StructureWire;
  const teamTarget = 5;
  const existingFiveStageId = view.format.primaryStageId;
  if (
    existingFiveStageId != null &&
    existingFiveStageId.length > 0 &&
    (view.participants?.entries?.length ?? 0) >= teamTarget
  ) {
    swissFiveTeamFixtureCompetitionId = competitionId;
    return { competitionId, stageId: existingFiveStageId };
  }
  while ((view.participants?.entries?.length ?? 0) < teamTarget) {
    const index = (view.participants?.entries?.length ?? 0) + 1;
    const add = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/entries`,
      { data: { displayName: `Swiss5 team ${index}` } },
    );
    if (!add.ok()) {
      throw new Error(
        `POST entry failed (${add.status()}): ${await add.text()}`,
      );
    }
    view = (await add.json()) as StructureWire;
  }

  const configure = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
    {
      data: {
        format: 'Swiss',
        swissRoundCount: 3,
        swissTeamCount: teamTarget,
      },
    },
  );
  if (!configure.ok()) {
    throw new Error(
      `POST structure failed (${configure.status()}): ${await configure.text()}`,
    );
  }
  const configured = (await configure.json()) as { structure?: StructureWire };
  view = configured.structure ?? (configured as unknown as StructureWire);
  const stageId = view.format.primaryStageId;
  if (stageId == null || stageId.length === 0) {
    throw new Error('Swiss five-team fixture missing primaryStageId');
  }

  const entryIds = view.participants.entries.map((row) => row.entryId);
  await sendOk(request, 'PUT', `/stages/${stageId}/manual-entries`, {
    entryIds,
    expectedEntryIds: [],
  });
  await sendOk(request, 'PUT', `/stages/${stageId}/draw-rules`, {
    clear: false,
    mode: 'Random',
  });

  swissFiveTeamFixtureCompetitionId = competitionId;
  return { competitionId, stageId };
}

export async function prepareCompetitionAndStageReady(
  request: APIRequestContext,
  competitionId: string,
  stageId: string,
): Promise<void> {
  const competitions = await request.get(`${playUpApiBase()}/competitions`);
  const competition = (
    (await competitions.json()) as CompetitionListItem[]
  ).find((row) => row.id === competitionId);
  const structure = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  const view = (await structure.json()) as {
    stages?: { stageId: string; status: string }[];
  };
  const stage = view.stages?.find((row) => row.stageId === stageId);
  if (competition?.status === 'Ready' && stage?.status === 'Ready') {
    return;
  }
  await sendOk(request, 'POST', `/stages/${stageId}/prepare`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
}

export async function assignStageSlotEntry(
  request: APIRequestContext,
  stageId: string,
  slotKey: string,
  entryId: string,
  expectedEntryId: string | null = null,
): Promise<void> {
  await sendOk(
    request,
    'PUT',
    `/stages/${stageId}/slots/${encodeURIComponent(slotKey)}/assignment`,
    { entryId, expectedEntryId },
  );
}

export async function materializeEntryRoundFromSlots(
  request: APIRequestContext,
  stageId: string,
): Promise<void> {
  await sendOk(
    request,
    'POST',
    `/stages/${stageId}/matches/materialize-from-slots`,
    {},
  );
}

export async function findSwissReadyCompetition(
  request: APIRequestContext,
): Promise<CompetitionListItem> {
  const response = await request.get(`${playUpApiBase()}/competitions`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/competitions failed (${response.status()}). Is Host running at ${playUpApiBase()}?`,
    );
  }

  const list = (await response.json()) as CompetitionListItem[];
  const hit = list.find((c) => c.name === SWISS_READY_DISPLAY_NAME);
  if (!hit) {
    throw new Error(
      `Competition "${SWISS_READY_DISPLAY_NAME}" not found. Seed with DevRunner: --reset --scenarios swiss-ready`,
    );
  }
  return hit;
}

export async function findCupCompositionCompleteCompetition(
  request: APIRequestContext,
): Promise<CompetitionListItem> {
  const response = await request.get(`${playUpApiBase()}/competitions`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/competitions failed (${response.status()}). Is Host running at ${playUpApiBase()}?`,
    );
  }

  const list = (await response.json()) as CompetitionListItem[];
  const hit = list.find((c) => c.name === CUP_COMPOSITION_COMPLETE_NAME);
  if (!hit) {
    throw new Error(
      `Competition "${CUP_COMPOSITION_COMPLETE_NAME}" not found. Seed with DevRunner: --reset --scenarios cup-composition-complete`,
    );
  }
  return hit;
}

export async function getPrimaryStageId(
  request: APIRequestContext,
  competitionId: string,
): Promise<string> {
  const response = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `GET /api/competitions/${competitionId}/structure failed (${response.status()}): ${body}`,
    );
  }

  const view = (await response.json()) as StructureView;
  const stageId = view.format.primaryStageId?.trim();
  if (!stageId) {
    throw new Error(
      `Structure view has no primaryStageId for competition ${competitionId}`,
    );
  }
  return stageId;
}

export async function getStructureMaterializationState(
  request: APIRequestContext,
  competitionId: string,
): Promise<{ stageId: string; attachedMatchCount: number }> {
  const response = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `GET /api/competitions/${competitionId}/structure failed (${response.status()}): ${body}`,
    );
  }

  const view = (await response.json()) as StructureView;
  const stageId = view.format.primaryStageId?.trim();
  if (!stageId) {
    throw new Error(
      `Structure view has no primaryStageId for competition ${competitionId}`,
    );
  }

  return {
    stageId,
    attachedMatchCount: view.readiness.attachedMatchCount,
  };
}

export async function runGroupsMaterializeMatches(
  request: APIRequestContext,
  stageId: string,
): Promise<MaterializeMatchesResponse> {
  const response = await request.post(
    `${playUpApiBase()}/stages/${stageId}/matches/materialize`,
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `POST /api/stages/${stageId}/matches/materialize failed (${response.status()}): ${body}`,
    );
  }

  return (await response.json()) as MaterializeMatchesResponse;
}

export async function runCupSlotDrawPublishAndApply(
  request: APIRequestContext,
  stageId: string,
): Promise<void> {
  const create = await request.post(
    `${playUpApiBase()}/stages/${stageId}/draws`,
    {
      data: { kind: 'Slot' },
    },
  );
  if (!create.ok()) {
    const body = await create.text();
    throw new Error(
      `POST /api/stages/${stageId}/draws failed (${create.status()}): ${body}`,
    );
  }
  const draw = (await create.json()) as DrawSummary;

  const inputs = await request.post(
    `${playUpApiBase()}/stages/${stageId}/draws/${draw.drawId}/inputs`,
  );
  if (!inputs.ok()) {
    const body = await inputs.text();
    throw new Error(`POST .../inputs failed (${inputs.status()}): ${body}`);
  }

  const generate = await request.post(
    `${playUpApiBase()}/stages/${stageId}/draws/${draw.drawId}/generate`,
  );
  if (!generate.ok()) {
    const body = await generate.text();
    throw new Error(`POST .../generate failed (${generate.status()}): ${body}`);
  }
  const generation = (await generate.json()) as DrawGeneration;
  if (!generation.isResolved) {
    throw new Error('Draw generate did not resolve (isResolved=false)');
  }

  const publishAndApply = await request.post(
    `${playUpApiBase()}/stages/${stageId}/draws/${draw.drawId}/publish-and-apply`,
  );
  if (!publishAndApply.ok()) {
    const body = await publishAndApply.text();
    throw new Error(
      `POST .../publish-and-apply failed (${publishAndApply.status()}): ${body}`,
    );
  }
}

type StageDrawWire = {
  id: string;
  status: string;
};

type StageDrawOverviewWire = StageDrawWire & {
  actions?: {
    release?: {
      releasableCount?: number;
      state?: string;
    };
  };
};

type StageOverviewWire = {
  status?: string;
  readiness?: { attachedMatchCount: number };
  draws?: StageDrawOverviewWire[];
  slots?: { slotKey: string; entryId: string | null }[];
  releaseCandidateDrawId?: string | null;
};

async function resetStageMatchesAndExploitation(
  request: APIRequestContext,
  stageId: string,
): Promise<void> {
  let overview = await getStageOverview(request, stageId);
  if (overview.status === 'Running') {
    await sendOk(request, 'POST', `/stages/${stageId}/revert-to-ready`);
  }

  const dematerialize = await request.post(
    `${playUpApiBase()}/stages/${stageId}/matches/dematerialize`,
  );
  if (
    !dematerialize.ok() &&
    dematerialize.status() !== 409 &&
    dematerialize.status() !== 404 &&
    dematerialize.status() !== 400
  ) {
    const body = await dematerialize.text();
    throw new Error(
      `POST /api/stages/${stageId}/matches/dematerialize failed (${dematerialize.status()}): ${body}`,
    );
  }
}

/**
 * API and UI specs share one seeded cup. Reset draw state before each test.
 *
 * Cancels every non-cancelled draw on the stage, including draws already
 * applied (`Applied`), then releases aligned placements. UI specs apply a draw;
 * without this teardown the next spec (API or UI, in either order) would not
 * start from the seeded pending-draw scenario.
 */
export async function ensureStageSlotDrawPending(
  request: APIRequestContext,
  stageId: string,
): Promise<void> {
  await resetStageMatchesAndExploitation(request, stageId);
  const before = await getStageOverview(request, stageId);

  for (const draw of before.draws ?? []) {
    if (draw.status === 'Cancelled') {
      continue;
    }

    const cancel = await request.post(
      `${playUpApiBase()}/stages/${stageId}/draws/${draw.id}/cancel`,
    );
    if (!cancel.ok() && cancel.status() !== 409) {
      const body = await cancel.text();
      throw new Error(
        `POST .../draws/${draw.id}/cancel failed (${cancel.status()}): ${body}`,
      );
    }
  }

  for (let pass = 0; pass < 6; pass++) {
    const overview = await getStageOverview(request, stageId);
    const cancelledDraws = [...(overview.draws ?? [])]
      .filter((draw) => draw.status === 'Cancelled')
      .reverse();
    let released = false;
    for (const draw of cancelledDraws) {
      if ((draw.actions?.release?.releasableCount ?? 0) <= 0) {
        continue;
      }

      const release = await request.post(
        `${playUpApiBase()}/stages/${stageId}/draws/${draw.id}/release-aligned-placements`,
      );
      if (release.ok()) {
        released = true;
        continue;
      }
      if (release.status() !== 409 && release.status() !== 404) {
        const body = await release.text();
        throw new Error(
          `POST .../draws/${draw.id}/release-aligned-placements failed (${release.status()}): ${body}`,
        );
      }
    }

    const occupiedSlots =
      overview.slots?.filter((slot) => slot.entryId != null).length ?? 0;
    const pendingDraws = (overview.draws ?? []).some(
      (draw) => draw.status === 'Draft' || draw.status === 'Published',
    );
    if (occupiedSlots === 0 && !pendingDraws) {
      return;
    }

    if (!released) {
      break;
    }
  }

  let finalOverview = await getStageOverview(request, stageId);
  for (const slot of finalOverview.slots ?? []) {
    if (slot.entryId == null) {
      continue;
    }

    const cleared = await request.delete(
      `${playUpApiBase()}/stages/${stageId}/slots/${encodeURIComponent(slot.slotKey)}/assignment?expectedEntryId=${encodeURIComponent(slot.entryId)}`,
    );
    if (!cleared.ok() && cleared.status() !== 409) {
      const body = await cleared.text();
      throw new Error(
        `DELETE slot assignment ${slot.slotKey} failed (${cleared.status()}): ${body}`,
      );
    }
  }

  finalOverview = await getStageOverview(request, stageId);
  const remainingOccupied =
    finalOverview.slots?.filter((slot) => slot.entryId != null).length ?? 0;
  if (remainingOccupied > 0) {
    throw new Error(
      `Stage ${stageId} still has ${remainingOccupied} occupied slots after draw teardown`,
    );
  }
}

export async function ensureCupCompositionDrawPending(
  request: APIRequestContext,
): Promise<void> {
  const competition = await findCupCompositionCompleteCompetition(request);
  const stageId = await getPrimaryStageId(request, competition.id);
  await ensureStageSlotDrawPending(request, stageId);
}

/**
 * API and UI specs share RECETTE G1. Drop attached matches so materialize
 * starts from 0/6 again.
 */
export async function ensureGroupsMaterializePending(
  request: APIRequestContext,
): Promise<void> {
  const competition = await findRecetteG1GroupsCompetition(request);
  const before = await getStructureMaterializationState(
    request,
    competition.id,
  );
  if (before.attachedMatchCount === 0) {
    return;
  }

  const response = await request.post(
    `${playUpApiBase()}/stages/${before.stageId}/matches/dematerialize`,
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `POST /api/stages/${before.stageId}/matches/dematerialize failed (${response.status()}): ${body}`,
    );
  }

  const after = await getStructureMaterializationState(request, competition.id);
  if (after.attachedMatchCount !== 0) {
    throw new Error(
      `Expected 0 attached matches after dematerialize, got ${after.attachedMatchCount}`,
    );
  }
}

async function getStageOverview(
  request: APIRequestContext,
  stageId: string,
): Promise<StageOverviewWire> {
  const response = await request.get(`${playUpApiBase()}/stages/${stageId}`);
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `GET /api/stages/${stageId} failed (${response.status()}): ${body}`,
    );
  }

  return (await response.json()) as StageOverviewWire;
}

export async function expectCupDrawAppliedOnStructure(
  request: APIRequestContext,
  competitionId: string,
): Promise<void> {
  const response = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(`GET structure failed (${response.status()}): ${body}`);
  }

  const view = (await response.json()) as StructureView;
  const applied = view.stages.some(
    (stage) => stage.drawExecutionBadge === 'Applied',
  );
  if (!applied) {
    throw new Error(
      `Expected drawExecutionBadge Applied on structure for competition ${competitionId}`,
    );
  }
}

const RECETTE_FRESHNESS_ACTIONS_NAME = 'RECETTE — Actions de fraîcheur';

const RECETTE_T3_SCORE_UPSTREAM_NAME = 'RECETTE T3 — Score upstream fraîcheur';

export async function findFreshnessActionsRecetteCompetition(
  request: APIRequestContext,
): Promise<CompetitionListItem> {
  const response = await request.get(`${playUpApiBase()}/competitions`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/competitions failed (${response.status()}). Is Host running at ${playUpApiBase()}?`,
    );
  }

  const list = (await response.json()) as CompetitionListItem[];
  const hit = list.find((c) => c.name === RECETTE_FRESHNESS_ACTIONS_NAME);
  if (!hit) {
    throw new Error(
      `Competition "${RECETTE_FRESHNESS_ACTIONS_NAME}" not found. Seed with DevRunner: --reset --scenarios freshness-actions-recette`,
    );
  }
  return hit;
}

export async function findResolutionFreshnessScoreUpstreamCompetition(
  request: APIRequestContext,
): Promise<CompetitionListItem> {
  const response = await request.get(`${playUpApiBase()}/competitions`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/competitions failed (${response.status()}). Is Host running at ${playUpApiBase()}?`,
    );
  }

  const list = (await response.json()) as CompetitionListItem[];
  const hit = list.find((c) => c.name === RECETTE_T3_SCORE_UPSTREAM_NAME);
  if (!hit) {
    throw new Error(
      `Competition "${RECETTE_T3_SCORE_UPSTREAM_NAME}" not found. Seed with DevRunner: --reset --scenarios resolution-freshness-qual-slot`,
    );
  }
  return hit;
}

export async function getStageIdByName(
  request: APIRequestContext,
  competitionId: string,
  stageName: string,
): Promise<string> {
  const response = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `GET /api/competitions/${competitionId}/structure failed (${response.status()}): ${body}`,
    );
  }

  const view = (await response.json()) as StructureView;
  const stage = view.stages.find((s) => s.name === stageName);
  if (!stage?.stageId) {
    throw new Error(
      `Stage "${stageName}" not found on structure for competition ${competitionId}`,
    );
  }
  return stage.stageId;
}

export async function findFirstFinishedMatchOnStage(
  request: APIRequestContext,
  stageId: string,
): Promise<string> {
  const response = await request.get(
    `${playUpApiBase()}/stages/${stageId}/matches`,
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `GET /api/stages/${stageId}/matches failed (${response.status()}): ${body}`,
    );
  }

  const matches = (await response.json()) as {
    matchId: string;
    status: string;
  }[];
  const finished = matches.find((m) => m.status === 'Finished');
  if (!finished) {
    throw new Error(`No Finished match on stage ${stageId}`);
  }
  return finished.matchId;
}

export async function readFinishedMatchScore(
  request: APIRequestContext,
  matchId: string,
): Promise<{ homeGoals: number; awayGoals: number }> {
  const response = await request.get(`${playUpApiBase()}/matches/${matchId}`);
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `GET /api/matches/${matchId} failed (${response.status()}): ${body}`,
    );
  }
  const match = (await response.json()) as {
    result?: { homeGoals: number; awayGoals: number };
  };
  const homeGoals = match.result?.homeGoals;
  const awayGoals = match.result?.awayGoals;
  if (homeGoals == null || awayGoals == null) {
    throw new Error(`Match ${matchId} has no result`);
  }
  return { homeGoals, awayGoals };
}

/** The result and teams a correction of this match is based on. */
async function readExpectedResult(request: APIRequestContext, matchId: string) {
  const response = await request.get(`${playUpApiBase()}/matches/${matchId}`);
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `GET /api/matches/${matchId} failed (${response.status()}): ${body}`,
    );
  }
  const match = (await response.json()) as {
    result: Record<string, unknown>;
    home: { entryId: string };
    away: { entryId: string };
  };
  return {
    ...match.result,
    homeEntryId: match.home.entryId,
    awayEntryId: match.away.entryId,
  };
}

export async function correctFinishedMatchResult(
  request: APIRequestContext,
  matchId: string,
  homeGoals: number,
  awayGoals: number,
): Promise<void> {
  const expectedResult = await readExpectedResult(request, matchId);
  const response = await request.put(
    `${playUpApiBase()}/matches/${matchId}/result`,
    {
      data: {
        type: 'Played',
        homeGoals,
        awayGoals,
        expectedResult,
      },
    },
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `PUT /api/matches/${matchId}/result failed (${response.status()}): ${body}`,
    );
  }
}

export type IsolatedReleaseCompetition = {
  competitionId: string;
  stageId: string;
  team: string;
  matchLabel: string | null;
};

/**
 * A competition created for one release walkthrough. A retry builds another
 * competition, so a previous release cannot empty the place under test.
 * Nord is qualified while a win meets the points condition, then the score
 * becomes a draw and the place is unconfirmed again.
 */
export async function createIsolatedReleaseCompetition(
  request: APIRequestContext,
  withMatch: boolean,
): Promise<IsolatedReleaseCompetition> {
  const competitionId = await postId(request, '/competitions', {
    name: `Libérer ${crypto.randomUUID()}`,
  });
  const nord = await addNamedEntry(request, competitionId, 'Nord');
  const est = await addNamedEntry(request, competitionId, 'Est');
  const sourceId = await addStage(request, competitionId, {
    format: 'Championship',
    name: 'Source',
    matchGenerationFormat: 'SingleRoundRobin',
  });
  const stageId = await addStage(request, competitionId, {
    format: 'Cup',
    name: withMatch ? 'Généré' : 'Vide',
    bracketSize: 2,
  });

  await sendOk(request, 'PUT', `/stages/${sourceId}/manual-entries`, {
    entryIds: [nord, est],
    expectedEntryIds: [],
  });
  await sendOk(request, 'PUT', `/stages/${sourceId}/qualification-rules`, {
    expectedVersion: await stageRulesVersion(
      request,
      sourceId,
      'qualificationRulesVersion',
    ),
    intents: [
      {
        ...intent(1, 1, stageId, 'S1'),
        minimumPoints: 3,
      },
      ...(withMatch ? [intent(2, 2, stageId, 'S2')] : []),
    ],
  });
  await sendOk(request, 'POST', `/stages/${sourceId}/prepare`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
  await sendOk(request, 'POST', `/stages/${sourceId}/matches/materialize`);
  await sendOk(request, 'POST', `/stages/${sourceId}/start`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/start`);

  const sourceMatch = await readStageMatch(request, sourceId);
  const nordAtHome = sourceMatch.homeEntryId === nord;
  await sendOk(request, 'POST', `/matches/${sourceMatch.matchId}/start`);
  await sendOk(request, 'POST', `/matches/${sourceMatch.matchId}/finish`, {
    type: 'Played',
    homeGoals: nordAtHome ? 2 : 0,
    awayGoals: nordAtHome ? 0 : 2,
    expectedRunningScore: { homeGoals: 0, awayGoals: 0 },
  });
  await sendOk(request, 'POST', `/stages/${sourceId}/qualification/apply`);
  if (withMatch) {
    await sendOk(request, 'POST', `/stages/${stageId}/prepare`);
    await sendOk(
      request,
      'POST',
      `/stages/${stageId}/matches/materialize-from-slots`,
      { pairKeys: ['P1'] },
    );
  }
  await sendOk(request, 'PUT', `/matches/${sourceMatch.matchId}/result`, {
    type: 'Played',
    homeGoals: 1,
    awayGoals: 1,
    expectedResult: await readExpectedResult(request, sourceMatch.matchId),
  });

  return {
    competitionId,
    stageId,
    team: 'Nord',
    matchLabel: withMatch ? 'Nord – Est' : null,
  };
}

/**
 * A championship created for one match walkthrough: matches planned, competition
 * and stage Ready. A retry builds another competition.
 */
export async function createReadyChampionshipCompetition(
  request: APIRequestContext,
): Promise<{ id: string }> {
  const competitionId = await postId(request, '/competitions', {
    name: `Championnat Ready ${crypto.randomUUID()}`,
  });
  const nord = await addNamedEntry(request, competitionId, 'Nord');
  const est = await addNamedEntry(request, competitionId, 'Est');
  const stageId = await addStage(request, competitionId, {
    format: 'Championship',
    name: 'Championnat',
    matchGenerationFormat: 'SingleRoundRobin',
  });

  await sendOk(request, 'PUT', `/stages/${stageId}/manual-entries`, {
    entryIds: [nord, est],
    expectedEntryIds: [],
  });
  await sendOk(request, 'POST', `/stages/${stageId}/prepare`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
  await sendOk(request, 'POST', `/stages/${stageId}/matches/materialize`);

  return { id: competitionId };
}

/**
 * A running league whose winner is applied to the first place of a final, so
 * the occupant starts current. A retry builds another competition, so a previous
 * rule replacement cannot leave the place already stale.
 */
export async function createQualSlotFreshnessCompetition(
  request: APIRequestContext,
): Promise<{ competitionId: string; leagueId: string; terminalId: string }> {
  const competitionId = await postId(request, '/competitions', {
    name: `Fraîcheur ${crypto.randomUUID()}`,
  });
  const nord = await addNamedEntry(request, competitionId, 'Nord');
  const est = await addNamedEntry(request, competitionId, 'Est');
  const leagueId = await addStage(request, competitionId, {
    format: 'Championship',
    name: 'League',
    matchGenerationFormat: 'SingleRoundRobin',
  });
  const terminalId = await addStage(request, competitionId, {
    format: 'Cup',
    name: 'Terminal',
    bracketSize: 2,
  });

  await sendOk(request, 'PUT', `/stages/${leagueId}/manual-entries`, {
    entryIds: [nord, est],
    expectedEntryIds: [],
  });
  await sendOk(request, 'PUT', `/stages/${leagueId}/qualification-rules`, {
    expectedVersion: await stageRulesVersion(
      request,
      leagueId,
      'qualificationRulesVersion',
    ),
    intents: [intent(1, 1, terminalId, 'S1')],
  });
  await sendOk(request, 'POST', `/stages/${leagueId}/prepare`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
  await sendOk(request, 'POST', `/stages/${leagueId}/matches/materialize`);
  await sendOk(request, 'POST', `/stages/${leagueId}/start`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/start`);

  const match = await readStageMatch(request, leagueId);
  await sendOk(request, 'POST', `/matches/${match.matchId}/start`);
  await sendOk(request, 'POST', `/matches/${match.matchId}/finish`, {
    type: 'Played',
    homeGoals: 2,
    awayGoals: 0,
    expectedRunningScore: { homeGoals: 0, awayGoals: 0 },
  });
  await sendOk(request, 'POST', `/stages/${leagueId}/qualification/apply`);

  return { competitionId, leagueId, terminalId };
}

export type DefinitiveSelectionCompetition = {
  competitionId: string;
  sourceId: string;
  destinationId: string;
  team: string;
  cupEntryIds: string[];
};

/**
 * Finished league, overall places 1–4, four teams. The fourth is withdrawn
 * afterwards, so that place is an empty selection on a completed source.
 * A group ranking does not shrink when a team withdraws, and an empty
 * selection cannot be applied, so the path is overall and the destination
 * is a cup slot — manual placement can fill it once the source is completed.
 */
export async function createDefinitiveSelectionCompetition(
  request: APIRequestContext,
): Promise<DefinitiveSelectionCompetition> {
  const competitionId = await postId(request, '/competitions', {
    name: `Définitif ${crypto.randomUUID()}`,
  });
  const nord = await addNamedEntry(request, competitionId, 'Nord');
  const est = await addNamedEntry(request, competitionId, 'Est');
  const sud = await addNamedEntry(request, competitionId, 'Sud');
  const ouest = await addNamedEntry(request, competitionId, 'Ouest');
  const sourceId = await addStage(request, competitionId, {
    format: 'Championship',
    name: 'Ligue',
    matchGenerationFormat: 'SingleRoundRobin',
  });
  const destinationId = await addStage(request, competitionId, {
    format: 'Cup',
    name: 'Tableau',
    bracketSize: 4,
  });

  await sendOk(request, 'PUT', `/stages/${sourceId}/manual-entries`, {
    entryIds: [nord, est, sud, ouest],
    expectedEntryIds: [],
  });
  await sendOk(request, 'PUT', `/stages/${sourceId}/qualification-rules`, {
    expectedVersion: await stageRulesVersion(
      request,
      sourceId,
      'qualificationRulesVersion',
    ),
    intents: [
      {
        intentId: crypto.randomUUID(),
        order: 1,
        sourceKind: 'Overall',
        positionFrom: 1,
        positionTo: 4,
        destinationStageId: destinationId,
        destinationSlotKeys: ['S1', 'S2', 'S3', 'S4'],
      },
    ],
  });
  await sendOk(request, 'POST', `/stages/${sourceId}/prepare`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
  await sendOk(request, 'POST', `/stages/${sourceId}/matches/materialize`);
  await sendOk(request, 'POST', `/stages/${sourceId}/start`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/start`);

  const strength = new Map<string, number>([
    [nord, 4],
    [est, 3],
    [sud, 2],
    [ouest, 1],
  ]);
  for (const match of await readStageMatches(request, sourceId)) {
    const home = strength.get(match.homeEntryId) ?? 0;
    const away = strength.get(match.awayEntryId) ?? 0;
    const homeWins = home > away;
    await sendOk(request, 'POST', `/matches/${match.matchId}/start`);
    await sendOk(request, 'POST', `/matches/${match.matchId}/finish`, {
      type: 'Played',
      homeGoals: homeWins ? 1 : 0,
      awayGoals: homeWins ? 0 : 1,
      expectedRunningScore: { homeGoals: 0, awayGoals: 0 },
    });
  }

  await sendOk(request, 'POST', `/stages/${sourceId}/qualification/apply`);
  await sendOk(request, 'POST', `/stages/${sourceId}/complete`);
  await sendOk(
    request,
    'POST',
    `/competitions/${competitionId}/entries/${ouest}/withdraw`,
  );

  return {
    competitionId,
    sourceId,
    destinationId,
    team: 'Ouest',
    cupEntryIds: [nord, est, sud, ouest],
  };
}

async function readStageMatches(
  request: APIRequestContext,
  stageId: string,
): Promise<{ matchId: string; homeEntryId: string; awayEntryId: string }[]> {
  const response = await request.get(
    `${playUpApiBase()}/stages/${stageId}/matches`,
  );
  if (!response.ok()) {
    throw new Error(
      `GET matches failed (${response.status()}): ${await response.text()}`,
    );
  }
  const matches = (await response.json()) as {
    matchId: string;
    home?: { entryId?: string };
    away?: { entryId?: string };
  }[];
  return matches.map((match) => {
    if (!match.home?.entryId || !match.away?.entryId) {
      throw new Error(`Stage ${stageId} has a match without both teams.`);
    }
    return {
      matchId: match.matchId,
      homeEntryId: match.home.entryId,
      awayEntryId: match.away.entryId,
    };
  });
}

async function postId(
  request: APIRequestContext,
  path: string,
  data: unknown,
): Promise<string> {
  const response = await request.post(`${playUpApiBase()}${path}`, { data });
  if (!response.ok()) {
    throw new Error(
      `POST ${path} failed (${response.status()}): ${await response.text()}`,
    );
  }
  const body = (await response.json()) as {
    id?: string;
    stageId?: string;
  };
  const id = body.stageId ?? body.id;
  if (!id) {
    throw new Error(`POST ${path} returned no id.`);
  }
  return id;
}

async function addNamedEntry(
  request: APIRequestContext,
  competitionId: string,
  displayName: string,
): Promise<string> {
  const response = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/entries`,
    { data: { displayName } },
  );
  if (!response.ok()) {
    throw new Error(
      `POST entry failed (${response.status()}): ${await response.text()}`,
    );
  }
  const view = (await response.json()) as {
    participants?: { entries?: { entryId: string; displayName?: string }[] };
    entries?: { entryId: string; displayName?: string }[];
  };
  const entries = view.participants?.entries ?? view.entries ?? [];
  const created = entries.find((entry) => entry.displayName === displayName);
  if (!created) {
    throw new Error(`Entry "${displayName}" was not returned.`);
  }
  return created.entryId;
}

async function addStage(
  request: APIRequestContext,
  competitionId: string,
  data: {
    format: string;
    name: string;
    matchGenerationFormat?: string;
    bracketSize?: number;
  },
): Promise<string> {
  return postId(request, `/competitions/${competitionId}/stages`, data);
}

function intent(
  order: number,
  position: number,
  destinationStageId: string,
  slotKey: string,
) {
  return {
    intentId: crypto.randomUUID(),
    order,
    sourceKind: 'Overall',
    positionFrom: position,
    positionTo: position,
    destinationStageId,
    destinationSlotKeys: [slotKey],
  };
}

async function sendOk(
  request: APIRequestContext,
  method: 'POST' | 'PUT',
  path: string,
  data?: unknown,
): Promise<void> {
  const response = await request.fetch(`${playUpApiBase()}${path}`, {
    method,
    data,
  });
  if (!response.ok()) {
    throw new Error(
      `${method} ${path} failed (${response.status()}): ${await response.text()}`,
    );
  }
}

async function readStageMatch(
  request: APIRequestContext,
  stageId: string,
): Promise<{ matchId: string; homeEntryId: string }> {
  const response = await request.get(
    `${playUpApiBase()}/stages/${stageId}/matches`,
  );
  if (!response.ok()) {
    throw new Error(
      `GET matches failed (${response.status()}): ${await response.text()}`,
    );
  }
  const matches = (await response.json()) as {
    matchId: string;
    home?: { entryId?: string };
  }[];
  const match = matches[0];
  if (!match?.home?.entryId) {
    throw new Error(`Stage ${stageId} has no match with a home team.`);
  }
  return { matchId: match.matchId, homeEntryId: match.home.entryId };
}

export async function replaceQualificationRulesForStaleBadge(
  request: APIRequestContext,
  leagueStageId: string,
  terminalStageId: string,
): Promise<void> {
  const response = await request.put(
    `${playUpApiBase()}/stages/${leagueStageId}/qualification-rules`,
    {
      data: {
        expectedVersion: await stageRulesVersion(
          request,
          leagueStageId,
          'qualificationRulesVersion',
        ),
        intents: [
          {
            intentId: crypto.randomUUID(),
            order: 1,
            sourceKind: 'Overall',
            positionFrom: 2,
            positionTo: 2,
            destinationStageId: terminalStageId,
            destinationSlotKeys: ['S1'],
          },
        ],
      },
    },
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(
      `PUT qualification-rules failed (${response.status()}): ${body}`,
    );
  }
}

export type ScheduledMatchRef = {
  matchId: string;
  stageId: string;
};

export async function findFirstScheduledMatch(
  request: APIRequestContext,
  competitionId: string,
): Promise<ScheduledMatchRef> {
  const response = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/matches-hub`,
  );
  if (!response.ok()) {
    throw new Error(
      `GET matches-hub failed (${response.status()}) for competition ${competitionId}`,
    );
  }

  const hub = (await response.json()) as MatchHubView;
  for (const stage of hub.stages) {
    const scheduled = stage.matches.find((m) => m.status === 'Scheduled');
    if (scheduled) {
      return { matchId: scheduled.matchId, stageId: stage.stageId };
    }
  }

  throw new Error(
    `No Scheduled match in matches-hub for competition ${competitionId}`,
  );
}

/**
 * A prepared championship is Ready; match Start requires Running (StageExploitationGuard).
 */
export async function openSportiveExploitation(
  request: APIRequestContext,
  competitionId: string,
  stageId: string,
): Promise<void> {
  const stageStart = await request.post(
    `${playUpApiBase()}/stages/${stageId}/start`,
  );
  if (!stageStart.ok()) {
    const body = await stageStart.text();
    throw new Error(
      `POST /api/stages/${stageId}/start failed (${stageStart.status()}): ${body}`,
    );
  }

  const competitionStart = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/start`,
  );
  if (!competitionStart.ok()) {
    const body = await competitionStart.text();
    throw new Error(
      `POST /api/competitions/${competitionId}/start failed (${competitionStart.status()}): ${body}`,
    );
  }
}

export type CupTwoLegJourneyShell = {
  competitionId: string;
  semiStageId: string;
  finalStageId: string;
  semiRoundId: string;
};

export type CupTwoLegJourneyReady = CupTwoLegJourneyShell & {
  p1Leg1MatchId: string;
  p1Leg2MatchId: string;
  leg1HomeName: string;
  leg1AwayName: string;
  leg2HomeName: string;
  leg2AwayName: string;
};

/**
 * Coupe 4 (demi-finale) + phase finale 2 places, progression gagnant → S1.
 * Sans format de confrontation : l’E2E le pose via l’UI.
 */
export async function createCupTwoLegJourneyShell(
  request: APIRequestContext,
): Promise<CupTwoLegJourneyShell> {
  const competitionId = await postId(request, '/competitions', {
    name: `Coupe AR ${crypto.randomUUID()}`,
  });
  for (let i = 1; i <= 4; i++) {
    await addNamedEntry(request, competitionId, `Équipe ${i}`);
  }

  const structureCreate = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
    { data: { format: 'Cup', bracketSize: 4 } },
  );
  if (!structureCreate.ok()) {
    throw new Error(
      `POST structure failed (${structureCreate.status()}): ${await structureCreate.text()}`,
    );
  }
  const configured = (await structureCreate.json()) as {
    structure: { format: { primaryStageId?: string | null } };
  };
  const semiStageId = configured.structure.format.primaryStageId?.trim();
  if (!semiStageId) {
    throw new Error(`No primary stage for competition ${competitionId}`);
  }
  const structure = await getCompetitionStructure(request, competitionId);

  const finalStageId = await addStage(request, competitionId, {
    format: 'Cup',
    name: 'Finale',
    bracketSize: 2,
  });

  const stageOverview = await readStageOverview(request, semiStageId);
  const semiRoundId = stageOverview.rounds[0]?.id;
  if (!semiRoundId) {
    throw new Error(`Semi stage ${semiStageId} has no round.`);
  }

  const entryIds = structure.participants.entries.map((entry) => entry.entryId);
  await sendOk(request, 'PUT', `/stages/${semiStageId}/progression-rules`, {
    expectedVersion: await stageRulesVersion(
      request,
      semiStageId,
      'progressionRulesVersion',
    ),
    intents: [
      {
        intentId: crypto.randomUUID(),
        order: 1,
        roundId: semiRoundId,
        outcome: 'Winner',
        destinationStageId: finalStageId,
        destinationSlotKeys: ['S1', 'S2'],
      },
    ],
  });
  await sendOk(request, 'PUT', `/stages/${semiStageId}/manual-entries`, {
    entryIds,
    expectedEntryIds: [],
  });

  return { competitionId, semiStageId, finalStageId, semiRoundId };
}

/**
 * Complète le format 2 manches pour un départage possible (porte de préparation Coupe + progression).
 */
export async function ensureCupTwoLegDecidableTieFormat(
  request: APIRequestContext,
  semiStageId: string,
): Promise<void> {
  await sendOk(request, 'PUT', `/stages/${semiStageId}/tie-format`, {
    clear: false,
    numberOfLegs: 2,
    hasExtraTimeRule: true,
    hasPenaltyShootoutRule: true,
  });
}

/** Tirage, préparation, matérialisation (2 demies) et exploitation sportive. */
export async function prepareCupTwoLegJourneyForPlay(
  request: APIRequestContext,
  shell: CupTwoLegJourneyShell,
): Promise<CupTwoLegJourneyReady> {
  await ensureCupTwoLegDecidableTieFormat(request, shell.semiStageId);
  await sendOk(request, 'PUT', `/stages/${shell.semiStageId}/draw-rules`, {
    clear: false,
    mode: 'Random',
  });
  await runCupSlotDrawPublishAndApply(request, shell.semiStageId);
  await sendOk(request, 'POST', `/stages/${shell.semiStageId}/prepare`);
  await sendOk(request, 'POST', `/competitions/${shell.competitionId}/prepare`);
  await sendOk(
    request,
    'POST',
    `/stages/${shell.semiStageId}/matches/materialize-from-slots`,
    { pairKeys: ['P1', 'P2'] },
  );
  await openSportiveExploitation(
    request,
    shell.competitionId,
    shell.semiStageId,
  );

  const legs = await readFirstTwoLegFixture(request, shell.semiStageId);
  const leg1 = await readMatchDetail(request, legs.leg1MatchId);
  const leg2 = await readMatchDetail(request, legs.leg2MatchId);

  return {
    ...shell,
    p1Leg1MatchId: legs.leg1MatchId,
    p1Leg2MatchId: legs.leg2MatchId,
    leg1HomeName: leg1.homeDisplayName,
    leg1AwayName: leg1.awayDisplayName,
    leg2HomeName: leg2.homeDisplayName,
    leg2AwayName: leg2.awayDisplayName,
  };
}

export async function applyCupTwoLegJourneyProgression(
  request: APIRequestContext,
  semiStageId: string,
): Promise<string> {
  const legs = await readFirstTwoLegFixture(request, semiStageId);
  await sendOk(
    request,
    'POST',
    `/stages/${semiStageId}/fixtures/${legs.fixtureId}/apply-progression`,
  );
  return legs.leg1HomeEntryId;
}

export async function readFinalSlotSEntryName(
  request: APIRequestContext,
  finalStageId: string,
): Promise<string | null> {
  const overview = await readStageOverview(request, finalStageId);
  const slot = overview.slots.find((s) => s.slotKey === 'S1');
  return slot?.displayName ?? null;
}

type CompetitionStructureView = StructureView & {
  participants: { entries: { entryId: string; displayName?: string }[] };
  stages: {
    stageId: string;
    defaultTieFormat?: { numberOfLegs: number } | null;
    confrontationSegments?:
      | {
          rounds: { roundId: string; inheritsDefaultTieFormat: boolean }[];
          numberOfLegs: number;
        }[]
      | null;
  }[];
};

async function getCompetitionStructure(
  request: APIRequestContext,
  competitionId: string,
): Promise<CompetitionStructureView> {
  const response = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!response.ok()) {
    throw new Error(
      `GET structure failed (${response.status()}): ${await response.text()}`,
    );
  }
  return (await response.json()) as CompetitionStructureView;
}

type StageOverviewResponse = {
  rounds: {
    id: string;
    cupTreeRoundNumber?: number | null;
    fixtures: {
      id: string;
      slotAKey?: string | null;
      slotBKey?: string | null;
      attachments: { matchId: string; legIndex: number }[];
    }[];
  }[];
  bracketPairs: { pairKey: string; slotAKey: string; slotBKey: string }[];
  slots: {
    slotKey: string;
    entryId?: string | null;
    displayName?: string | null;
  }[];
};

export async function readStageOverview(
  request: APIRequestContext,
  stageId: string,
): Promise<StageOverviewResponse> {
  const response = await request.get(`${playUpApiBase()}/stages/${stageId}`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/stages/${stageId} failed (${response.status()}): ${await response.text()}`,
    );
  }
  return (await response.json()) as StageOverviewResponse;
}

async function readMatchDetail(
  request: APIRequestContext,
  matchId: string,
): Promise<{ homeDisplayName: string; awayDisplayName: string }> {
  const response = await request.get(`${playUpApiBase()}/matches/${matchId}`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/matches/${matchId} failed (${response.status()}): ${await response.text()}`,
    );
  }
  const body = (await response.json()) as {
    home?: { displayName?: string };
    away?: { displayName?: string };
  };
  return {
    homeDisplayName: body.home?.displayName?.trim() || 'Domicile',
    awayDisplayName: body.away?.displayName?.trim() || 'Extérieur',
  };
}

const DEFAULT_REGULATION_BODY = {
  minimumTeams: 2,
  durationPerPeriod: 45,
  numberOfPeriods: 2,
  halfTimeDuration: 15,
  winPoints: 3,
  drawPoints: 1,
  lossPoints: 0,
};

export async function createIsolatedCompetition(
  request: APIRequestContext,
  namePrefix = 'E2E Coupe arbre',
): Promise<string> {
  return postId(request, '/competitions', {
    name: `${namePrefix} ${crypto.randomUUID()}`,
  });
}

export async function replaceCompetitionRegulation(
  request: APIRequestContext,
  competitionId: string,
  options: { maximumTeams: number; minimumTeams?: number },
): Promise<void> {
  const structure = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!structure.ok()) {
    throw new Error(
      `GET structure failed (${structure.status()}): ${await structure.text()}`,
    );
  }
  const { regulation } = (await structure.json()) as {
    regulation: { version: string };
  };

  const response = await request.put(
    `${playUpApiBase()}/competitions/${competitionId}/regulation`,
    {
      data: {
        ...DEFAULT_REGULATION_BODY,
        expectedVersion: regulation.version,
        minimumTeams: options.minimumTeams ?? 2,
        maximumTeams: options.maximumTeams,
      },
    },
  );
  if (!response.ok()) {
    throw new Error(
      `PUT regulation failed (${response.status()}): ${await response.text()}`,
    );
  }
}

export type CupTreeShapeConfig = {
  firstRoundConfrontations: number;
  roundCount: number;
  thirdPlace: boolean;
};

export type CupTreeShell = {
  competitionId: string;
  stageId: string;
  shape: CupTreeShapeConfig;
};

export async function configureCompetitionCupTree(
  request: APIRequestContext,
  competitionId: string,
  shape: CupTreeShapeConfig,
  stageName = 'Tableau',
): Promise<CupTreeShell> {
  const response = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
    {
      data: {
        format: 'Cup',
        stageName,
        firstRoundConfrontations: shape.firstRoundConfrontations,
        roundCount: shape.roundCount,
        thirdPlace: shape.thirdPlace,
      },
    },
  );
  if (!response.ok()) {
    throw new Error(
      `POST structure failed (${response.status()}): ${await response.text()}`,
    );
  }
  const body = (await response.json()) as {
    structure: { format: { primaryStageId?: string | null } };
  };
  const stageId = body.structure.format.primaryStageId?.trim();
  if (!stageId) {
    throw new Error(`Cup tree configure returned no primary stage.`);
  }
  return { competitionId, stageId, shape };
}

export async function addPeerCupTreeStage(
  request: APIRequestContext,
  competitionId: string,
  shape: CupTreeShapeConfig,
  name: string,
): Promise<string> {
  return postId(request, `/competitions/${competitionId}/stages`, {
    format: 'Cup',
    name,
    firstRoundConfrontations: shape.firstRoundConfrontations,
    roundCount: shape.roundCount,
    thirdPlace: shape.thirdPlace,
    bracketSize: null,
  });
}

export async function seedCupTreeTeams(
  request: APIRequestContext,
  competitionId: string,
  teamCount: number,
): Promise<string[]> {
  const entryIds: string[] = [];
  for (let i = 1; i <= teamCount; i++) {
    entryIds.push(
      await addNamedEntry(
        request,
        competitionId,
        `Équipe ${String(i).padStart(2, '0')}`,
      ),
    );
  }
  return entryIds;
}

export async function fillCupTreeEntryRoundSlots(
  request: APIRequestContext,
  competitionId: string,
  stageId: string,
  confrontationCount: number,
): Promise<void> {
  const slotCount = confrontationCount * 2;
  const entries = await seedCupTreeTeams(request, competitionId, slotCount);
  await sendOk(request, 'PUT', `/stages/${stageId}/manual-entries`, {
    entryIds: entries,
    expectedEntryIds: [],
  });
  for (let index = 0; index < slotCount; index++) {
    await sendOk(
      request,
      'PUT',
      `/stages/${stageId}/slots/S${index + 1}/assignment`,
      { entryId: entries[index], expectedEntryId: null },
    );
  }
}

export async function wireTerminalWinnerSortiesToPeer(
  request: APIRequestContext,
  cupStageId: string,
  peerStageId: string,
  destinationSlotKeys: string[],
): Promise<void> {
  const overview = await readStageOverview(request, cupStageId);
  const terminalRound = [...overview.rounds]
    .filter(
      (round) =>
        round.cupTreeRoundNumber != null && round.cupTreeRoundNumber > 0,
    )
    .sort(
      (a, b) => (b.cupTreeRoundNumber ?? 0) - (a.cupTreeRoundNumber ?? 0),
    )[0];
  if (!terminalRound?.id) {
    throw new Error(
      `Cup stage ${cupStageId} has no competitive terminal round.`,
    );
  }
  const intent: Record<string, unknown> = {
    intentId: crypto.randomUUID(),
    order: 1,
    roundId: terminalRound.id,
    outcome: 'Winner',
    destinationStageId: peerStageId,
  };
  if (destinationSlotKeys.length > 0) {
    intent.destinationSlotKeys = destinationSlotKeys;
  }
  await sendOk(request, 'PUT', `/stages/${cupStageId}/progression-rules`, {
    expectedVersion: await stageRulesVersion(
      request,
      cupStageId,
      'progressionRulesVersion',
    ),
    intents: [intent],
  });
}

/** Version of the stored rules, required to replace them. */
export async function stageRulesVersion(
  request: APIRequestContext,
  stageId: string,
  key:
    | 'qualificationRulesVersion'
    | 'progressionRulesVersion'
    | 'finalRankingRulesVersion',
): Promise<string> {
  const overview = await request.get(`${playUpApiBase()}/stages/${stageId}`);
  if (!overview.ok()) {
    throw new Error(`GET stage failed (${overview.status()})`);
  }
  const { competitionId } = (await overview.json()) as {
    competitionId: string;
  };
  const structure = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!structure.ok()) {
    throw new Error(`GET structure failed (${structure.status()})`);
  }
  const { stages } = (await structure.json()) as {
    stages: ({ stageId: string } & Record<typeof key, string>)[];
  };
  return stages.find((stage) => stage.stageId === stageId)![key];
}

export type StructureStageHubRow = {
  stageId: string;
  status: string;
  formatKind?: string;
  roundCount?: number;
  cupShape?: {
    firstRoundConfrontations: number;
    roundCount: number;
    thirdPlace: boolean;
  } | null;
  progressionIntents?:
    | {
        outcome: string;
        roundId: string;
        destinationStageId: string;
        expandedPathCount?: number;
      }[]
    | null;
  progressionPathCount: number;
  cupTreeRounds?:
    | {
        cupTreeRoundNumber: number;
        name: string;
        materializeEligibleCount?: number;
        materializeCommandEnabled?: boolean;
      }[]
    | null;
  materialize?: {
    commandCode: string;
    labelVariant: 'create' | 'complete' | 'exhausted' | 'idle';
    creatableRoundCupTreeRoundNumber?: number | null;
  } | null;
};

export async function readStructureStageHub(
  request: APIRequestContext,
  competitionId: string,
  stageId: string,
): Promise<StructureStageHubRow> {
  const response = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!response.ok()) {
    throw new Error(
      `GET structure failed (${response.status()}): ${await response.text()}`,
    );
  }
  const view = (await response.json()) as { stages: StructureStageHubRow[] };
  const stage = view.stages.find((row) => row.stageId === stageId);
  if (!stage) {
    throw new Error(`Stage ${stageId} missing on structure view.`);
  }
  return stage;
}

/** @deprecated Use {@link readStructureStageHub} for full hub reads. */
export async function readCupTreeStructureStage(
  request: APIRequestContext,
  competitionId: string,
  stageId: string,
): Promise<{
  cupShape?: {
    firstRoundConfrontations: number;
    roundCount: number;
    thirdPlace: boolean;
  } | null;
}> {
  const hub = await readStructureStageHub(request, competitionId, stageId);
  return { cupShape: hub.cupShape };
}

export type StageSchematicRead = {
  cupShape?: { roundCount: number; thirdPlace: boolean } | null;
  cupRoundCount?: number | null;
  feedWires?:
    { sourcePairKey: string; outcome: string; targetPairKey: string }[] | null;
};

export async function readStageSchematic(
  request: APIRequestContext,
  stageId: string,
): Promise<StageSchematicRead> {
  const response = await request.get(
    `${playUpApiBase()}/stages/${stageId}/schematic`,
  );
  if (!response.ok()) {
    throw new Error(
      `GET schematic failed (${response.status()}): ${await response.text()}`,
    );
  }
  return (await response.json()) as StageSchematicRead;
}

export async function readStageSchematicFeedWireCount(
  request: APIRequestContext,
  stageId: string,
): Promise<number> {
  const response = await request.get(
    `${playUpApiBase()}/stages/${stageId}/schematic`,
  );
  if (!response.ok()) {
    throw new Error(
      `GET schematic failed (${response.status()}): ${await response.text()}`,
    );
  }
  const schematic = (await response.json()) as {
    feedWires?: { outcome: string }[] | null;
  };
  return (schematic.feedWires ?? []).filter((wire) => wire.outcome === 'Winner')
    .length;
}

export async function finishScheduledMatchViaApi(
  request: APIRequestContext,
  matchId: string,
  homeGoals: number,
  awayGoals: number,
): Promise<void> {
  await sendOk(request, 'POST', `/matches/${matchId}/start`);
  await sendOk(request, 'POST', `/matches/${matchId}/finish`, {
    type: 'Played',
    homeGoals,
    awayGoals,
    expectedRunningScore: { homeGoals: 0, awayGoals: 0 },
  });
}

export async function applyFixtureProgressionViaApi(
  request: APIRequestContext,
  stageId: string,
  fixtureId: string,
): Promise<void> {
  await sendOk(
    request,
    'POST',
    `/stages/${stageId}/fixtures/${fixtureId}/apply-progression`,
  );
}

export async function readFixtureIdForPair(
  request: APIRequestContext,
  stageId: string,
  pairKey: string,
): Promise<string> {
  const overview = await readStageOverview(request, stageId);
  const pair = overview.bracketPairs.find((row) => row.pairKey === pairKey);
  if (!pair) {
    throw new Error(`Pair ${pairKey} missing on stage ${stageId}.`);
  }
  const fixture = overview.rounds
    .flatMap((round) => round.fixtures)
    .find(
      (row) => row.slotAKey === pair.slotAKey && row.slotBKey === pair.slotBKey,
    );
  if (!fixture?.id) {
    throw new Error(`Fixture missing for pair ${pairKey}.`);
  }
  return fixture.id;
}

export async function findFixtureMatchIds(
  request: APIRequestContext,
  stageId: string,
  pairKey: string,
): Promise<string[]> {
  const overview = await readStageOverview(request, stageId);
  const pair = overview.bracketPairs.find((row) => row.pairKey === pairKey);
  if (!pair) {
    throw new Error(`Bracket pair ${pairKey} not found on stage ${stageId}.`);
  }
  const fixture = overview.rounds
    .flatMap((round) => round.fixtures)
    .find(
      (row) => row.slotAKey === pair.slotAKey && row.slotBKey === pair.slotBKey,
    );
  if (!fixture) {
    throw new Error(
      `No fixture found for pair ${pairKey} on stage ${stageId}.`,
    );
  }
  return fixture.attachments
    .sort((a, b) => a.legIndex - b.legIndex)
    .map((attachment) => attachment.matchId);
}

/**
 * Ensures Swiss Ready has draw rules and no active/partial draw (E2E reset).
 * Composition is already full from the swiss-ready seed.
 */
export async function cancelNonCancelledDraws(
  request: APIRequestContext,
  stageId: string,
): Promise<void> {
  const before = await getStageOverview(request, stageId);
  for (const draw of before.draws ?? []) {
    if (draw.status === 'Cancelled') {
      continue;
    }
    await request.post(
      `${playUpApiBase()}/stages/${stageId}/draws/${draw.id}/cancel`,
    );
  }
}

export async function ensureSwissDrawPending(
  request: APIRequestContext,
): Promise<{ competitionId: string; stageId: string }> {
  const { competitionId, stageId } =
    await ensureSwissTourOneHostFixture(request);
  await ensureStageSlotDrawPending(request, stageId);
  return { competitionId, stageId };
}

export async function expectSwissEntrySchematicSlots(
  request: APIRequestContext,
  stageId: string,
): Promise<void> {
  const response = await request.get(
    `${playUpApiBase()}/stages/${stageId}/schematic`,
  );
  if (!response.ok()) {
    const body = await response.text();
    throw new Error(`GET schematic failed (${response.status()}): ${body}`);
  }
  const schematic = (await response.json()) as {
    cases: { formPosition: { kind: string } }[];
    connections: unknown[];
  };
  if (!schematic.cases.some((c) => c.formPosition.kind === 'CupSlot')) {
    throw new Error('Swiss schematic expected CupSlot cases');
  }
  if (schematic.connections.length < 1) {
    throw new Error('Swiss schematic expected entry-round connections');
  }
}

async function readFirstTwoLegFixture(
  request: APIRequestContext,
  semiStageId: string,
): Promise<{
  fixtureId: string;
  leg1MatchId: string;
  leg2MatchId: string;
  leg1HomeEntryId: string;
}> {
  const overview = await readStageOverview(request, semiStageId);
  const p1 = [...overview.bracketPairs].sort((a, b) =>
    a.pairKey.localeCompare(b.pairKey),
  )[0];
  if (!p1) {
    throw new Error(`Semi stage ${semiStageId} has no bracket pairs.`);
  }
  const target = overview.rounds.flatMap((round) => round.fixtures);
  const twoLeg = target.find(
    (f) =>
      f.attachments.length === 2 &&
      f.slotAKey === p1.slotAKey &&
      f.slotBKey === p1.slotBKey,
  );
  if (!twoLeg) {
    throw new Error(
      `No two-leg fixture for pair ${p1.pairKey} on semi stage ${semiStageId}.`,
    );
  }
  const leg1 = twoLeg.attachments.find((a) => a.legIndex === 1);
  const leg2 = twoLeg.attachments.find((a) => a.legIndex === 2);
  if (!leg1 || !leg2) {
    throw new Error('Fixture attachments missing leg 1 or leg 2.');
  }
  const leg1Detail = await request.get(
    `${playUpApiBase()}/matches/${leg1.matchId}`,
  );
  const leg1Body = (await leg1Detail.json()) as {
    home?: { entryId?: string };
  };
  if (!leg1Body.home?.entryId) {
    throw new Error(`Match ${leg1.matchId} missing home entry.`);
  }
  return {
    fixtureId: twoLeg.id,
    leg1MatchId: leg1.matchId,
    leg2MatchId: leg2.matchId,
    leg1HomeEntryId: leg1Body.home.entryId,
  };
}

export type SwissCaseFeedCompetition = {
  competitionId: string;
  sourceId: string;
  swissId: string;
  cupId: string;
  alphaId: string;
  alphaName: string;
};

/** Isolated championship + odd Swiss (S3 Exempt) + cup, for slot-feed UI. */
export async function createSwissCaseFeedCompetition(
  request: APIRequestContext,
): Promise<SwissCaseFeedCompetition> {
  const suffix = crypto.randomUUID().slice(0, 8);
  const alphaName = `Alpha ${suffix}`;
  const competitionId = await postId(request, '/competitions', {
    name: `Cases suisses ${suffix}`,
  });
  const alphaId = await addNamedEntry(request, competitionId, alphaName);
  const betaId = await addNamedEntry(request, competitionId, `Beta ${suffix}`);
  const sourceId = await postId(
    request,
    `/competitions/${competitionId}/stages`,
    {
      format: 'Championship',
      name: 'Source',
      matchGenerationFormat: 'SingleRoundRobin',
    },
  );
  // Cup sits before Swiss so a progression path has a downstream Swiss phase.
  const cupId = await postId(request, `/competitions/${competitionId}/stages`, {
    format: 'Cup',
    name: 'Coupe',
    bracketSize: 2,
  });
  const swissId = await postId(
    request,
    `/competitions/${competitionId}/stages`,
    {
      format: 'Swiss',
      name: 'Suisse',
      swissRoundCount: 2,
      swissTeamCount: 3,
    },
  );
  await sendOk(request, 'PUT', `/stages/${sourceId}/manual-entries`, {
    entryIds: [alphaId, betaId],
    expectedEntryIds: [],
  });
  return { competitionId, sourceId, swissId, cupId, alphaId, alphaName };
}

/** Play the source match so the named entry is first, then apply qualification. */
export async function playSourceAndApplyQualification(
  request: APIRequestContext,
  competitionId: string,
  sourceId: string,
  winnerEntryId: string,
): Promise<void> {
  await sendOk(request, 'POST', `/stages/${sourceId}/prepare`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
  await sendOk(request, 'POST', `/stages/${sourceId}/matches/materialize`);
  await sendOk(request, 'POST', `/stages/${sourceId}/start`);
  await sendOk(request, 'POST', `/competitions/${competitionId}/start`);
  const match = await readStageMatch(request, sourceId);
  const winnerAtHome = match.homeEntryId === winnerEntryId;
  await sendOk(request, 'POST', `/matches/${match.matchId}/start`);
  await sendOk(request, 'POST', `/matches/${match.matchId}/finish`, {
    type: 'Played',
    homeGoals: winnerAtHome ? 2 : 0,
    awayGoals: winnerAtHome ? 0 : 2,
    expectedRunningScore: { homeGoals: 0, awayGoals: 0 },
  });
  await sendOk(request, 'POST', `/stages/${sourceId}/qualification/apply`);
}

const HETEROGENEOUS_GROUPS_E2E_NAME =
  'E2E — Groups heterogeneous [3, 5] (Host API)';

async function resetHeterogeneousGroupEntries(
  request: APIRequestContext,
  stageId: string,
): Promise<void> {
  const overview = await request.get(`${playUpApiBase()}/stages/${stageId}`);
  if (!overview.ok()) {
    throw new Error(`GET stage failed (${overview.status()})`);
  }
  const body = (await overview.json()) as {
    groups?: { id: string; entryIds: string[] }[];
    draws?: { id: string; status: string }[];
  };
  for (const draw of body.draws ?? []) {
    if (draw.status !== 'Cancelled') {
      await request.post(
        `${playUpApiBase()}/stages/${stageId}/draws/${draw.id}/cancel`,
      );
    }
  }
  for (const group of body.groups ?? []) {
    if (group.entryIds.length === 0) {
      continue;
    }
    await sendOk(
      request,
      'PUT',
      `/stages/${stageId}/groups/${group.id}/membership`,
      { entryIds: [], expectedEntryIds: group.entryIds },
    );
  }
}

/** Draft Groups [3, 5] with 8 teams, affectation filled, and a Championship destination. */
export async function ensureHeterogeneousGroupsHostFixture(
  request: APIRequestContext,
): Promise<{
  competitionId: string;
  stageId: string;
  destinationStageId: string;
}> {
  const create = await request.post(`${playUpApiBase()}/competitions`, {
    data: {
      name: `${HETEROGENEOUS_GROUPS_E2E_NAME} ${Date.now()}`,
    },
  });
  if (!create.ok()) {
    throw new Error(
      `POST /api/competitions failed (${create.status()}): ${await create.text()}`,
    );
  }
  const competition = (await create.json()) as CompetitionListItem;

  const competitionId = competition.id;
  let structure = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  if (!structure.ok()) {
    throw new Error(`GET structure failed (${structure.status()})`);
  }
  let view = (await structure.json()) as StructureWire;
  const teamTarget = 8;
  while ((view.participants?.entries?.length ?? 0) < teamTarget) {
    const index = (view.participants?.entries?.length ?? 0) + 1;
    const add = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/entries`,
      { data: { displayName: `Het team ${index}` } },
    );
    if (!add.ok()) {
      throw new Error(
        `POST entry failed (${add.status()}): ${await add.text()}`,
      );
    }
    view = (await add.json()) as StructureWire;
  }

  if (view.format.primaryStageId == null || view.format.primaryStageId === '') {
    const configure = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/structure`,
      {
        data: {
          format: 'Groups',
          groupCapacities: [3, 5],
        },
      },
    );
    if (!configure.ok()) {
      throw new Error(
        `POST structure failed (${configure.status()}): ${await configure.text()}`,
      );
    }
    const configured = (await configure.json()) as {
      structure?: StructureWire;
    };
    view = configured.structure ?? (configured as unknown as StructureWire);
  }

  const stageId = view.format.primaryStageId;
  if (stageId == null || stageId.length === 0) {
    throw new Error('Heterogeneous groups fixture missing primaryStageId');
  }

  const entryIds = view.participants.entries.map((row) => row.entryId);
  await sendOk(request, 'PUT', `/stages/${stageId}/manual-entries`, {
    entryIds,
    expectedEntryIds: [],
  });

  structure = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/structure`,
  );
  view = (await structure.json()) as StructureWire;
  let destination = view.stages.find(
    (stage) => stage.stageId !== stageId && stage.name === 'Phase suivante',
  );
  if (destination == null) {
    const added = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/stages`,
      {
        data: {
          format: 'Championship',
          name: 'Phase suivante',
        },
      },
    );
    if (!added.ok()) {
      throw new Error(
        `POST stage failed (${added.status()}): ${await added.text()}`,
      );
    }
    const body = (await added.json()) as {
      stageId?: string;
      structure?: StructureWire;
    };
    destination = {
      stageId: body.stageId ?? '',
      name: 'Phase suivante',
    };
  }

  if (!destination.stageId) {
    throw new Error('Heterogeneous groups fixture missing destination stage');
  }

  await resetHeterogeneousGroupEntries(request, stageId);

  return {
    competitionId,
    stageId,
    destinationStageId: destination.stageId,
  };
}
