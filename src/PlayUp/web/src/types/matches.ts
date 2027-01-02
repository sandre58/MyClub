/**
 * Match reads, sheet/events requests, match hub, score helpers.
 */
import i18n from '../i18n';
import type {
  CompositionStatus,
  DisciplinaryType,
  MatchSide,
  MatchStatus,
  ResultType,
  StageStatus,
} from './enums';
import type { CompetitionDetail } from './competitions';

export interface EntrySide {
  entryId: string | null;
  displayName: string | null;
  shortName?: string | null;
  logoMediaId?: string | null;
  primaryColor?: string | null;
  secondaryColor?: string | null;
  /** Bracket slot that feeds this side, when the fixture records one. */
  sourceSlotKey?: string | null;
}

export interface MatchScore {
  homeGoals: number;
  awayGoals: number;
}

/** GET match detail declaredParticipations[] */
export interface DeclaredParticipation {
  memberId: string;
  displayName: string | null;
  side: MatchSide;
  compositionStatus: CompositionStatus;
  jerseyNumber: number | null;
}

/** POST /api/matches/{id}/declared-participations */
export interface AddDeclaredParticipationRequest {
  memberId: string;
  side: MatchSide;
  compositionStatus: CompositionStatus;
  jerseyNumber?: number | null;
}

/** GET match detail recordedGoals[] */
export interface RecordedGoal {
  goalId: string;
  scorerMemberId: string;
  scorerDisplayName: string | null;
  creditedSide: MatchSide;
  assisterMemberId: string | null;
  assisterDisplayName: string | null;
  isOwnGoal: boolean;
}

/** PUT /api/matches/{id}/recorded-goals/{goalId} */
export interface CorrectRecordedGoalRequest {
  scorerMemberId: string;
  creditedSide: MatchSide;
  assisterMemberId?: string | null;
}

/** POST /api/matches/{id}/recorded-goals */
export interface RecordGoalRequest extends CorrectRecordedGoalRequest {
  /** Goals on screen: the Host refuses the new one if the match holds another. */
  knownGoalIds: string[];
}

/** GET match detail recordedSubstitutions[] */
export interface RecordedSubstitution {
  substitutionId: string;
  side: MatchSide;
  outMemberId: string;
  outDisplayName: string | null;
  inMemberId: string;
  inDisplayName: string | null;
}

/** POST/PUT /api/matches/{id}/recorded-substitutions */
export interface RecordSubstitutionRequest {
  outMemberId: string;
  inMemberId: string;
  side: MatchSide;
}

/** GET match detail recordedDisciplinaryEvents[] */
export interface RecordedDisciplinaryEvent {
  disciplinaryEventId: string;
  memberId: string;
  memberDisplayName: string | null;
  type: DisciplinaryType;
}

/** POST/PUT /api/matches/{id}/recorded-disciplinary-events */
export interface RecordDisciplinaryEventRequest {
  memberId: string;
  type: DisciplinaryType;
}

export interface MatchResult {
  type: ResultType;
  homeGoals: number;
  awayGoals: number;
  extraTimePlayed: boolean;
  shootout: MatchScore | null;
}

export interface MatchSummary {
  matchId: string;
  stageId: string;
  status: MatchStatus;
  home: EntrySide;
  away: EntrySide;
  score: MatchScore | null;
  fixtureId: string | null;
  roundId: string | null;
  /** Kickoff from Stage placement when scheduled. */
  scheduledAt?: string | null;
  matchdayNumber?: number | null;
  /** Knockout round display name from the Read. */
  roundName?: string | null;
  /** Present when Domain has a result; never inferred in React. */
  resultType?: ResultType | null;
}

export interface MatchConfrontationLeg {
  legIndex: number;
  matchId: string;
  score: MatchScore | null;
  resultType: ResultType | null;
  extraTimePlayed: boolean;
  shootout: MatchScore | null;
}

