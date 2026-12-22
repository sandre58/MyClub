import type { HeadToHeadMode, RankingCriterion } from '../../types';

export const ALL_RANKING_CRITERIA: RankingCriterion[] = [
  'Points',
  'GoalDifference',
  'GoalsFor',
  'GoalsAgainst',
  'Wins',
  'HeadToHead',
];

export const DEFAULT_RANKING_CRITERIA: RankingCriterion[] = [
  'Points',
  'GoalDifference',
  'GoalsFor',
  'HeadToHead',
];

export const DEFAULT_HEAD_TO_HEAD_MODE: HeadToHeadMode = 'Recursive';

export const LEGACY_HEAD_TO_HEAD_MODE: HeadToHeadMode = 'SinglePass';

export function normalizeHeadToHeadMode(
  mode: HeadToHeadMode | null | undefined,
): HeadToHeadMode {
  return mode === 'Recursive' ? 'Recursive' : LEGACY_HEAD_TO_HEAD_MODE;
}

export function criteriaIncludeHeadToHead(
  criteria: RankingCriterion[] | null | undefined,
): boolean {
  return (criteria ?? []).includes('HeadToHead');
}

/** Points always first. */
export function normalizeCriteria(
  criteria: RankingCriterion[] | null | undefined,
): RankingCriterion[] {
  const rest = (criteria ?? DEFAULT_RANKING_CRITERIA).filter(
    (item) => item !== 'Points',
  );
  return ['Points', ...rest];
}
