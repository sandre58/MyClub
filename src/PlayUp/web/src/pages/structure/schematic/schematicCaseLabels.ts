import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type {
  SchematicCase,
  SchematicFeedOrigin,
  SelectionMode,
} from '../../../types';

/** Group seat address: group label and 1-based place index. */
export function groupSeatAddress(
  place: SchematicCase,
  t: DynamicTranslate,
): string | null {
  if (place.formPosition.kind !== 'GroupPlace') {
    return null;
  }
  const name = place.formPosition.groupName?.trim();
  const group =
    name != null && name.length > 0
      ? t('structure:place.group', { name })
      : null;
  const index =
    place.formPosition.index != null ? String(place.formPosition.index) : null;
  const address = [group, index].filter(Boolean).join(' · ');
  return address.length > 0 ? address : null;
}

export function cupSchematicHiddenWinnerFeedLabel(
  c: SchematicCase,
  entryRoundOrder: number,
  t: DynamicTranslate,
): string | null {
  const roundOrder = c.formPosition.roundOrder ?? 0;
  if (roundOrder <= entryRoundOrder) {
    return null;
  }
  const feed = c.feedOrigin;
  if (feed?.kind !== 'Progression' || feed.outcome === 'Loser') {
    return null;
  }
  const occupant =
    c.assignment?.displayName?.trim() ||
    c.assignment?.shortName?.trim() ||
    c.entry?.displayName?.trim() ||
    null;
  if (occupant) {
    return null;
  }
  return feedOriginLabel(feed, t);
}

/**
 * Structure projection: resolved participant is case primary for all feeds.
 * Qual/Prog path stays on the case only when unresolved; provenance in tooltip when resolved.
 */
export function structureCaseLabels(
  c: SchematicCase,
  t: DynamicTranslate,
): { primary: string | null; secondary: string | null } {
  const occupant =
    c.assignment?.displayName?.trim() ||
    c.assignment?.shortName?.trim() ||
    c.entry?.displayName?.trim() ||
    null;
  const feed = c.feedOrigin;

  if (!feed) {
    return { primary: occupant, secondary: null };
  }

  // Direct = occupant identity, not a concurrent construction rule.
  if (feed.kind === 'Direct') {
    return { primary: occupant, secondary: null };
  }

  // Draw: Published Slot WhoFeeds on Cup places.
  // Provenance after materialization — occupant primary; tip = placed by draw.
  if (feed.kind === 'Draw') {
    if (occupant) {
      return { primary: occupant, secondary: null };
    }
    return { primary: feedOriginLabel(feed, t), secondary: null };
  }

  // Qualification / Progression — occupant primary when resolved.
  if (occupant) {
    return { primary: occupant, secondary: null };
  }
  return {
    primary: feedOriginLabel(feed, t),
    secondary: null,
  };
}

export function feedOriginLabel(
  origin: SchematicFeedOrigin,
  t: DynamicTranslate,
): string {
  switch (origin.kind) {
    case 'Qualification': {
      const mode = (origin.selectionMode ?? 'Position') as SelectionMode;
      const value = origin.selectionValue ?? 1;
      const place =
        value === 1
          ? t('structure:fiche.rule.placeFirst')
          : t('structure:fiche.rule.placeNth', { value });
      if (origin.groupName) {
        return t('structure:fiche.rule.groupPosition', {
          place,
          group: origin.groupName,
        });
      }
      if (origin.rankingScope === 'AcrossGroups') {
        return t('structure:fiche.rule.acrossPosition', { place });
      }
      if (mode === 'Top') {
        return t('structure:fiche.rule.selectionTop', { value });
      }
      return t('structure:fiche.rule.overallPosition', { place });
    }
    case 'Progression': {
      const outcome =
        origin.outcome === 'Loser'
          ? t('structure:fiche.rule.loser', { count: 1 })
          : t('structure:fiche.rule.winner', { count: 1 });
      const pair = origin.sourcePairKey?.trim();
      if (pair) {
        return t('structure:fiche.rule.outcomeOfPair', { outcome, pair });
      }
      if (origin.sourceFixtureNumber != null) {
        return `${outcome} · ${t('structure:fiche.rule.matchNumber', {
          n: origin.sourceFixtureNumber,
        })}`;
      }
      return outcome;
    }
    case 'Direct':
      return t('structure:entries.originAffectation');
    case 'Draw':
      return t('structure:fiche.tiles.tirage');
    default:
      return origin.kind;
  }
}