export interface MatchConfrontationAggregateTie {
  levelAtAggregate: boolean;
  awayGoalsRuleActive: boolean;
  awayGoalsFavorsEntryId: string | null;
  decisiveLegExtraTimePlayed: boolean;
  decisiveLegShootout: MatchScore | null;
}

export interface MatchConfrontationAggregate {
  firstEntryId: string;
  secondEntryId: string;
  firstEntryDisplayName: string | null;
  secondEntryDisplayName: string | null;
  firstEntryGoals: number;
  secondEntryGoals: number;
  completedLegCount: number;
  firstEntryAwayGoals: number | null;
  secondEntryAwayGoals: number | null;
  tie: MatchConfrontationAggregateTie | null;
}

export interface MatchConfrontation {
  viewingLegIndex: number;
  legs: MatchConfrontationLeg[];
  aggregate: MatchConfrontationAggregate | null;
}

export interface MatchDetail {
  matchId: string;
  competitionId: string;
  stageId: string;
  status: MatchStatus;
  home: EntrySide;
  away: EntrySide;
  result: MatchResult | null;
  fixtureId: string | null;
  legIndex: number | null;
  scheduledAt?: string | null;
  hasObservedLive?: boolean;
  runningScore?: MatchScore | null;
  declaredParticipations?: DeclaredParticipation[];
  recordedGoals?: RecordedGoal[];
  recordedSubstitutions?: RecordedSubstitution[];
  recordedDisciplinaryEvents?: RecordedDisciplinaryEvent[];
  confrontation?: MatchConfrontation | null;
  /** Present on the deciding leg of a round confrontation only. */
  resultEntry?: MatchResultEntryOptions | null;
  canCorrectResult?: boolean;
}

export interface MatchShootoutCondition {
  /** Home goals minus away goals of this leg that leave the tie level. */
  goalDifference: number;
  /** Only score that leaves the tie level when away goals apply. */
  exactScore: MatchScore | null;
}

export interface MatchResultEntryOptions {
  extraTimeAllowed: boolean;
  penaltyShootoutAllowed: boolean;
  shootoutWhen: MatchShootoutCondition | null;
}

/**
 * Body for POST /api/matches/{id}/finish — mirrors Host FinishMatchRequest (camelCase JSON).
 * Shootout fields: send both or neither (Host rejects a partial pair).
 * `type` is a ResultType string enum member name (e.g. "Played").
 */
export interface FinishMatchRequest {
  type: ResultType;
  homeGoals: number;
  awayGoals: number;
  extraTimePlayed: boolean;
  penaltyShootoutHomeGoals?: number | null;
  penaltyShootoutAwayGoals?: number | null;
  /** Finish only: the live score on screen. Omitted when none is shown. */
  expectedRunningScore?: MatchScore | null;
}

/** Body for PUT /api/matches/{id}/result — mirrors Host CorrectMatchResultRequest. */
export interface CorrectMatchResultRequest extends Omit<
  FinishMatchRequest,
  'expectedRunningScore'
> {
  /** The result and teams on screen when the correction started. */
  expectedResult: MatchResult & { homeEntryId: string; awayEntryId: string };
}

/** GET /api/competitions/{id}/matches-hub — Match Hub single load. */
export interface MatchHubView {
  detail: CompetitionDetail;
  stages: MatchHubStageMatches[];
}

export interface MatchHubStageMatches {
  stageId: string;
  name: string;
  status: StageStatus;
  matches: MatchSummary[];
}

export function sideLabel(side: EntrySide): string {
  if (!side.entryId) {
    const pending = i18n.t('pendingSide', { ns: 'matches' });
    const origin = side.sourceSlotKey?.trim();
    return origin ? `${pending} (${origin})` : pending;
  }

  return side.displayName?.trim() || i18n.t('unknownEntry');
}

export function formatScore(score: MatchScore): string {
  return `${score.homeGoals}–${score.awayGoals}`;
}
